using System.Collections.Generic;
using UnityEngine;
using Sirenix.OdinInspector;

namespace GenshinImpactMovementSystem
{
    // Install on the visual Animator child. This component owns its local position during corrections.
    [DisallowMultipleComponent, RequireComponent(typeof(Animator)), DefaultExecutionOrder(500)]
    public sealed class ClipPoseOffsets : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Entry
        {
            public bool active = true;
            [AssetsOnly] public AnimationClip clip;
            [Min(0), Tooltip("0 = base layer. Higher layers opt in to moving the entire model.")]
            public int layer;
            [Tooltip("Player-local X right, Y up, Z forward.")]
            public Vector3 offset;
            [Tooltip("Horizontal: normalized state time. Vertical: multiplier for XYZ. Match the ends for loops.")]
            public AnimationCurve amount = AnimationCurve.Linear(0, 1, 1, 1);
            [InfoBox("Optional. Ends the HFSM Dash early at normal speed. Applies only on layer 0, after the entry blend. The original event still sets the latest exit.")]
            public bool shortenDash;
            [ShowIf(nameof(shortenDash)), Min(1)]
            public int dashExitFrame = 1;

            [ShowIf(nameof(shortenDash)), ShowInInspector, Sirenix.OdinInspector.ReadOnly]
            public string Timing
            {
                get
                {
                    if (!clip || clip.frameRate <= 0) return "Select a clip";
                    float frame = OriginalExitFrame(clip);
                    string original = frame < 0 ? "none" : frame.ToString("0.##");
                    string note = frame >= 0 && dashExitFrame >= frame ? " (original event wins)" : "";
                    return $"Original exit frame {original} | requested {dashExitFrame / clip.frameRate:0.000}s{note}";
                }
            }

            public string Label => clip ? clip.name + "  /  Layer " + layer : "Choose a clip";
        }

        [InfoBox("Add only the clips you want to correct. Disable StopPoseOffsets first. Each clip/layer pair uses its first enabled entry.")]
        public bool applyOffsets = true;
        [ValueDropdown(nameof(Choices)), ShowInInspector, System.NonSerialized]
        public AnimationClip pick;
        [ShowInInspector, System.NonSerialized, Min(0)] public int pickLayer;

        IEnumerable<ValueDropdownItem<AnimationClip>> Choices()
        {
            var a = GetComponent<Animator>();
            var controller = a ? a.runtimeAnimatorController : null;
            if (!controller) yield break;
            var seen = new HashSet<AnimationClip>();
            if (controller is AnimatorOverrideController overrides)
            {
                var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(overrides.overridesCount);
                overrides.GetOverrides(pairs);
                foreach (var pair in pairs)
                {
                    var clip = pair.Value ? pair.Value : pair.Key;
                    if (clip && seen.Add(clip))
                        yield return Choice(clip, seen.Count, pair.Key ? pair.Key.name : "");
                }
            }
            else
            {
                foreach (var clip in controller.animationClips)
                    if (clip && seen.Add(clip)) yield return Choice(clip, seen.Count, "");
            }
        }

        static ValueDropdownItem<AnimationClip> Choice(AnimationClip clip, int index, string slot)
        {
            string label = index + ". " + clip.name;
            if (slot.Length > 0 && slot != clip.name) label += "  (" + slot + ")";
            return new ValueDropdownItem<AnimationClip>(label, clip);
        }

        static float OriginalExitFrame(AnimationClip clip)
        {
            float first = -1;
            foreach (var ev in clip.events)
                if (ev.functionName == "TriggerOnMovementStateAnimationTransitionEvent" &&
                    (first < 0 || ev.time * clip.frameRate < first))
                    first = ev.time * clip.frameRate;
            return first;
        }

        [Button("Find Dash in controller"), PropertyOrder(1)]
        void FindDash()
        {
            AnimationClip found = null;
            foreach (var choice in Choices())
            {
                if (choice.Text.IndexOf("dash", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (found && found != choice.Value)
                {
                    Debug.LogWarning("Multiple Dash candidates. Select just the Dash clip from Pick.", this);
                    return;
                }
                found = choice.Value;
            }
            if (!found)
            {
                Debug.LogWarning("No Dash name found. Select just the Dash clip from Pick.", this);
                return;
            }
            pick = found;
            pickLayer = 0;
            foreach (var e in entries)
                if (e != null && e.clip == found && e.layer == 0) return;
            AddSelected();
        }

        [Button("Add selected clip"), PropertyOrder(1)]
        void AddSelected()
        {
            if (!pick || pickLayer < 0) return;
            foreach (var e in entries)
                if (e != null && e.clip == pick && e.layer == pickLayer)
                {
                    Debug.LogWarning("Already listed. Edit or enable the existing entry.", this);
                    return;
                }
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(this, "Add clip offset");
#endif
            float frame = OriginalExitFrame(pick);
            entries.Add(new Entry { clip = pick, layer = pickLayer,
                dashExitFrame = Mathf.Max(1, Mathf.FloorToInt(frame * .8f)) });
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this))
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
#endif
        }

        [PropertyOrder(2), ListDrawerSettings(ListElementLabelName = nameof(Entry.Label))]
        public List<Entry> entries = new List<Entry>();

