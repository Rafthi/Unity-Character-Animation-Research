using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Sirenix.OdinInspector;

namespace MovementLab.EditorTools
{
    // Authoring asset only. Generated controllers and clips have no Odin dependency.
    public sealed class MovementClipProfile : ScriptableObject
    {
        const string Prefix = "TriggerOnMovementStateAnimation";
        const string Transition = Prefix + "TransitionEvent";
        const string Exit = Prefix + "ExitEvent";
        static readonly string[] Names = {
            "Idle","Walk","Run","Sprint","Dash","LightStop","MediumStop","HardStop",
            "Jump","Fall","LightLanding","HardLanding","Roll"
        };
        static readonly string[] Timed = {
            "Dash","LightStop","MediumStop","HardStop","LightLanding","HardLanding","Roll"
        };

        [Serializable]
        public sealed class Slot
        {
            [ReadOnly] public AnimationClip original;
            [AssetsOnly, Tooltip("Empty keeps the original motion.")] public AnimationClip replacement;
            [ShowInInspector, ReadOnly] public string Details => Source ?
                $"{Source.length:0.00}s | {(Source.humanMotion ? "Humanoid" : "Generic / transforms")} | {(Source.isLooping ? "Loop" : "Once")}" : "Missing clip";
            internal AnimationClip Source => replacement ? replacement : original;
            internal string Label => original ? original.name : "Missing";
            private bool HasTransition => Timed.Contains(Label);
            private bool HasExit => Label == "HardLanding";
            [ShowIf(nameof(HasExit)), Range(0,100), LabelText("Restore input (%)")]
            public float exitPercent;
            [ShowIf(nameof(HasTransition)), Range(0,100), LabelText("HFSM transition (%)")]
            public float transitionPercent;
            [ShowInInspector, ReadOnly, ShowIf(nameof(HasTransition))]
            public string EventTime => Source ? $"{Source.length * transitionPercent / 100f:0.000} s" : "-";
        }

        [SerializeField, ReadOnly] AnimatorController baseline;

        [SerializeField, LabelText("Require Humanoid"), Tooltip("Full build only. List every Generic or empty replacement.")]
        bool requireHumanoid;
        [SerializeField, LabelText("Match loops on copies"), Tooltip("Full build only. Match Loop Time to the base slot on generated copies. Source curves stay untouched.")]
        bool matchLoops;
        [SerializeField, ListDrawerSettings(IsReadOnly = true, ShowPaging = false, ListElementLabelName = "Label")]
        List<Slot> motions = new List<Slot>();
        [SerializeField, ReadOnly] AnimatorOverrideController lastBuild;
        [SerializeField, ReadOnly, TextArea(2, 22)] string report;

        [MenuItem("Tools/Movement/Create animation profile from selected controller")]
        static void Create()
        {
            var controller = Selection.activeObject as AnimatorController;
            if (!controller || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("In Edit Mode select MovementLab_Locomotion.controller in the Project window.");
                return;
            }
            var clips = controller.animationClips.Distinct().ToArray();
            if (clips.Length != Names.Length || Names.Any(n => clips.Count(c => c && c.name == n) != 1))
            {
                Debug.LogError("Expected the 13 unique clips from MovementLab_Locomotion. Select the base .controller.");
                return;
            }
            var path = EditorUtility.SaveFilePanelInProject("Save animation profile", "MovementProfile", "asset",
                "Keep this authoring profile in an Editor folder.");
            if (string.IsNullOrEmpty(path)) return;
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            var profile = CreateInstance<MovementClipProfile>();
            profile.baseline = controller;
            foreach (string name in Names)
            {
                var clip = clips.Single(c => c.name == name);
                profile.motions.Add(new Slot { original = clip,
                    transitionPercent = Timing(clip, Transition), exitPercent = Timing(clip, Exit) });
            }
            AssetDatabase.CreateAsset(profile, path);
            profile.ValidateProfile();
            Selection.activeObject = profile;
        }

