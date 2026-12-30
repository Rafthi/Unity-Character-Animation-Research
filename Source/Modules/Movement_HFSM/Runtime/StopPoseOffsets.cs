using UnityEngine;
using Sirenix.OdinInspector;

namespace GenshinImpactMovementSystem
{
    // Attach to the visual Animator child, never the physics root.
    [DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    [DefaultExecutionOrder(500)]
    public sealed class StopPoseOffsets : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Correction
        {
            [Tooltip("Player-local units. X right, Y up, Z forward. Start at zero.")]
            public Vector3 offset;
            [Tooltip("X: normalized clip time. Y: fraction of offset. Flat 1 for a constant correction.")]
            public AnimationCurve amount = AnimationCurve.Linear(0, 1, 1, 1);

            public Vector3 Sample(float time)
            {
                float t = Mathf.Clamp01(time);
                return offset * (amount == null || amount.length == 0 ? 1f : amount.Evaluate(t));
            }
        }

        [InfoBox("Visual child only. Keep Apply Root Motion off. Layer 0 states: MediumStop and HardStop.")]
        public bool applyOffsets = true;
        [FoldoutGroup("Medium Stop"), InlineProperty, HideLabel]
        public Correction medium = new Correction();
        [FoldoutGroup("Hard Stop"), InlineProperty, HideLabel]
        public Correction hard = new Correction();

        [ShowInInspector, Sirenix.OdinInspector.ReadOnly] public float MediumWeight { get; private set; }
        [ShowInInspector, Sirenix.OdinInspector.ReadOnly] public float HardWeight { get; private set; }
        [ShowInInspector, Sirenix.OdinInspector.ReadOnly] public Vector3 AppliedOffset { get; private set; }
        [ShowInInspector, Sirenix.OdinInspector.ReadOnly] public Vector3 HipsInPlayerSpace { get; private set; }

        static readonly int Medium = Animator.StringToHash("MediumStop");
        static readonly int Hard = Animator.StringToHash("HardStop");
        Animator anim;
        Vector3 home;
        bool ownsPosition;

        void OnEnable()
        {
            anim = GetComponent<Animator>();
            if (!transform.parent || GetComponent<Rigidbody>() || GetComponent<Player>() || anim.applyRootMotion)
            {
                Debug.LogWarning("StopPoseOffsets needs the visual Animator child with Apply Root Motion off. Leave the Rigidbody on Player.", this);
                enabled = false;
                return;
            }
            home = transform.localPosition;
        }

        Vector3 Sample(AnimatorStateInfo state, float weight)
        {
            if (state.shortNameHash == Medium)
            {
                MediumWeight += weight;
                return medium.Sample(state.normalizedTime) * weight;
            }
            if (state.shortNameHash == Hard)
            {
                HardWeight += weight;
                return hard.Sample(state.normalizedTime) * weight;
            }
            return Vector3.zero;
        }

        void LateUpdate()
        {
            MediumWeight = HardWeight = 0;
            if (!anim.isActiveAndEnabled || !anim.runtimeAnimatorController ||
                !anim.isInitialized || anim.applyRootMotion || !transform.parent)
            {
                Restore();
                return;
            }

            bool blending = anim.IsInTransition(0);
            float t = blending ? Mathf.Clamp01(anim.GetAnimatorTransitionInfo(0).normalizedTime) : 0f;
            Vector3 delta = Sample(anim.GetCurrentAnimatorStateInfo(0), 1f - t);
            if (blending) delta += Sample(anim.GetNextAnimatorStateInfo(0), t);

            if (applyOffsets && delta.sqrMagnitude > 0f)
            {
                transform.localPosition = home + delta;
                AppliedOffset = delta;
                ownsPosition = true;
            }
            else Restore();

            if (anim.isHuman)
            {
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                if (hips) HipsInPlayerSpace = transform.parent.InverseTransformPoint(hips.position);
            }
        }

        void Restore()
        {
            if (ownsPosition) transform.localPosition = home;
            ownsPosition = false;
            AppliedOffset = Vector3.zero;
        }

        void OnDisable()
        {
            Restore();
            MediumWeight = HardWeight = 0;
        }
    }
}
