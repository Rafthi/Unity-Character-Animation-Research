using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Assertions;

public class FootIKStateMachine : StateManager<FootIKStateMachine.FootIKState>
{
   public enum FootIKState
    {
        Released,
        Grounded,
    } 

    private FootIKContext _context;

    private static readonly int walk_left_foot = Animator.StringToHash("walk_left_foot");
    private static readonly int walk_right_foot = Animator.StringToHash("walk_right_foot");

    [SerializeField] private TwoBoneIKConstraint _leftIkConstraint;
    [SerializeField] private TwoBoneIKConstraint _rightIkConstraint;
    [SerializeField] private MultiRotationConstraint _leftMultiRotationConstraint;
    [SerializeField] private MultiRotationConstraint _rightMultiRotationConstraint;
    [SerializeField] private MultiPositionConstraint _leftMultiPositionConstraint;
    [SerializeField] private MultiPositionConstraint _rightMultiPositionConstraint;
    [SerializeField] private Rigidbody _rigidbody;
    [SerializeField] private CapsuleCollider _rootCollider;
    [SerializeField] private LayerMask _layerMask;
    [SerializeField] private float _rayDistance = 1.5f;
    [SerializeField] private Animator _animator;

    void Awake()
    {
        ValidateConstraints();
        
        _context = new FootIKContext(_leftIkConstraint, _rightIkConstraint, _leftMultiRotationConstraint,
        _rightMultiRotationConstraint, _leftMultiPositionConstraint, _rightMultiPositionConstraint, 
        _rigidbody, _rootCollider, transform.root, _layerMask, _rayDistance);

        InitializeStates();
    }

    private void ValidateConstraints()
    {
        Assert.IsNotNull(_leftIkConstraint, "Left IK constraint is not assigned.");
        Assert.IsNotNull(_rightIkConstraint, "Right IK constraint is not assigned.");
        Assert.IsNotNull(_leftMultiRotationConstraint, "Left multi-rotation constraint is not assigned.");
        Assert.IsNotNull(_rightMultiRotationConstraint, "Right multi-rotation constraint is not assigned.");
        Assert.IsNotNull(_leftMultiPositionConstraint, "Left multi-position constraint is not assigned.");
        Assert.IsNotNull(_rightMultiPositionConstraint, "Right multi-position constraint is not assigned.");
        Assert.IsNotNull(_rigidbody, "Rigidbody attached to character is not assigned.");
        Assert.IsNotNull(_rootCollider, "Collider attached to character is not assigned.");
        Assert.IsNotNull(_leftIkConstraint.data.target, "Left IK target is not assigned.");
        Assert.IsNotNull(_leftIkConstraint.data.tip, "Left IK tip is not assigned.");
        Assert.IsNotNull(_rightIkConstraint.data.target, "Right IK target is not assigned.");
        Assert.IsNotNull(_rightIkConstraint.data.tip, "Right IK tip is not assigned.");
        Assert.IsTrue(_layerMask != 0, "LayerMask is set to nothing (0).");
        Assert.IsTrue(_rayDistance > 0, "RayDistance must be > 0.");
        Assert.IsNotNull(_animator, "Animator is not assigned.");
    }

    private void InitializeStates()
    {
        //Add States to inherit StateManager "States" dictionary and Set Initial State
        States.Add(FootIKState.Released, new ReleasedState(_context, FootIKState.Released));
        States.Add(FootIKState.Grounded, new GroundedState(_context, FootIKState.Grounded));
        CurrentState = States[FootIKState.Grounded];
        CurrentState.EnterState();
    }

    private void Update()
    {
        GatherAnimatorData();
    }
    
    private void LateUpdate()
    {
        ShootRaycasts();
        CurrentState?.UpdateState();

        var nextKey = CurrentState.GetNextState();
        if (!ReferenceEquals(CurrentState, States[nextKey]))
        {
            CurrentState.ExitState();
            CurrentState = States[nextKey];
            CurrentState.EnterState();
        }

        // after state updates/transitions
        _context.ApplyLock(FootIKContext.EBodySide.LEFT, _context.LeftTarget);
        _context.ApplyLock(FootIKContext.EBodySide.RIGHT, _context.RightTarget);
    }

    private void ShootRaycasts()
    {
        Vector3 dir = -_context.RootTransform.up;
        
        bool leftHit = CastFoot(_context.LeftFootMid, dir, out var leftInfo);
        bool rightHit = CastFoot(_context.RightFootMid, dir, out var rightInfo);

        ResolveFoot(FootIKContext.EBodySide.LEFT,  _context.LeftFootMid,  dir);
        ResolveFoot(FootIKContext.EBodySide.RIGHT, _context.RightFootMid, dir);

        Debug.DrawRay(_context.LeftFootMid.position, dir * _context.RayDistance, Color.red);
        Debug.DrawRay(_context.RightFootMid.position, dir * _context.RayDistance, Color.blue);
    }

    private bool CastFoot(Transform footMid, Vector3 direction, out RaycastHit hit)
    {
        return Physics.Raycast(footMid.position, direction, out hit, _context.RayDistance, _context.GroundMask);
    }

    private void ResolveFoot(FootIKContext.EBodySide side, Transform tip, Vector3 dir)
    {
        var footHit = new FootIKContext.FootHit();

        if (Physics.Raycast(tip.position, dir, out RaycastHit hit,
            _context.RayDistance, _context.GroundMask))
        {
            footHit.HasHit = true;
            footHit.Point = hit.point;
            footHit.Normal = hit.normal;
            footHit.Distance = hit.distance;
            footHit.Collider = hit.collider;

            //Debug.Log($"[FootIK] {side} hit {hit.collider.name} (layer {hit.collider.gameObject.layer})");
        }
        //else
        //{
            // Optional: useful while debugging
            //Debug.Log($"[FootIK] {side} no hit");
        //}

        _context.SetFootHit(side, footHit);
    }

    private void GatherAnimatorData()
    {
        float l = Mathf.Clamp01(_animator.GetFloat(walk_left_foot));
        float r = Mathf.Clamp01(_animator.GetFloat(walk_right_foot));

        _context.SetFootAlpha(l, r);
    }

}