        [PropertyOrder(3), ShowInInspector, Sirenix.OdinInspector.ReadOnly]
        public Vector3 AppliedOffset { get; private set; }
        [PropertyOrder(4), ShowInInspector, Sirenix.OdinInspector.ReadOnly]
        public AnimationClip StrongestMatch { get; private set; }
        [PropertyOrder(5), ShowInInspector, Sirenix.OdinInspector.ReadOnly]
        public float MatchWeight { get; private set; }
        [PropertyOrder(6), ShowInInspector, Sirenix.OdinInspector.ReadOnly]
        public float MatchTime { get; private set; }

        readonly List<AnimatorClipInfo> clips = new List<AnimatorClipInfo>(8);
        Animator anim;
        Vector3 home;
        bool ownsPosition;

        void OnEnable()
        {
            anim = GetComponent<Animator>();
            if (!transform.parent || GetComponent<Rigidbody>() || GetComponent<Player>() || anim.applyRootMotion)
            {
                Debug.LogWarning("Use the visual Animator child with Apply Root Motion off.", this);
                enabled = false;
            }
        }

        Player owner;
        bool sent;
        [PropertyOrder(7), ShowInInspector, Sirenix.OdinInspector.ReadOnly]
        public string DashStatus { get; private set; } = "Waiting for Dash";

        void CheckDash()
        {
            if (!anim.isActiveAndEnabled || !anim.runtimeAnimatorController ||
                !anim.isInitialized || anim.applyRootMotion || !transform.parent) return;
            if (!owner || owner.transform != transform.parent)
                owner = transform.parent.GetComponent<Player>();
            if (!owner || !owner.isActiveAndEnabled || owner.Animator != anim || owner.IsLocomotionLocked) return;
            if (!anim.GetBool(owner.AnimationData.DashParameterHash))
            {
                sent = false;
                return;
            }
            if (sent) return;
            // Never deliver a movement callback while the old state is blending out.
            if (anim.IsInTransition(0))
            {
                DashStatus = "Waiting for entry blend";
                return;
            }
            if (anim.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash("Dash")) return;
            anim.GetCurrentAnimatorClipInfo(0, clips);
            if (clips.Count != 1) return;
            AnimationClip playing = clips[0].clip;
            if (!playing || playing.isLooping || playing.frameRate <= 0) return;
            foreach (var e in entries)
            {
                if (e == null || !e.active || e.layer != 0 || e.clip != playing) continue;
                if (!e.shortenDash) return;
                float frame = anim.GetCurrentAnimatorStateInfo(0).normalizedTime * playing.length * playing.frameRate;
                if (frame < Mathf.Max(1, e.dashExitFrame))
                {
                    DashStatus = "Waiting for cutoff";
                    return;
                }
                sent = true;
                DashStatus = $"Requested {e.dashExitFrame}, exited at {frame:0.0}";
                owner.OnMovementStateAnimationTransitionEvent();
                return;
            }
            DashStatus = "No matching Dash entry";
        }

        void LateUpdate()
        {
            CheckDash();
            ClearMatch();
            Vector3 delta = Vector3.zero;
            if (applyOffsets && anim.isActiveAndEnabled && anim.runtimeAnimatorController &&
                anim.isInitialized && !anim.applyRootMotion && transform.parent && entries.Count > 0)
            {
                for (int layer = 0; layer < anim.layerCount; layer++)
                {
                    bool used = false;
                    foreach (var e in entries)
                        if (e != null && e.active && e.clip && e.layer == layer) { used = true; break; }
                    if (!used) continue;
                    float w = layer == 0 ? 1f : Mathf.Clamp01(anim.GetLayerWeight(layer));
                    if (w <= 0f) continue;
                    anim.GetCurrentAnimatorClipInfo(layer, clips);
                    delta += Sample(layer, w, anim.GetCurrentAnimatorStateInfo(layer));
                    if (anim.IsInTransition(layer))
                    {
                        anim.GetNextAnimatorClipInfo(layer, clips);
                        delta += Sample(layer, w, anim.GetNextAnimatorStateInfo(layer));
                    }
                }
            }
            if (delta.sqrMagnitude <= 0f) { Restore(); return; }
            if (!ownsPosition) home = transform.localPosition;
            transform.localPosition = home + delta;
            AppliedOffset = delta;
            ownsPosition = true;
        }

        Vector3 Sample(int layer, float layerWeight, AnimatorStateInfo state)
        {
            Vector3 result = Vector3.zero;
            foreach (var info in clips)
            {
                var clip = info.clip;
                if (!clip || info.weight <= 0f) continue;
                foreach (var e in entries)
                {
                    if (e == null || !e.active || e.layer != layer || e.clip != clip) continue;
                    float t = clip.isLooping ? Mathf.Repeat(state.normalizedTime, 1f)
                                             : Mathf.Clamp01(state.normalizedTime);
                    // Animator clip weights already include the state crossfade.
                    float w = info.weight * layerWeight;
                    float scale = e.amount == null || e.amount.length == 0 ? 1f : e.amount.Evaluate(t);
                    result += e.offset * (scale * w);
                    if (w > MatchWeight) { StrongestMatch = clip; MatchTime = t; MatchWeight = w; }
                    break;
                }
            }
            return result;
        }

        void ClearMatch()
        {
            StrongestMatch = null;
            MatchTime = MatchWeight = 0f;
        }

        void Restore()
        {
            if (ownsPosition) transform.localPosition = home;
            AppliedOffset = Vector3.zero;
            ownsPosition = false;
        }

        void OnDisable() { sent = false; ClearMatch(); Restore(); }
    }
}
