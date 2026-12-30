using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GenshinImpactMovementSystem
{
    public class PlayerLightLandingState : PlayerLandingState
    {
        public PlayerLightLandingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
        }

        private float contactTime;

        #region IState Methods
        public override void Enter()
        {
            stateMachine.ReusableData.MovementSpeedModifier = 0f;

            base.Enter();

            stateMachine.ReusableData.CurrentJumpForce = airborneData.JumpData.StationaryForce;

            contactTime = Time.time;
            if (stateMachine.ReusableData.MovementInput == Vector2.zero) ResetVelocity();
            else ResetVerticalVelocity();
        }

        public override void Update()
        {
            base.Update();
            if (stateMachine.Current != this || Time.time - contactTime < .10f ||
                stateMachine.ReusableData.MovementInput == Vector2.zero) return;
            ResumeMovement();
        }

        private void ResumeMovement()
        {
            OnMove();
            if (stateMachine.Current is PlayerMovingState moving) moving.BeginLandingRecovery();
        }

        public override void PhysicsUpdate()
        {
            base.PhysicsUpdate();
            if (stateMachine.Current == this && stateMachine.ReusableData.MovementInput == Vector2.zero
                && IsMovingHorizontally()) ResetVelocity();
        }

        public override void OnAnimationTransitionEvent()
        {
            if (stateMachine.ReusableData.MovementInput == Vector2.zero)
                stateMachine.ChangeState(stateMachine.IdlingState);
            else ResumeMovement();
        }

        #endregion
    }
}
