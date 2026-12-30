using UnityEngine;
using Sirenix.OdinInspector;

namespace GenshinImpactMovementSystem
{
    // Read-only diagnostic. Source heading is the last established camera-relative input.
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    public sealed class RunTurnProbe : MonoBehaviour
    {
        [Title("Run turns • preview only")]
        [SerializeField, Min(0f)] float minimumSpeed = 1.2f;
        [SerializeField, Range(.02f,.2f)] float settleSeconds = .065f;
        [SerializeField, Range(.05f,.5f)] float cooldown = .18f;
        [SerializeField, Range(1f,12f)] float settleTolerance = 5f;
        [SerializeField, Range(0f,.7f)] float stickThreshold = .25f;
        [SerializeField] bool preferRightOnReversal = true;

        [ShowInInspector, ReadOnly] public string Status { get; private set; }
        [ShowInInspector, ReadOnly] public float CandidateDegrees { get; private set; }
        [ShowInInspector, ReadOnly] public string LastRequest { get; private set; } = "None";
        [ShowInInspector, ReadOnly] public int RequestCount { get; private set; }
        [ShowInInspector, ReadOnly] public int LastSignedBucket { get; private set; }
        [ShowInInspector, ReadOnly] public float LastAngle { get; private set; }
        [ShowInInspector, ReadOnly] public float LastSpeed { get; private set; }

        Player player;
        MovementTrajectoryPreview preview;
        Rigidbody body;
        bool initialized, armed;
        float anchor, baseline, stableSince, availableAt, showUntil;
        Vector3 start, from, to;

        void Awake()
        {
            player = GetComponent<Player>();
            preview = GetComponent<MovementTrajectoryPreview>();
            body = GetComponent<Rigidbody>();
            if (!player || !preview || !body)
            {
                Debug.LogError("RunTurnProbe needs Player, Rigidbody and MovementTrajectoryPreview on this root.", this);
                enabled = false;
            }
        }

        [Button("Clear turn history")]
        void ClearHistory()
        {
            LastRequest = "None";
            RequestCount = LastSignedBucket = 0;
            LastSpeed = LastAngle = showUntil = availableAt = 0f;
            Disarm();
        }

        void OnEnable() => ClearHistory();

        void Disarm()
        {
            initialized = armed = false;
            CandidateDegrees = 0f;
            Status = "Waiting for steady Run";
        }

        void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            if (!player || !preview || !body || !player.MainCameraTransform || !player.TryGetGroundForecast(out var f) ||
                f.stopping || f.input.sqrMagnitude <= stickThreshold * stickThreshold ||
                !player.Animator || !player.Animator.isActiveAndEnabled || !player.HasController ||
                !player.Animator.GetBool(player.AnimationData.RunParameterHash) ||
                preview.ActualSpeed < minimumSpeed ||
                !preview.TryGetSample(preview.SampleCount - 1, out var end) ||
                end.localVelocity.sqrMagnitude < .001f)
            {
                Disarm();
                return;
            }

            // Compare stick headings across a short settling window. Orbiting the camera
            // with a fixed stick does not issue a turn. Check the predicted world path too.
            float heading = Mathf.Atan2(f.input.x, f.input.y) * Mathf.Rad2Deg;
            float now = Time.time;
            if (!initialized || Mathf.Abs(Mathf.DeltaAngle(anchor, heading)) > settleTolerance)
            {
                initialized = true;
                anchor = heading;
                stableSince = now;
            }
            if (!armed)
            {
                Status = "Establishing heading";
                if (now - stableSince < settleSeconds) return;
                baseline = heading;
                armed = true;
            }

            float angle = Mathf.DeltaAngle(baseline, heading);
            CandidateDegrees = angle;
            if (Mathf.Abs(angle) < 22.5f)
            {
                Status = "Ready";
                return;
            }
            Status = "Settling";
            if (now - stableSince < settleSeconds) return;
            // Consume changes made during cooldown instead of firing stale requests later.
            if (now < availableAt)
            {
                baseline = heading;
                Status = "Cooldown";
                return;
            }

            Vector3 desired = Quaternion.Euler(0, player.MainCameraTransform.eulerAngles.y, 0) *
                              new Vector3(f.input.x, 0, f.input.y).normalized;
            Vector3 forecast = Vector3.ProjectOnPlane(body.rotation * end.localVelocity, Vector3.up).normalized;
            if (Vector3.Dot(desired, forecast) < .94f)
            {
                Status = "Waiting for forecast alignment";
                return;
            }

            int magnitude = Mathf.Min(180, 45 * Mathf.FloorToInt((Mathf.Abs(angle) + 22.5f) / 45f));
            bool right = Mathf.Abs(angle) >= 179f ? preferRightOnReversal : angle > 0f;
            LastSignedBucket = right ? magnitude : -magnitude;
            LastAngle = angle;
            LastSpeed = preview.ActualSpeed;
            LastRequest = "Run " + (right ? "Right " : "Left ") + magnitude + "°";
            RequestCount++;
            Status = "Detected";
            availableAt = now + cooldown;
            showUntil = now + 1.2f;
            start = body.position + Vector3.up * .35f;
            from = Quaternion.AngleAxis(-angle, Vector3.up) * desired;
            to = forecast;
            baseline = heading;
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || Time.time >= showUntil) return;
            Color saved = Gizmos.color;
            Gizmos.color = Color.white;
            Gizmos.DrawLine(start - from, start);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(start, start + to);
            Gizmos.DrawWireSphere(start + to, .09f);
            Gizmos.color = saved;
        }
    }
}
