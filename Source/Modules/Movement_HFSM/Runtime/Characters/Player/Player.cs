using UnityEngine;
using Sirenix.OdinInspector;

namespace GenshinImpactMovementSystem
{
    [RequireComponent(typeof(PlayerInput))]
    
    public class Player : MonoBehaviour
    {
        [field: TabGroup("HFSM", "Movement")]
        [field: InlineEditor(InlineEditorObjectFieldModes.Foldout)]
        [field : SerializeField] public PlayerSO Data {get; private set;}

        [field: TabGroup("HFSM", "Grounding")]
        [field : SerializeField] public PlayerCapsuleColliderUtility ColliderUtility {get; private set;}
        [field: TabGroup("HFSM", "Grounding")]
        [field : SerializeField] public PlayerLayerData LayerData {get; private set;}

        
        //[field : SerializeField] public PlayerCameraUtility CameraUtility {get; private set;}

        [field: TabGroup("HFSM", "Animation")]
        [field : SerializeField] public PlayerAnimationData AnimationData {get; private set;}
        
        public Rigidbody RigidBody{get; private set;}
        public Animator Animator {get; private set;}

        public Transform MainCameraTransform {get; private set;}
        
        public PlayerInput Input{get; private set;}
        [SerializeField, TabGroup("HFSM", "Stops")]
        [Tooltip("Disable for the original Walk/Run/Sprint stop mapping.")]
        private bool adaptiveStops = true;

        [SerializeField, Min(0f), TabGroup("HFSM", "Stops")]
        private float mediumSpeed = 1.8f;
        [SerializeField, Min(0f), TabGroup("HFSM", "Stops")]
        private float hardSpeed = 4.1f;
        [SerializeField, Range(.02f, .4f), TabGroup("HFSM", "Stops")]
        [Tooltip("Seconds for recent horizontal velocity to approach 63% of a steady speed.")]
        private float stopResponse = .12f;

        private Vector3 recentMotion;
        [ShowInInspector, ReadOnly, TabGroup("HFSM", "Stops")]
        private float ReleaseSpeed { get; set; }
        [ShowInInspector, ReadOnly, TabGroup("HFSM", "Stops")]
        private float SustainedSpeed { get; set; }
        [ShowInInspector, ReadOnly, TabGroup("HFSM", "Stops")]
        private float DecisionSpeed { get; set; }
        [ShowInInspector, ReadOnly, TabGroup("HFSM", "Stops")]
        private string LastStop { get; set; } = "No movement release yet";

        private Vector3 PlanarVelocity()
        {
            Vector3 v = RigidBody.linearVelocity;
            v.y = 0f;
            return v;
        }

        private void SampleGroundMotion()
        {
            // Keep history across gait switches. Don't bank dash burst, knockback or falls.
            if (IsLocomotionLocked || !(movementStateMachine.Current is PlayerMovingState))
            {
                recentMotion = Vector3.zero;
                return;
            }
            float k = 1f - Mathf.Exp(-Time.fixedDeltaTime / Mathf.Max(.001f, stopResponse));
            recentMotion = Vector3.Lerp(recentMotion, PlanarVelocity(), k);
        }

        public enum StopKind { None, Light, Medium, Hard }

        private StopKind SelectStop(StopKind fallback, Vector3 v, out float sustained, out float score)
        {
            sustained = Mathf.Max(0f, Vector3.Dot(recentMotion, v.normalized));
            score = Mathf.Min(v.magnitude, sustained);
            if (!adaptiveStops) return fallback;
            float medium = Mathf.Max(.01f, mediumSpeed);
            float hard = Mathf.Max(medium + .01f, hardSpeed);
            return score >= hard ? StopKind.Hard : score >= medium ? StopKind.Medium : StopKind.Light;
        }

        internal void RequestGroundStop(PlayerStoppingState original)
        {
            var machine = movementStateMachine;
            if (!(machine.Current is PlayerMovingState)) return;
            Vector3 v = PlanarVelocity();
            ReleaseSpeed = v.magnitude;
            StopKind fallback = original == machine.HardStoppingState ? StopKind.Hard :
                original == machine.MediumStoppingState ? StopKind.Medium : StopKind.Light;
            StopKind kind = SelectStop(fallback, v, out float sustained, out float score);
            SustainedSpeed = sustained;
            DecisionSpeed = score;
            PlayerStoppingState selected = machine.LightStoppingState;
            if (kind == StopKind.Medium) selected = machine.MediumStoppingState;
            if (kind == StopKind.Hard) selected = machine.HardStoppingState;
            LastStop = machine.Current.GetType().Name + " → " + selected.GetType().Name;
            recentMotion = Vector3.zero;
            machine.ChangeState(selected);
        }

        // Value snapshot only. A prediction must never consume input or change the stop history.
        public struct GroundForecast
        {
            public Vector2 input;
            public float speed, turnSeconds, braking;
            public StopKind stop;
            public bool stopping;
        }

