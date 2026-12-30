using UnityEngine;

public abstract class FootIKState : BaseState<FootIKStateMachine.FootIKState>
{
    protected FootIKContext Context;

    public FootIKState(FootIKContext context, FootIKStateMachine.FootIKState stateKey) : base(stateKey)
    {
        Context = context;
    }

    protected void TrackTargetGround(FootIKContext.FootHit hit, Transform target, float soleOffset)
    {
        if (!hit.HasHit) return;
        target.position = hit.Point + hit.Normal * soleOffset;
    }

    protected void TrackTargetRotation(FootIKContext.FootHit hit, Transform target, Transform root, Quaternion originalLocalRot,
    float rotationLerp = 20f)
    {
        if (!hit.HasHit)
        {
            target.localRotation = originalLocalRot;
            return;
        }

        Vector3 up = hit.Normal.normalized;

        Vector3 fwd = Vector3.ProjectOnPlane(root.forward, up);
        if (fwd.sqrMagnitude < 0.0001f)
        {
            fwd = Vector3.ProjectOnPlane(root.right, up);
        }

        fwd.Normalize();

        Quaternion desired = Quaternion.LookRotation(fwd, up);

        target.rotation = Quaternion.Slerp(target.rotation, desired, 1f - Mathf.Exp(-rotationLerp * Time.deltaTime));
    }
}
