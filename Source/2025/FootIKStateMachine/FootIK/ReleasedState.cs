using UnityEngine;

public class ReleasedState : FootIKState
{
    private const float returnThreshold = 0.8f;
    private const float plantThreshold = 0.2f; //for symmetry
    
    public ReleasedState(FootIKContext context, FootIKStateMachine.FootIKState estate) : base
     (context, estate)
    {
        
    }

    public override void EnterState()
    {
        Debug.Log("FOOTIK ENTERING RELEASED STATE");
        Context.LeftIkConstraint.weight = 0f;
        Context.RightIkConstraint.weight = 0f;
    }
    public override void ExitState() {}
    public override void UpdateState()
    {
        Context.LeftIkConstraint.weight = 0f;
        Context.RightIkConstraint.weight = 0f;

        Context.LeftTarget.localPosition = Context.LeftOriginalTargetLocal;
        Context.RightTarget.localPosition = Context.RightOriginalTargetLocal;
    }
    public override FootIKStateMachine.FootIKState GetNextState()
    {
        bool leftWantsPlant  = Context.LeftFootAlpha  >= returnThreshold && Context.LeftFootHit.HasHit;
        bool rightWantsPlant = Context.RightFootAlpha >= returnThreshold && Context.RightFootHit.HasHit;

        if (leftWantsPlant || rightWantsPlant)
            return FootIKStateMachine.FootIKState.Grounded;

        return StateKey;
    }
    public override void OnTriggerEnter(Collider other) {}
    public override void OnTriggerStay(Collider other) {}
    public override void OnTriggerExit(Collider other) {}
}