        public bool TryGetGroundForecast(out GroundForecast f)
        {
            f = default;
            var m = movementStateMachine;
            if (m == null || !isActiveAndEnabled || IsLocomotionLocked || !Data || !RigidBody) return false;
            var state = m.Current;
            if (state == m.IdlingState) return true;
            var data = m.ReusableData;
            if (state is PlayerStoppingState)
            {
                f.stopping = true;
                f.stop = state == m.HardStoppingState ? StopKind.Hard :
                    state == m.MediumStoppingState ? StopKind.Medium : StopKind.Light;
                f.braking = data.MovementDecelerationForce;
                return true;
            }
            if (!(state is PlayerMovingState)) return false;
            var ground = Data.GroundedData;
            f.input = data.MovementInput;
            f.speed = ground.BaseSpeed * data.MovementSpeedModifier * data.MovementOnSlopesSpeedModifier;
            f.turnSeconds = data.TimeToReachTargetRotation.y;
            var fallback = state == m.SprintingState ? StopKind.Hard :
                state == m.RunningState ? StopKind.Medium : StopKind.Light;
            f.stop = SelectStop(fallback, PlanarVelocity(), out _, out _);
            var stops = ground.StopData;
            f.braking = f.stop == StopKind.Hard ? stops.HardDeceleratingForce :
                f.stop == StopKind.Medium ? stops.MediumDeceleratingForce : stops.LightDeceleratingForce;
            return true;
        }

        private PlayerMovementStateMachine movementStateMachine;

        [TabGroup("HFSM", "Live")]
        [Tooltip("Stops existing horizontal momentum when a combat reaction locks locomotion. Vertical velocity is preserved for gravity/falling.")]
        [SerializeField] private bool stopHorizontalVelocityOnLock = true;

        // A combat reaction can suppress locomotion without disabling this
        // component or halting the movement HFSM's Update/PhysicsUpdate.
        public bool IsLocomotionLocked { get; private set; }

        public void SetLocomotionLocked(bool locked)
        {
            if (IsLocomotionLocked == locked)
                return;

            IsLocomotionLocked = locked;

            if (!locked)
                return;

            if (movementStateMachine != null)
                movementStateMachine.ReusableData.MovementInput = Vector2.zero;

            if (stopHorizontalVelocityOnLock && RigidBody != null)
            {
                Vector3 velocity = RigidBody.linearVelocity;
                RigidBody.linearVelocity = new Vector3(0f, velocity.y, 0f);
            }
        }

        public bool HasController => Animator != null && Animator.runtimeAnimatorController != null;
        [SerializeField, TabGroup("HFSM", "Animation")]
        private bool previewWithoutAnimator;
        [ShowInInspector, ReadOnly, TabGroup("HFSM", "Live")]
        private string CurrentState => movementStateMachine?.Current?.GetType().Name ?? "Stopped";
        [ShowInInspector, ReadOnly, TabGroup("HFSM", "Live")]
        private Vector3 Velocity => RigidBody ? RigidBody.linearVelocity : Vector3.zero;

        // Only supply missing clip transitions in the capsule test scene.
        private void PreviewTransition()
        {
            if (!previewWithoutAnimator || HasController) return;
            var state = movementStateMachine.Current;
            float seconds;
            if (state is PlayerDashingState) seconds = .23f;
            else if (state is PlayerRollingState) seconds = .55f;
            else if (state is PlayerHardLandingState) seconds = .48f;
            else if (state is PlayerLightLandingState || state is PlayerStoppingState) seconds = .22f;
            else return;
            if (Time.time - movementStateMachine.EnteredAt >= seconds)
                movementStateMachine.OnAnimationTransitionEvent();
        }

        private void Awake()
        {
            RigidBody = GetComponent<Rigidbody>();
            Animator = GetComponentInChildren<Animator>();
            Input = GetComponent<PlayerInput>();

            ColliderUtility.Initialize(gameObject);
            ColliderUtility.TriggerColliderData.Initialize();
            ColliderUtility.CalculatedCapsuleColliderDimensions();
            //CameraUtility.Initialize();
            AnimationData.Initialize();

            MainCameraTransform = Camera.main.transform;
            
            movementStateMachine = new PlayerMovementStateMachine(this);
        }

        [Button("Apply dimensions"), TabGroup("HFSM", "Grounding")]
        private void RefreshDimensions()
        {
            if (!GetComponent<CapsuleCollider>() || ColliderUtility?.TriggerColliderData?.GroundCheckCollider == null)
            {
                Debug.LogWarning("Assign the capsule and ground trigger first.", this);
                return;
            }
            ColliderUtility.Initialize(gameObject);
            ColliderUtility.TriggerColliderData.Initialize();
            ColliderUtility.CalculatedCapsuleColliderDimensions();
        }

        private void Start()
        {
            movementStateMachine.ChangeState(movementStateMachine.IdlingState);
        }

        private void OnTriggerEnter(Collider collider)
        {
            movementStateMachine.OnTriggerEnter(collider);
        }

        private void OnTriggerExit(Collider collider)
        {
            movementStateMachine.OnTriggerExit(collider);
        }

        private void Update()
        {
            if (!IsLocomotionLocked)
            {
                movementStateMachine.HandleInput();
            }
            else
            {
                // Keep state updates active while suppressing player movement.
                movementStateMachine.ReusableData.MovementInput = Vector2.zero;
            }

            movementStateMachine.Update();
            PreviewTransition();

            // Some derived states may update reusable input during Update().
            if (IsLocomotionLocked)
                movementStateMachine.ReusableData.MovementInput = Vector2.zero;
        }

        private void FixedUpdate()
        {
            if (IsLocomotionLocked)
                movementStateMachine.ReusableData.MovementInput = Vector2.zero;

            // Ground checks, gravity, and state transitions continue running.
            SampleGroundMotion();
            movementStateMachine.PhysicsUpdate();
        }

        public void OnMovementStateAnimationEnterEvent()
        {
            movementStateMachine.OnAnimationEnterEvent();
        }

        public void OnMovementStateAnimationExitEvent()
        {
            movementStateMachine.OnAnimationExitEvent();
        }

        public void OnMovementStateAnimationTransitionEvent()
        {
            movementStateMachine.OnAnimationTransitionEvent();
        }
    }
}
