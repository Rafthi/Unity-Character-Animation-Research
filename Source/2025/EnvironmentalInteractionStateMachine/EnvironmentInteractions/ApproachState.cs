using UnityEngine;

public class ApproachState : EnvironmentInteractionState
{
    float _elapsedTime = 0.0f;
    float _lerpDuration = 5.0f;
    float _approachDuration = 2.0f;
    float _approachWeight = 0.5f;
    float _approachRotationWeight = 0.75f;
    float _rotationSpeed = 500f;
    float _riseDistanceThreshold = 0.5f;

    public ApproachState(EnvironmentInteractionContext context, EnvironmentInteractionStateMachine.EEnvironmentInteractionState estate) : base
     (context, estate)
    {
        EnvironmentInteractionContext Context = context;
    }

    public override void EnterState()
    {
        Debug.Log("ENTERING APPROACH STATE");
        //Pake "Context.CurrentIkConstraint.weight = 1.0f" -> untuk akses ke weight rignya
        _elapsedTime = 0.0f;
    }
    public override void ExitState() { }
    public override void UpdateState()
    {
        //Create a quaternion with Z-axis pointing down towards the ground
        Quaternion expectedGroundRotation = Quaternion.LookRotation(-Vector3.up, Context.RootTransform.forward);
        _elapsedTime += Time.deltaTime;

        Context.CurrentIkTargetTransform.rotation = Quaternion.RotateTowards(Context.CurrentIkTargetTransform.rotation, expectedGroundRotation,
        _rotationSpeed * Time.deltaTime);

        //Debug.Log("UPDATING SEARCH STATE");
        Context.CurrentMultiRotationConstraint.weight = Mathf.Lerp(Context.CurrentMultiRotationConstraint.weight, _approachRotationWeight,
        _elapsedTime / _lerpDuration);

        Context.CurrentIkConstraint.weight = Mathf.Lerp(Context.CurrentIkConstraint.weight, _approachWeight,
        _elapsedTime / _lerpDuration);
    }
    public override EnvironmentInteractionStateMachine.EEnvironmentInteractionState GetNextState()
    {
        //Buat transisi ke Reset
        bool isOverStateLifeDuration = _elapsedTime >= _approachDuration;
        if (isOverStateLifeDuration || CheckShouldReset())
        {
            return EnvironmentInteractionStateMachine.EEnvironmentInteractionState.Reset;
        }

        //Buat transisi ke Rise
        bool isWithinArmsReach = Vector3.Distance(Context.ClosestPointOnColliderFromShoulder,
        Context.CurrentShoulderTransfrom.position) < _riseDistanceThreshold;
        bool isClosestPointOnColliderValid = Context.ClosestPointOnColliderFromShoulder != Vector3.positiveInfinity;

        if (isClosestPointOnColliderValid && isWithinArmsReach)
        {
            return EnvironmentInteractionStateMachine.EEnvironmentInteractionState.Rise;
        }

        return StateKey;
    }
    public override void OnTriggerEnter(Collider other)
    {
        StartIkTargetPositionTracking(other);
    }

    public override void OnTriggerStay(Collider other)
    {
        UpdateIkTargetPosition(other);
    }

    public override void OnTriggerExit(Collider other)
    {
        ResetIkTargetPositionTracking(other);
    }
}
