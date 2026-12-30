#if UNITY_EDITOR
using System;
using System.Text;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Sirenix.OdinInspector;
using Sirenix.OdinInspector.Editor;
using Bone = UnityEngine.HumanBodyBones;

namespace MovementLab.EditorTools
{
    public sealed class HumanoidRigProbe : OdinEditorWindow
    {
        [MenuItem("Tools/Movement Lab/Humanoid Rig Probe")]
        static void OpenProbe() => GetWindow<HumanoidRigProbe>("Rig Probe").Show();

        [InfoBox("Edit Mode • Drop model assets with a Humanoid Animator. Only transforms and the Avatar are used. Disable Optimize Game Objects if bones are unavailable.")]
        [AssetsOnly] public GameObject ReferenceA;
        [AssetsOnly] public GameObject CharacterB;
        [AssetsOnly] public AnimationClip Walk;
        [AssetsOnly] public AnimationClip Run;
        [AssetsOnly] public AnimationClip Idle;
        [NonSerialized, ShowInInspector, Sirenix.OdinInspector.ReadOnly, MultiLineProperty(22), PropertyOrder(10)]
        public string Report = "";

        [Button("Compare assigned clips", ButtonSizes.Large)]
        void Compare()
        {
            Report = "";
            if (EditorApplication.isPlayingOrWillChangePlaymode || !ReferenceA || !CharacterB ||
                ReferenceA == CharacterB || (!Walk && !Run && !Idle))
            {
                Report = "In Edit Mode assign two different model assets and at least one clip.";
                return;
            }
            var log = new StringBuilder("Rig Probe 1 • in place • Foot IK off • 61 samples per clip\n");
            log.AppendLine("A reference / B character. Distances are % of each rig's leg length unless marked.");
            log.AppendLine("Angles in degrees. Positive trunk = forward. Head change = up relative to imported pose.");
            log.AppendLine("Nod values are muscle units. Root Y is the Animator object, not the source curve.");
            void Pair(string label, AnimationClip clip)
            {
                if (!clip) return;
                log.AppendLine($"\n{label}  {F(clip.length)} s");
                if (!clip.humanMotion || clip.legacy || clip.length <= 0)
                {
                    log.AppendLine("Use a non-legacy Humanoid clip with positive duration.");
                    return;
                }
                try
                {
                    var a = Measure(ReferenceA, clip, "A", log);
                    var b = Measure(CharacterB, clip, "B", log);
                    if (!a.valid || !b.valid) log.AppendLine("Inconclusive. Check sampling with Walk or Run.");
                    else if (a.hip.Span < .1f) log.AppendLine("A has too little hip travel for a useful ratio.");
                    else log.AppendLine("B/A normalized hip travel = " + F(b.hip.Span/a.hip.Span) + "x");
                }
                catch(Exception e) { log.AppendLine("Stopped this pair: " + e.Message); }
            }
            Pair("Walk", Walk);
            Pair("Run", Run);
            Pair("Idle", Idle);
            Report = log.ToString();
        }

        [Button("Copy report")]
        void CopyReport() => EditorGUIUtility.systemCopyBuffer = Report ?? "";