        static float Timing(AnimationClip clip, string function)
        {
            var e = AnimationUtility.GetAnimationEvents(clip).FirstOrDefault(x => x.functionName == function);
            return e == null || clip.length <= 0 ? 0f : Mathf.Clamp(e.time / clip.length * 100f, 0f, 100f);
        }

        [Button("Check full profile"), DisableInPlayMode]
        void CheckProfile() { ValidateProfile(); }

        bool ValidateProfile()
        {
            var errors = new List<string>();
            if (!baseline || motions.Count != Names.Length ||
                Names.Any(n => motions.Count(s => s != null && s.Label == n) != 1))
                errors.Add("Missing or renamed slots. Recreate the profile from the original controller.");
            int human = 0;
            var nonHuman = new List<string>();
            var loopChanges = new List<string>();
            foreach (var slot in motions)
            {
                if (slot == null || !slot.original) continue;
                var clip = slot.Source;
                string n = slot.Label;
                if (!baseline || !baseline.animationClips.Contains(slot.original))
                    errors.Add(n + " is missing from the controller.");
                if (!clip || clip.legacy || clip.length <= 0f)
                {
                    errors.Add(n + " needs a non-Legacy clip of positive length.");
                    continue;
                }
                if (clip.humanMotion) human++;
                else nonHuman.Add(n + (slot.replacement
                    ? ": " + clip.name + " has no Humanoid motion. Check source rig."
                    : ": empty Replacement uses Generic original."));
                if (slot.original.isLooping != clip.isLooping)
                {
                    string change = n + " needs Loop Time " + (slot.original.isLooping ? "ON" : "OFF");
                    if (matchLoops) loopChanges.Add(change + " (on generated copy)");
                    else errors.Add(change + ". Enable Match loops on copies or edit source.");
                }
                if (Timed.Contains(n) && !(slot.transitionPercent > 0 && slot.transitionPercent <= 100))
                    errors.Add(n + " needs a transition after 0% and at or before 100%.");
                if (n == "HardLanding" && !(slot.exitPercent > 0 && slot.exitPercent < slot.transitionPercent))
                    errors.Add("HardLanding must restore input before the HFSM transition.");
            }
            if (requireHumanoid || human > 0) errors.AddRange(nonHuman);
            if (errors.Count == 0 && human != 0 && human != Names.Length)
                errors.Add("Incomplete Humanoid set.");
            report = errors.Count == 0 ? "13 slots ready. Check skeleton compatibility and event timing in Play Mode." :
                string.Join("\n", errors);
            if (loopChanges.Count > 0) report += "\n" + string.Join("\n", loopChanges);
            EditorUtility.SetDirty(this);
            return errors.Count == 0;
        }

