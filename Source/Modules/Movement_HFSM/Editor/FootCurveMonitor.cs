using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MovementLab.EditorTools
{
    // Editor only. Observes the final Animator output without writing to the pose.
    public sealed class FootCurveMonitor : EditorWindow
    {
        const string Left = "walk_left_foot";
        const string Right = "walk_right_foot";
        [SerializeField] Animator animator;
        [SerializeField] RuntimeAnimatorController controller;
        [SerializeField] AnimationClip clip;
        string clipInfo = "";
        Vector2 scroll;

        [MenuItem("Tools/Movement/Foot curve monitor")]
        static void Open() => GetWindow<FootCurveMonitor>("Foot curves");

        void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

        static AnimatorController Base(RuntimeAnimatorController target)
        {
            while (target is AnimatorOverrideController wrapper)
                target = wrapper.runtimeAnimatorController;
            return target as AnimatorController;
        }

        static int Status(AnimatorController graph, string key)
        {
            foreach (var p in graph.parameters)
                if (p.name == key) return p.type == AnimatorControllerParameterType.Float ? 1 : -1;
            return 0;
        }

        static string Describe(AnimationClip source, string key)
        {
            foreach (var binding in AnimationUtility.GetCurveBindings(source))
            {
                if (binding.type != typeof(Animator) || binding.propertyName != key ||
                    !string.IsNullOrEmpty(binding.path)) continue;
                var curve = AnimationUtility.GetEditorCurve(source, binding);
                if (curve == null || curve.length == 0) continue;
                float min = float.PositiveInfinity, max = float.NegativeInfinity;
                for (int i = 0; i <= 120; ++i)
                {
                    float v = curve.Evaluate(source.length * i / 120f);
                    min = Mathf.Min(min, v);
                    max = Mathf.Max(max, v);
                }
                return $"{key}   {min:0.00} to {max:0.00} (sampled)";
            }
            return key + "   no matching root Animator binding found";
        }

        void Meter(string key)
        {
            float value = animator.GetFloat(key);
            var rect = EditorGUILayout.GetControlRect(false, 22);
            EditorGUI.ProgressBar(rect, Mathf.Clamp01(value), $"{key}    {value:0.000}");
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawPanel();
            EditorGUILayout.EndScrollView();
        }

        void DrawPanel()
        {
            EditorGUILayout.LabelField("1   Controller", EditorStyles.boldLabel);
            controller = (RuntimeAnimatorController)EditorGUILayout.ObjectField(
                "Controller or override", controller, typeof(RuntimeAnimatorController), false);
            var graph = Base(controller);
            if (graph)
            {
                EditorGUILayout.HelpBox("Shared base asset\n" + AssetDatabase.GetAssetPath(graph), MessageType.Info);
                int l = Status(graph, Left), r = Status(graph, Right);
                if (l < 0 || r < 0)
                    EditorGUILayout.HelpBox("A matching parameter has the wrong type. No changes made.", MessageType.Error);
                else if (l == 1 && r == 1)
                    EditorGUILayout.LabelField("Both Float parameters present.");
                else using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode ||
                    !AssetDatabase.GetAssetPath(graph).StartsWith("Assets/")))
                {
                    if (GUILayout.Button("Add missing foot Floats to shared base"))
                    {
                        Undo.RegisterCompleteObjectUndo(graph, "Add foot parameters");
                        if (l == 0) graph.AddParameter(Left, AnimatorControllerParameterType.Float);
                        if (r == 0) graph.AddParameter(Right, AnimatorControllerParameterType.Float);
                        EditorUtility.SetDirty(graph);
                        AssetDatabase.SaveAssetIfDirty(graph);
                    }
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2   Inspect one source or generated clip", EditorStyles.boldLabel);
            var next = (AnimationClip)EditorGUILayout.ObjectField("Clip", clip, typeof(AnimationClip), false);
            if (next != clip) { clip = next; clipInfo = ""; }
            if (clip && (GUILayout.Button("Scan curves") || string.IsNullOrEmpty(clipInfo)))
                clipInfo = Describe(clip, Left) + "\n" + Describe(clip, Right);
            if (clip) EditorGUILayout.HelpBox(clipInfo, MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("3   Live values before IK", EditorStyles.boldLabel);
            animator = (Animator)EditorGUILayout.ObjectField("Scene Animator", animator, typeof(Animator), true);
            if (!Application.isPlaying || !animator || !animator.isInitialized ||
                !animator.isActiveAndEnabled || EditorUtility.IsPersistent(animator))
            {
                EditorGUILayout.HelpBox("In Play Mode drag the active model's Animator here. Pause to inspect contact.", MessageType.Info);
                return;
            }
            var active = Base(animator.runtimeAnimatorController);
            if (!active || Status(active, Left) != 1 || Status(active, Right) != 1)
            {
                EditorGUILayout.HelpBox("The live Animator needs both Float parameters.", MessageType.Warning);
                return;
            }
            if (graph && graph != active)
                EditorGUILayout.HelpBox("Live Animator uses a different base controller.", MessageType.Warning);
            Meter(Left);
            Meter(Right);
            EditorGUILayout.LabelField("Normal plant >= 0.65   |   release <= 0.30");
            EditorGUILayout.HelpBox("The bars show blended Animator values only. Step-up logic, ray hits and locks are not simulated.", MessageType.None);
        }
    }
}