        static string F(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

        sealed class Metric
        {
            float min = float.PositiveInfinity, max = float.NegativeInfinity, sum;
            int n;
            public float Span => max-min;
            public float Mean => sum/n;
            public void Add(float v)
            {
                if (float.IsNaN(v) || float.IsInfinity(v)) throw new Exception("Invalid pose value.");
                min = Mathf.Min(min,v);
                max = Mathf.Max(max,v);
                sum += v;
                n++;
            }
        }

        sealed class Result
        {
            public Metric hip = new Metric(), gap = new Metric(), root = new Metric(),
                left = new Metric(), right = new Metric(), trunk = new Metric(),
                pitch = new Metric(), nod = new Metric(), neckNod = new Metric();
            public bool valid;
        }

        // Build only transform paths. No prefab scripts, renderers, constraints or controllers.
        static void Build(Transform source, Transform target)
        {
            foreach (Transform s in source)
            {
                var t = new GameObject(s.name).transform;
                t.SetParent(target,false);
                t.localPosition = s.localPosition;
                t.localRotation = s.localRotation;
                t.localScale = s.localScale;
                Build(s,t);
            }
        }

        static Result Measure(GameObject asset, AnimationClip clip, string id, StringBuilder log)
        {
            var sources = asset.GetComponentsInChildren<Animator>(true);
            if (sources.Length != 1 || !sources[0].avatar || !sources[0].avatar.isValid ||
                !sources[0].avatar.isHuman || !sources[0].hasTransformHierarchy)
                throw new Exception(id + " needs one valid Humanoid Animator and exposed hierarchy. Try the model FBX.");
            var src = sources[0];
            var scene = EditorSceneManager.NewPreviewScene();
            PlayableGraph graph = default;
            try
            {
                var go = new GameObject(src.name);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                var root = go.transform;
                root.localScale = src.transform.localScale;
                Build(src.transform,root);
                var anim = go.AddComponent<Animator>();
                anim.avatar = src.avatar;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;
                anim.fireEvents = false;
                graph = PlayableGraph.Create("Movement Lab Probe");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph,"Pose",anim);
                var player = AnimationClipPlayable.Create(graph,clip);
                player.SetApplyFootIK(false);
                player.SetApplyPlayableIK(false);
                output.SetSourcePlayable(player);
                graph.Play();
                anim.Rebind();
                Transform Get(Bone b) => anim.GetBoneTransform(b) ??
                    throw new Exception(id + " missing " + b);
                var h = Get(Bone.Hips);
                var head = Get(Bone.Head);
                var neck = anim.GetBoneTransform(Bone.Neck);
                var l = Get(Bone.LeftFoot);
                var r = Get(Bone.RightFoot);
                float Leg(Bone thigh, Bone calf, Transform foot)
                {
                    var knee = Get(calf);
                    return Vector3.Distance(Get(thigh).position,knee.position) +
                           Vector3.Distance(knee.position,foot.position);
                }
                float leg = .5f*(Leg(Bone.LeftUpperLeg,Bone.LeftLowerLeg,l) +
                                 Leg(Bone.RightUpperLeg,Bone.RightLowerLeg,r));
                if (!(leg > .0001f)) throw new Exception(id + " invalid leg length.");
                float scale = 100/leg;
                Vector3 P(Transform t) => Quaternion.Inverse(root.rotation)*(t.position-root.position)*scale;
                Quaternion Q() => Quaternion.Inverse(root.rotation)*head.rotation;
                var rest = Q();
                var axis = neck ? neck : head;
                float Lean()
                {
                    var v = P(axis)-P(h);
                    return Mathf.Atan2(v.z,v.y)*Mathf.Rad2Deg;
                }
                float baseLean = Lean();
                var m = new Result();
                var pose = new HumanPose();
                int nod = Array.IndexOf(HumanTrait.MuscleName,"Head Nod Down-Up");
                int neckIndex = Array.IndexOf(HumanTrait.MuscleName,"Neck Nod Down-Up");
                float[] first = null;
                float delta = 0;
                using (var handler = new HumanPoseHandler(anim.avatar,root))
                {
                    for(int i=0;i<=60;i++)
                    {
                        player.SetTime(clip.length*(i/60.0)*.99999);
                        graph.Evaluate(0);
                        handler.GetHumanPose(ref pose);
                        if (first == null) first = (float[])pose.muscles.Clone();
                        for(int j=0;j<first.Length;j++)
                            delta = Mathf.Max(delta,Mathf.Abs(first[j]-pose.muscles[j]));
                        float y = P(h).y, ly = P(l).y, ry = P(r).y;
                        m.hip.Add(y);
                        m.left.Add(ly);
                        m.right.Add(ry);
                        m.gap.Add(y-(ly+ry)*.5f);
                        m.root.Add(root.position.y*scale);
                        m.trunk.Add(Lean());
                        Vector3 face = Q()*Quaternion.Inverse(rest)*Vector3.forward;
                        m.pitch.Add(Mathf.Asin(Mathf.Clamp(face.y,-1,1))*Mathf.Rad2Deg);
                        if(nod>=0) m.nod.Add(pose.muscles[nod]);
                        if(neckIndex>=0) m.neckNod.Add(pose.muscles[neckIndex]);
                    }
                }
                m.valid = delta > .0001f;
                log.AppendLine($"{id}  leg {F(leg)} units | trunk endpoint {(neck ? "neck" : "head")} | upper chest {(anim.GetBoneTransform(Bone.UpperChest) ? "yes" : "no")}");
                log.AppendLine($"  Y ranges  hips {F(m.hip.Span)} | hips minus mean ankle {F(m.gap.Span)} | root {F(m.root.Span)}");
                log.AppendLine($"  Ankle Y ranges  L {F(m.left.Span)}  R {F(m.right.Span)}");
                log.AppendLine($"  Trunk initial {F(baseLean)}  mean {F(m.trunk.Mean)} | head change mean {F(m.pitch.Mean)}  range {F(m.pitch.Span)}");
                if(nod>=0 && neckIndex>=0) log.AppendLine($"  Mean nod  head {F(m.nod.Mean)}  neck {F(m.neckNod.Mean)}");
                log.AppendLine($"  Max muscle change {F(delta)}" + (m.valid ? "" : " • STATIC OR SAMPLING FAILED"));
                return m;
            }
            finally
            {
                try { if(graph.IsValid()) graph.Destroy(); }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }
    }
}
#endif
