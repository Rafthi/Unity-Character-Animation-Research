using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GenshinImpactMovementSystem
{
    public class PlayerSprintingState : PlayerMovingState
    {
        private PlayerSprintData sprintData;

        private bool shouldResetSprintState;

        public PlayerSprintingState(PlayerMovementStateMachine playerMovementStateMachine) : base(playerMovementStateMachine)
        {
            sprintData = movementData.SprintData;
        }

        #region IState Methods
        public override void Enter()
        {
            stateMachine.ReusableData.MovementSpeedModifier = sprintData.SpeedModifier;

            base.Enter();

            StartAnimation(stateMachine.Player.AnimationData.SprintParameterHash);

            stateMachine.ReusableData.CurrentJumpForce = airborneData.JumpData.StrongForce;

            shouldResetSprintState = true;

            stateMachine.ReusableData.ShouldWalk = false;
            stateMachine.ReusableData.ShouldSprint = true;
        }

        public override void Exit()
        {
            base.Exit();

            StopAnimation(stateMachine.Player.AnimationData.SprintParameterHash);

            if(shouldResetSprintState)
            {
                stateMachine.ReusableData.ShouldSprint = false;
            }
        }

        public override void Update()
        {
            base.Update();

            if (sprintData.SprintMode == SprintInputMode.Hold &&
                !stateMachine.Player.Input.PlayerActions.Sprint.IsPressed())
            {
                stateMachine.ChangeState(stateMachine.RunningState);
            }
        }
        #endregion

        #region Reusable Methods
        protected override void OnWalkToggleStarted(InputAction.CallbackContext context)
        {
            stateMachine.ReusableData.ShouldWalk = true;
            stateMachine.ChangeState(stateMachine.WalkingState);
        }

        protected override void OnFall()
        {
            shouldResetSprintState = false;
            
            base.OnFall();
        }

        #endregion

        #region Input Methods
        protected override void OnMovementCanceled(InputAction.CallbackContext context)
        {
            stateMachine.Player.RequestGroundStop(stateMachine.HardStoppingState);

            base.OnMovementCanceled(context);
        }

        protected override void OnJumpStarted(InputAction.CallbackContext context)
        {
            shouldResetSprintState = false;
            
            base.OnJumpStarted(context);
        }

        #endregion
    }
}