        [Button("Build Humanoid preview (Idle, Walk, Run)"), DisableInPlayMode]
        void Preview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!baseline || motions.Count != Names.Length ||
                Names.Any(n => motions.Count(x => x != null && x.Label == n && baseline.animationClips.Contains(x.original)) != 1))
            {
                report = "Recreate the profile from MovementLab_Locomotion.";
                EditorUtility.SetDirty(this);
                return;
            }
            var issues = new List<string>();
            foreach (string name in new[] { "Idle", "Walk", "Run" })
            {
                var clip = motions.Single(x => x.Label == name).replacement;
                if (!clip || !clip.humanMotion || clip.legacy || !clip.isLooping || clip.length <= 0f)
                    issues.Add(name + " needs a looping Humanoid clip in Replacement.");
                else if (name == "Idle" && clip.length < 0.8f)
                    issues.Add("Choose an Idle loop at least 0.8 seconds long for placeholder events.");
            }
            if (issues.Count > 0)
            {
                report = string.Join("\n", issues);
                EditorUtility.SetDirty(this);
                return;
            }
            Generate(true);
        }

        [Button("Build new override controller"), DisableInPlayMode]
        void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !ValidateProfile()) return;
            Generate(false);
        }

        // Preview only. Keep the event after the incoming blend and within the idle loop.
        static void AddPreviewEvents(string name, List<AnimationEvent> events)
        {
            if (!Timed.Contains(name)) return;
            float time = .40f;
            if (name == "Dash") time = .37f;
            if (name == "Roll") time = .68f;
            if (name == "HardLanding")
            {
                events.Add(new AnimationEvent { functionName = Exit, time = .42f });
                time = .70f;
            }
            events.Add(new AnimationEvent { functionName = Transition, time = time });
        }

        void Generate(bool preview)
        {
            string path = EditorUtility.SaveFilePanelInProject("Save new override", preview ? "AC_Humanoid_Preview" : "Movement_Test", "overrideController",
                "Choose a runtime folder outside Editor and Resources.");
            if (string.IsNullOrEmpty(path)) return;
            if (path.Split('/').Any(p => p.Equals("Editor",StringComparison.OrdinalIgnoreCase)))
            {
                Debug.LogWarning("Save the override outside Editor folders.");
                return;
            }
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            string parent = path.Substring(0,path.LastIndexOf('/'));
            string stem = System.IO.Path.GetFileNameWithoutExtension(path);
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(parent,stem + "_Clips"));
            if (string.IsNullOrEmpty(folder)) return;
            var overrides = new List<KeyValuePair<AnimationClip,AnimationClip>>();
            foreach (var slot in motions)
            {
                var source = slot.Source;
                if (preview)
                {
                    string key = slot.Label == "Sprint" ? "Run" :
                        (slot.Label == "Walk" || slot.Label == "Run" ? slot.Label : "Idle");
                    source = motions.Single(x => x.Label == key).replacement;
                }
                var copy = Instantiate(source);
                copy.hideFlags = HideFlags.None;
                copy.name = slot.Label;
                if (!preview && matchLoops && source.isLooping != slot.original.isLooping)
                {
                    var settings = AnimationUtility.GetAnimationClipSettings(copy);
                    settings.loopTime = slot.original.isLooping;
                    AnimationUtility.SetAnimationClipSettings(copy, settings);
                    if (copy.isLooping != slot.original.isLooping)
                    {
                        DestroyImmediate(copy);
                        report = "Could not set Loop Time for " + slot.Label + ". Check the source clip. No new controller was built.";
                        EditorUtility.SetDirty(this);
                        return;
                    }
                }
                // Replace only movement callbacks. Keep audio, VFX and other unrelated events.
                var events = preview ? new List<AnimationEvent>() : AnimationUtility.GetAnimationEvents(source)
                    .Where(e =>
                    {
                        string function = e.functionName ?? "";

                        return !function.StartsWith(
                            Prefix,
                            StringComparison.Ordinal)
                            && !function.StartsWith(
                            "TriggerOnMovementsStateAnimation",
                            StringComparison.Ordinal);
                    })
                    .ToList();
                if (preview) AddPreviewEvents(slot.Label, events);
                else if (slot.Label == "HardLanding")
                    events.Add(new AnimationEvent { functionName = Exit, time = copy.length * slot.exitPercent / 100f });
                if (!preview && Timed.Contains(slot.Label))
                    events.Add(new AnimationEvent { functionName = Transition, time = copy.length * slot.transitionPercent / 100f });
                AnimationUtility.SetAnimationEvents(copy,events.OrderBy(e => e.time).ToArray());
                AssetDatabase.CreateAsset(copy,folder + "/" + slot.Label + ".anim");
                overrides.Add(new KeyValuePair<AnimationClip,AnimationClip>(slot.original,copy));
            }
            var output = new AnimatorOverrideController(baseline);
            output.ApplyOverrides(overrides);
            AssetDatabase.CreateAsset(output,path);
            lastBuild = output;
            report = (preview ? "Preview only. Sprint uses Run. Other missing motions use Idle. " : "") + "Created " + path + "\nAssign Last Build to the test model Animator.";
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(output);
        }
    }
}
