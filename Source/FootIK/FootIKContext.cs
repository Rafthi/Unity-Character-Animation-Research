using UnityEngine;
using UnityEngine.Animations.Rigging;

public class FootIKContext 
{
    public enum EBodySide
    {
        RIGHT,
        LEFT
    }

    public struct FootHit
    {
        public bool HasHit;
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;
        public Collider Collider;
    }

    public struct FootLock
    {
        public bool Locked;
        public Vector3 LockedPos;
        public Quaternion LockedRot;
    }

    private TwoBoneIKConstraint _leftIkConstraint;
    private TwoBoneIKConstraint _rightIkConstraint;
    private MultiRotationConstraint _leftMultiRotationConstraint;
    private MultiRotationConstraint _rightMultiRotationConstraint;
    private MultiPositionConstraint _leftMultiPositionConstraint;
    private MultiPositionConstraint _rightMultiPositionConstraint;
    private Rigidbody _rigidbody;
    private CapsuleCollider _rootCollider;
    private Transform _rootTransform;
    private Vector3 _leftOriginalTargetPosition;
    private Vector3 _rightOriginalTargetPosition;
    private Transform _leftFootMid;
    private Transform _rightFootMid;
    private Transform _leftFootTip;
    private Transform _rightFootTip;
    private LayerMask _layerMask;
    private float _rayDistance;
    private Transform _leftTarget;
    private Transform _rightTarget;
    private float _leftFootAlpha;
    private float _rightFootAlpha;
    private FootLock _leftLock;
    private FootLock _rightLock;
    private Quaternion _leftOriginalTargetRotation;
    private Quaternion _rightOriginalTargetRotation;
    public Quaternion LeftOriginalTargetLocalRot => _leftOriginalTargetRotation;
    public Quaternion RightOriginalTargetLocalRot => _rightOriginalTargetRotation;

    //Constructor
    public FootIKContext(TwoBoneIKConstraint leftIkConstraint, TwoBoneIKConstraint rightIkConstraint, MultiRotationConstraint
    leftMultiRotationConstraint, MultiRotationConstraint rightMultiRotationConstraint, MultiPositionConstraint leftMultiPositionConstraint, 
    MultiPositionConstraint rightMultiPositionConstraint, Rigidbody rigidbody, CapsuleCollider rootCollider, Transform rootTransform, 
    LayerMask layerMask, float rayDistance)
    {
        _leftIkConstraint = leftIkConstraint;
        _rightIkConstraint = rightIkConstraint;
        _leftMultiRotationConstraint = leftMultiRotationConstraint;
        _rightMultiRotationConstraint = rightMultiRotationConstraint;
        _leftMultiPositionConstraint = leftMultiPositionConstraint;
        _rightMultiPositionConstraint = rightMultiPositionConstraint;
        _rigidbody = rigidbody;
        _rootCollider = rootCollider;
        _rootTransform = rootTransform;
        _leftOriginalTargetPosition = leftIkConstraint.data.target.localPosition;
        _rightOriginalTargetPosition = rightIkConstraint.data.target.localPosition;
        _leftFootMid = leftIkConstraint.data.mid;
        _rightFootMid = rightIkConstraint.data.mid;
        _leftFootTip = leftIkConstraint.data.tip;
        _rightFootTip = rightIkConstraint.data.tip;
        _layerMask = layerMask;
        _rayDistance = rayDistance;
        _leftTarget = _leftIkConstraint.data.target;
        _rightTarget = _rightIkConstraint.data.target;
        _leftFootAlpha = 0f;
        _rightFootAlpha = 0f;
        _leftLock = default;
        _rightLock = default;
        _leftLock.Locked = false;
        _rightLock.Locked = false;
        _leftOriginalTargetRotation = leftIkConstraint.data.target.localRotation;
        _rightOriginalTargetRotation = rightIkConstraint.data.target.localRotation;
    }

    //Read-only properties
    public TwoBoneIKConstraint LeftIkConstraint => _leftIkConstraint;
    public TwoBoneIKConstraint RightIkConstraint => _rightIkConstraint;
    public MultiRotationConstraint LeftMultiRotationConstraint => _leftMultiRotationConstraint;
    public MultiRotationConstraint RightMultiRotationConstraint => _rightMultiRotationConstraint;
    public MultiPositionConstraint LeftMultiPositionConstraint => _leftMultiPositionConstraint;
    public MultiPositionConstraint RightMultiPositionConstraint => _rightMultiPositionConstraint;
    public Rigidbody Rb => _rigidbody;
    public CapsuleCollider RootCollider => _rootCollider;
    public Transform RootTransform => _rootTransform;
    public Transform LeftFootMid => _leftFootMid;
    public Transform RightFootMid => _rightFootMid;
    public Transform LeftFootTip => _leftFootTip;
    public Transform RightFootTip => _rightFootTip;
    public TwoBoneIKConstraint CurrentIkConstraint { get; private set; }
    public MultiRotationConstraint CurrentMultiRotationConstraint { get; private set; }
    public MultiPositionConstraint CurrentMultiPositionConstraint { get; private set; }
    public Transform CurrentIkTargetTransform { get; private set; }
    public EBodySide CurrentBodySide { get; private set; }
    public LayerMask GroundMask => _layerMask;
    public float RayDistance => _rayDistance;
    public FootHit LeftFootHit { get; private set; }
    public FootHit RightFootHit { get; private set; }
    public Transform LeftTarget => _leftTarget;
    public Transform RightTarget => _rightTarget;
    public Vector3 LeftOriginalTargetLocal => _leftOriginalTargetPosition;
    public Vector3 RightOriginalTargetLocal => _rightOriginalTargetPosition;
    public float LeftFootAlpha => _leftFootAlpha;
    public float RightFootAlpha => _rightFootAlpha;
    public FootLock LeftFootLock => _leftLock;
    public FootLock RightFootLock => _rightLock;

    public void SetFootHit(EBodySide side, FootHit hit)
    {
        if (side == EBodySide.LEFT)
            LeftFootHit = hit;
        else
            RightFootHit = hit;
    }

    public void SetFootAlpha(float left, float right)
    {
        _leftFootAlpha = left;
        _rightFootAlpha = right;
    }

    public bool IsLocked(EBodySide side)
    {
        return side == EBodySide.LEFT ? _leftLock.Locked : _rightLock.Locked;
    }

    public void LockFoot(EBodySide side, Transform target)
    {
        if (side == EBodySide.LEFT)
        {
            _leftLock.Locked = true;
            _leftLock.LockedPos = target.position;
            _leftLock.LockedRot = target.rotation;
        }
        else
        {
            _rightLock.Locked = true;
            _rightLock.LockedPos = target.position;
            _rightLock.LockedRot = target.rotation;
        }
    }

    public void UnlockFoot(EBodySide side)
    {
        if (side == EBodySide.LEFT) _leftLock.Locked = false;
        else _rightLock.Locked = false;
    }

    public void ApplyLock(EBodySide side, Transform target)
    {
        if (side == EBodySide.LEFT)
        {
            if (!_leftLock.Locked) return;
            target.position = _leftLock.LockedPos;
            target.rotation = _leftLock.LockedRot;
        }
        else
        {
            if (!_rightLock.Locked) return;
            target.position = _rightLock.LockedPos;
            target.rotation = _rightLock.LockedRot;
        }
    }

}
