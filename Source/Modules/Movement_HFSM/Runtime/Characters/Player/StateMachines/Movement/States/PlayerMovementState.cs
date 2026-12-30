using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GenshinImpactMovementSystem
{
    public class PlayerMovementState : IState
    {
        protected PlayerMovementStateMachine stateMachine;

        // Only the locomotion instance entered from a moving light landing opts in.
        private bool landingRecovery;
        internal void BeginLandingRecovery() => landingRecovery = true;

        protected PlayerGroundedData movementData;
        protected PlayerAirborneData airborneData;
        
        public PlayerMovementState(PlayerMovementStateMachine playerMovementStateMachine)
        {
            stateMachine = playerMovementStateMachine;

            movementData = stateMachine.Player.Data.GroundedData;
            airborneData = stateMachine.Player.Data.AirborneData;

            SetBaseCameraRecenteringData();

            InitializeData();
        }

        private void InitializeData()
        {
            SetBaseRotationData();
        }

        #region IState Methods

        public virtual void Enter()
        {
            Debug.Log("State: " + GetType().Name);

            AddInputActionsCallbacks();
        }

        public virtual void Exit()
        {
            landingRecovery = false;
            RemoveInputActionsCallbacks();
        }

        public virtual void HandleInput()
        {
            ReadMovementInput();
        }

        public virtual void Update()
        {
            
        }
        
        public virtual void PhysicsUpdate()
        {
            Move();
        }
        
        public virtual void OnAnimationEnterEvent()
        {
            
        }

        public virtual void OnAnimationExitEvent()
        {
            
        }

        public virtual void OnAnimationTransitionEvent()
        {
            
        }
        
        public virtual void OnTriggerEnter(Collider collider)
        {
            if(stateMachine.Player.LayerData.IsGroundLayer(collider.gameObject.layer))
            {
                OnContactWithGround(collider);

                return;
            }
        }
        
        public void OnTriggerExit(Collider collider)
        {
            if(stateMachine.Player.LayerData.IsGroundLayer(collider.gameObject.layer))
            {
                OnContactWithGroundExited(collider);

                return;
            }
        }

        #endregion

        #region Main Methods

        private void ReadMovementInput()
        {
            stateMachine.ReusableData.MovementInput = stateMachine.Player.IsLocomotionLocked
                ? UnityEngine.Vector2.zero
                : stateMachine.Player.Input.PlayerActions.Movement.ReadValue<UnityEngine.Vector2>();
        }

        private void Move()
        {
            // Defense-in-depth: no base locomotion force while staggering,
            // even if a derived state still holds nonzero reusable input.
            if (stateMachine.Player.IsLocomotionLocked)
                return;

            if(stateMachine.ReusableData.MovementInput == UnityEngine.Vector2.zero || stateMachine.ReusableData.MovementSpeedModifier == 0f)
            {
                return;
            }

            UnityEngine.Vector3 movementDirection = GetMovementInputDirection();

            float targetRotationYAngle = Rotate(movementDirection);

            UnityEngine.Vector3 targetRotationDirection = GetTargetRotationDirection(targetRotationYAngle);

            float movementSpeed = GetMovementSpeed();

            UnityEngine.Vector3 currentPlayerHorizontalVelocity = GetPlayerHorizontalVelocity();
            
            UnityEngine.Vector3 target = targetRotationDirection * movementSpeed;
            if (landingRecovery)
            {
                float step = Mathf.Max(.1f, target.magnitude) * Time.fixedDeltaTime / .18f;
                target = UnityEngine.Vector3.MoveTowards(currentPlayerHorizontalVelocity, target, step);
                if (target == targetRotationDirection * movementSpeed) landingRecovery = false;
            }
            stateMachine.Player.RigidBody.AddForce(target - currentPlayerHorizontalVelocity, ForceMode.VelocityChange);
        }

        private float Rotate(UnityEngine.Vector3 direction)
        {
            float directionAngle = UpdateTargetRotation(direction);

            RotateTowardsTargetRotation();

            return directionAngle;
        }

        private void UpdateTargetRotationData(float targetAngle)
        {
            stateMachine.ReusableData.CurrentTargetRotation.y = targetAngle;

            stateMachine.ReusableData.DampedTargetRotationPassedTime.y = 0f;
        }

        private float AddCameraToRotationAngle(float Angle)
        {
            Angle += stateMachine.Player.MainCameraTransform.eulerAngles.y;

            if (Angle > 360f)
            {
                Angle -= 360f;
            }

            return Angle;
        }

        private static float GetDirectionAngle(UnityEngine.Vector3 direction)
        {
            float directionAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

            if (directionAngle < 0f)
            {
                directionAngle += 360f;
            }

            return directionAngle;
        }

        #endregion

        #region Reusable Methods
        protected void StartAnimation(int animationHash)
        {
            if (stateMachine.Player.HasController) stateMachine.Player.Animator.SetBool(animationHash, true);
        }

        protected void StopAnimation(int animationHash)
        {
            if (stateMachine.Player.HasController) stateMachine.Player.Animator.SetBool(animationHash, false);
        }

        protected void SetBaseCameraRecenteringData()
        {
            stateMachine.ReusableData.BackwardsCameraRecenteringData = movementData.BackwardsCameraRecenteringData;
            stateMachine.ReusableData.SidewaysCameraRecenteringData = movementData.SidewaysCameraRecenteringData;
        }

        protected virtual void AddInputActionsCallbacks()
        {
            stateMachine.Player.Input.PlayerActions.WalkToggle.started += OnWalkToggleStarted;

            stateMachine.Player.Input.PlayerActions.Look.started += OnMouseMovementStarted;

            stateMachine.Player.Input.PlayerActions.Movement.performed += OnMovementPerformed;
            stateMachine.Player.Input.PlayerActions.Movement.canceled += OnMovementCanceled;
        }

        protected virtual void RemoveInputActionsCallbacks()
        {
            stateMachine.Player.Input.PlayerActions.WalkToggle.started -= OnWalkToggleStarted;

            stateMachine.Player.Input.PlayerActions.Look.started -= OnMouseMovementStarted;

            stateMachine.Player.Input.PlayerActions.Movement.performed -= OnMovementPerformed;
            stateMachine.Player.Input.PlayerActions.Movement.canceled -= OnMovementCanceled;
        }

        protected void SetBaseRotationData()
        {
            stateMachine.ReusableData.RotationData = movementData.BaseRotationData;
            
            stateMachine.ReusableData.TimeToReachTargetRotation = stateMachine.ReusableData.RotationData.TargetRotationReachTime;
        }

        protected UnityEngine.Vector3 GetMovementInputDirection()
        {
            return new UnityEngine.Vector3(stateMachine.ReusableData.MovementInput.x, 0f, stateMachine.ReusableData.MovementInput.y);
        }

        protected float GetMovementSpeed(bool ShouldConsiderSlopes = true)
        {
            float movementSpeed = movementData.BaseSpeed * stateMachine.ReusableData.MovementSpeedModifier;

            if(ShouldConsiderSlopes)
            {
                movementSpeed *= stateMachine.ReusableData.MovementOnSlopesSpeedModifier;
            }

            return movementSpeed;
        }

        protected UnityEngine.Vector3 GetPlayerHorizontalVelocity()
        {
            UnityEngine.Vector3 playerHorizontalVelocity = stateMachine.Player.RigidBody.linearVelocity;

            playerHorizontalVelocity.y = 0f;

            return playerHorizontalVelocity;
        }

        protected UnityEngine.Vector3 GetPlayerVerticalVelocity()
        {
            return new UnityEngine.Vector3(0f, stateMachine.Player.RigidBody.linearVelocity.y, 0f);
        }

        protected void RotateTowardsTargetRotation()
        {
            float currentYAngle = stateMachine.Player.RigidBody.rotation.eulerAngles.y;

            if(currentYAngle == stateMachine.ReusableData.CurrentTargetRotation.y)
            {
                return;
            }

            float smoothedYAngle = Mathf.SmoothDampAngle(currentYAngle, stateMachine.ReusableData.CurrentTargetRotation.y, ref stateMachine.ReusableData.DampedTargetRotationCurrentVelocity.y, stateMachine.ReusableData.TimeToReachTargetRotation.y - stateMachine.ReusableData.DampedTargetRotationPassedTime.y);
        
            stateMachine.ReusableData.DampedTargetRotationPassedTime.y += Time.deltaTime;

            UnityEngine.Quaternion targetRotation = UnityEngine.Quaternion.Euler(0f, smoothedYAngle, 0f);

            stateMachine.Player.RigidBody.MoveRotation(targetRotation);
        }
        
        protected float UpdateTargetRotation(UnityEngine.Vector3 direction, bool shouldConsiderCameraRotation = true)
        {
            float directionAngle = GetDirectionAngle(direction);

            if(shouldConsiderCameraRotation)
            {
                directionAngle = AddCameraToRotationAngle(directionAngle);
            }

            if (directionAngle != stateMachine.ReusableData.CurrentTargetRotation.y)
            {
                UpdateTargetRotationData(directionAngle);
            }

            return directionAngle;
        }
        
        protected UnityEngine.Vector3 GetTargetRotationDirection(float targetAngle)
        {
            return UnityEngine.Quaternion.Euler(0f, targetAngle, 0f) * UnityEngine.Vector3.forward;
        }


        protected void ResetVelocity()
        {
            stateMachine.Player.RigidBody.linearVelocity = UnityEngine.Vector3.zero;
        }

        protected void ResetVerticalVelocity()
        {
            UnityEngine.Vector3 playerHorizontalVelocity = GetPlayerHorizontalVelocity();

            stateMachine.Player.RigidBody.linearVelocity = playerHorizontalVelocity;
        }

        protected void DecelerateHorizontally()
        {
            UnityEngine.Vector3 playerHorizontalVelocity = GetPlayerHorizontalVelocity();

            stateMachine.Player.RigidBody.AddForce(-playerHorizontalVelocity * stateMachine.ReusableData.MovementDecelerationForce, ForceMode.Acceleration);
        }

        protected void DecelerateVertically()
        {
            UnityEngine.Vector3 playerVerticalVelocity = GetPlayerVerticalVelocity();

            stateMachine.Player.RigidBody.AddForce(-playerVerticalVelocity * stateMachine.ReusableData.MovementDecelerationForce, ForceMode.Acceleration);
        }

        protected bool IsMovingHorizontally(float minimumMagnitude = 0.1f)
        {
            UnityEngine.Vector3 playerHorizontalVelocity = GetPlayerHorizontalVelocity();

            UnityEngine.Vector2 playerHorizontalMovement = new UnityEngine.Vector2(playerHorizontalVelocity.x, playerHorizontalVelocity.z);

            return playerHorizontalMovement.magnitude > minimumMagnitude;
        }

        protected bool IsMovingUp(float minimumVelocity = 0.1f)
        {
            return GetPlayerVerticalVelocity().y > minimumVelocity;
        }

        protected bool IsMovingDown(float minimumVelocity = 0.1f)
        {
            return GetPlayerVerticalVelocity().y < -minimumVelocity;
        }
        
        protected virtual void OnContactWithGround(Collider collider)
        {
            
        }

        protected virtual void OnContactWithGroundExited(Collider collider)
        {
            
        }

        protected void UpdateCameraRecenteringState(UnityEngine.Vector2 movementInput)
        {
            if(movementInput == UnityEngine.Vector2.zero)
            {
                return;
            }

            if(movementInput == UnityEngine.Vector2.up)
            {
                DisableCameraRecentering();

                return;
            }

            float cameraVerticalAngle = stateMachine.Player.MainCameraTransform.eulerAngles.x;

            if(cameraVerticalAngle >= 270f)
            {
                cameraVerticalAngle -= 360f;
            }

            cameraVerticalAngle = Mathf.Abs(cameraVerticalAngle);

            if(movementInput == UnityEngine.Vector2.down)
            {
                SetCameraRecenteringState(cameraVerticalAngle, stateMachine.ReusableData.BackwardsCameraRecenteringData);

                return;
            }

            SetCameraRecenteringState(cameraVerticalAngle, stateMachine.ReusableData.SidewaysCameraRecenteringData);
        }

        protected void EncableCameraRecentering(float waitTIme = -1f, float recenteringTime = -1f)
        {
            float movementSpeed = GetMovementSpeed();

            if(movementSpeed == 0f)
            {
                movementSpeed = movementData.BaseSpeed;
            }

            //stateMachine.Player.CameraUtility.EnableRecentering(waitTIme, recenteringTime, movementData.BaseSpeed, movementSpeed);
        }

        protected void DisableCameraRecentering()
        {
            //stateMachine.Player.CameraUtility.DisableRecentering();
        }
        
        protected void SetCameraRecenteringState(float cameraVerticalAngle, List<PlayerCameraRecenteringData> cameraRecenteringData)
        {
            foreach (PlayerCameraRecenteringData recenteringData in cameraRecenteringData)
            {
                if (!recenteringData.IsWithinRange(cameraVerticalAngle))
                {
                    continue;
                }

                EncableCameraRecentering(recenteringData.WaitTime, recenteringData.RecenteringTime);

                return;
            }

            DisableCameraRecentering();
        }

        #endregion

        #region Input methods
        protected virtual void OnWalkToggleStarted(InputAction.CallbackContext context)
        {
            stateMachine.ReusableData.ShouldWalk = !stateMachine.ReusableData.ShouldWalk;
        }
        
        protected virtual void OnMovementCanceled(InputAction.CallbackContext context)
        {
            DisableCameraRecentering();
        }
        
        private void OnMovementPerformed(InputAction.CallbackContext context)
        {
            UpdateCameraRecenteringState(stateMachine.ReusableData.MovementInput);
        }

        private void OnMouseMovementStarted(InputAction.CallbackContext context)
        {
            UpdateCameraRecenteringState(context.ReadValue<UnityEngine.Vector2>());
        }

        #endregion
    }
}
