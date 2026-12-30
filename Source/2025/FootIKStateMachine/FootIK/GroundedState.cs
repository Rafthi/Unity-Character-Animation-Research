using UnityEngine;

public class GroundedState : FootIKState
{
    private const float soleOffset = 0.02f;
    private const float plantOn  = 0.65f;
    private const float plantOff = 0.30f;

    private float stepUpMin = 0.06f;     // 6cm: minimum height increase to count as a step
    private float stepUpMax = 0.35f;     // ignore crazy high hits (optional)
    private float minUpNormal = 0.6f;    // surface must face upward enough
    private float forcePlantAlpha = 0.10f; // only allow override if curve isn't totally zero (optional)

    private bool _leftPlanted;
    private bool _rightPlanted;

    public GroundedState(FootIKContext context, FootIKStateMachine.FootIKState estate) : base
     (context, estate)
    {
        
    }

    public override void EnterState()
    {
        Debug.Log("FOOTIK ENTERING GROUNDED STATE");
        Context.LeftIkConstraint.weight = Context.LeftFootAlpha;
        Context.RightIkConstraint.weight = Context.RightFootAlpha;
    }
    public override void ExitState() {}
    public override void UpdateState()
    {
        float la = Context.LeftFootAlpha;
        float ra = Context.RightFootAlpha;

        bool leftWasPlanted  = _leftPlanted;
        bool rightWasPlanted = _rightPlanted;

        float leftBaseY  = Context.LeftFootTip.position.y;
        float rightBaseY = Context.RightFootTip.position.y;

        bool leftStepUp  = IsStepUpCandidate(Context.LeftFootHit, leftBaseY);
        bool rightStepUp = IsStepUpCandidate(Context.RightFootHit, rightBaseY);

        // -------------------------
        // Decide planted ONCE (with stepUp override + hysteresis)
        // -------------------------
        bool leftPlantedNew = _leftPlanted;
        bool rightPlantedNew = _rightPlanted;

        // LEFT
        if (!leftPlantedNew)
        {
            // allow stepUp to force plant even if curve is lower than plantOn
            if (leftStepUp && la >= forcePlantAlpha) leftPlantedNew = true;
            else if (la >= plantOn) leftPlantedNew = true;
        }
        else
        {
            // do NOT release while stepUp is still valid
            if (la <= plantOff && !leftStepUp) leftPlantedNew = false;
        }

        // RIGHT
        if (!rightPlantedNew)
        {
            if (rightStepUp && ra >= forcePlantAlpha) rightPlantedNew = true;
            else if (ra >= plantOn) rightPlantedNew = true;
        }
        else
        {
            if (ra <= plantOff && !rightStepUp) rightPlantedNew = false;
        }

        // Commit
        _leftPlanted = leftPlantedNew;
        _rightPlanted = rightPlantedNew;

        // -------------------------
        // Weights based on final planted state
        // -------------------------
        float leftPlantWeight = _leftPlanted ? 1f : 0f;
        float rightPlantWeight = _rightPlanted ? 1f : 0f;

        Context.LeftIkConstraint.weight = leftPlantWeight;
        Context.RightIkConstraint.weight = rightPlantWeight;

        if (Context.LeftMultiPositionConstraint != null) Context.LeftMultiPositionConstraint.weight = leftPlantWeight;
        if (Context.RightMultiPositionConstraint != null) Context.RightMultiPositionConstraint.weight = rightPlantWeight;
        if (Context.LeftMultiRotationConstraint != null) Context.LeftMultiRotationConstraint.weight = leftPlantWeight;
        if (Context.RightMultiRotationConstraint != null) Context.RightMultiRotationConstraint.weight = rightPlantWeight;

        // -------------------------
        // Lock / Unlock transitions (based on final planted state)
        // -------------------------
        if (!leftWasPlanted && _leftPlanted)
        {
            // Snap once then lock
            TrackTargetGround(Context.LeftFootHit, Context.LeftTarget, soleOffset);
            TrackTargetRotation(Context.LeftFootHit, Context.LeftTarget, Context.RootTransform, Context.LeftOriginalTargetLocalRot);
            Context.LockFoot(FootIKContext.EBodySide.LEFT, Context.LeftTarget);
        }
        else if (leftWasPlanted && !_leftPlanted)
        {
            Context.UnlockFoot(FootIKContext.EBodySide.LEFT);
        }

        if (!rightWasPlanted && _rightPlanted)
        {
            TrackTargetGround(Context.RightFootHit, Context.RightTarget, soleOffset);
            TrackTargetRotation(Context.RightFootHit, Context.RightTarget, Context.RootTransform, Context.RightOriginalTargetLocalRot);
            Context.LockFoot(FootIKContext.EBodySide.RIGHT, Context.RightTarget);
        }
        else if (rightWasPlanted && !_rightPlanted)
        {
            Context.UnlockFoot(FootIKContext.EBodySide.RIGHT);
        }

        // -------------------------
        // Apply lock OR track (pos + rot together, once)
        // -------------------------
        if (_leftPlanted)
        {
            Context.ApplyLock(FootIKContext.EBodySide.LEFT, Context.LeftTarget);
        }
        else
        {
            TrackTargetGround(Context.LeftFootHit, Context.LeftTarget, soleOffset);
            TrackTargetRotation(Context.LeftFootHit, Context.LeftTarget, Context.RootTransform, Context.LeftOriginalTargetLocalRot);
        }

        if (_rightPlanted)
        {
            Context.ApplyLock(FootIKContext.EBodySide.RIGHT, Context.RightTarget);
        }
        else
        {
            TrackTargetGround(Context.RightFootHit, Context.RightTarget, soleOffset);
            TrackTargetRotation(Context.RightFootHit, Context.RightTarget, Context.RootTransform, Context.RightOriginalTargetLocalRot);
        }
    }


    public override FootIKStateMachine.FootIKState GetNextState()
    { 
        return StateKey;
    }

    public override void OnTriggerEnter(Collider other) {}
    public override void OnTriggerStay(Collider other) {}
    public override void OnTriggerExit(Collider other) {}

    //private void ApplyFoot(FootIKContext.FootHit hit, Transform target, Vector3 originalLocal, float w)
    //{
        // Released: stop planting AND reset target so it doesn't stay stuck on last ground point
        //if (w <= 0.001f)
        //{
            //target.localPosition = originalLocal;
            //return;
        //}

        // Grounded: plant only if ray hit
        //if (hit.HasHit)
        //{
            //target.position = hit.Point + hit.Normal * soleOffset;
        //}
        //else
        //{
            //target.localPosition = originalLocal;
        //}
    //}

    private bool IsStepUpCandidate(FootIKContext.FootHit hit, float baseY)
    {
        if (!hit.HasHit) return false;

        // must be floor-ish
        if (hit.Normal.y < minUpNormal) return false;

        float delta = hit.Point.y - baseY;

        // hit must be higher than current foot baseline by a minimum amount
        if (delta < stepUpMin) return false;

        // optional clamp (prevents weird jumps)
        if (delta > stepUpMax) return false;

        return true;
    }
}
