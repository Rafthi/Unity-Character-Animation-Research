using UnityEngine;
using Sirenix.OdinInspector;

namespace GenshinImpactMovementSystem
{
    // Flat-ground experiment. Reads the existing action, camera and body only.
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class MovementTrajectoryPreview : MonoBehaviour
    {
        [Title("Prediction on flat ground")]
        [SerializeField, Range(0.01f, 0.5f)] float responseSeconds = 0.12f;
        [SerializeField, Range(0f, 0.5f)] float deadZone = 0.1f;
        [SerializeField, Range(0.02f, 1f)] float drawHeight = 0.12f;

        [ShowInInspector, ReadOnly] public float ActualSpeed { get; private set; }
        [ShowInInspector, ReadOnly] public float PredictedCruiseSpeed { get; private set; }
        [ShowInInspector, ReadOnly] public float FacingErrorDegrees { get; private set; }
        [ShowInInspector, ReadOnly] public float LastDirectionChange { get; private set; }
        [ShowInInspector, ReadOnly] public int LastTurnBucket { get; private set; }

        const float Step = .2f;
        const int Count = 5;
        readonly Vector3[] future = new Vector3[Count];
        readonly Vector3[] facing = new Vector3[Count];
        readonly Vector3[] past = new Vector3[128];
        readonly float[] times = new float[128];
        int head, size;
        Player player;
        Rigidbody body;
        Vector3 origin, forward, desired, previousRequest;
        bool ready;
        float flashUntil;
        Vector3 flashFrom, flashTo, flashOrigin;

        public struct Point
        {
            public float seconds;
            public Vector3 localPosition, localVelocity, localFacing, localBrakePosition;
        }
        readonly Point[] samples = new Point[Count];
        readonly Vector3[] brake = new Vector3[Count];
        public int SampleCount => IsReady ? Count : 0;
        [ShowInInspector, ReadOnly] public bool IsReady => ready && isActiveAndEnabled && player && !player.IsLocomotionLocked;
        public bool TryGetSample(int index, out Point point)
        {
            point = default;
            if (index < 0 || index >= SampleCount) return false;
            point = samples[index];
            return true;
        }
        [ShowInInspector, ReadOnly] public Player.StopKind ReleaseStop { get; private set; }
        [ShowInInspector, ReadOnly] public float BrakeTravelAtOneSecond { get; private set; }

        // Critical damping on velocity with zero initial acceleration at each forecast.
        // The integral gives displacement. responseSeconds is the exponential time constant.
        static Vector3 Spring(Vector3 initial, Vector3 goal, float tau, float t, out Vector3 v)
        {
            float x = t / Mathf.Max(.001f, tau);
            float e = Mathf.Exp(-x);
            v = goal + (initial - goal) * ((1f + x) * e);
            return goal * t + (initial - goal) * (tau * (2f - (2f + x) * e));
        }

        // Approximate the existing velocity-proportional brake, including the 0.1 cutoff.
        // No contacts, drag, slopes ahead or early Animator exit events are simulated.
        static Vector3 Brake(Vector3 initial, float rate, float t, out Vector3 v)
        {
            float dt = Mathf.Max(.0001f, Time.fixedDeltaTime);
            float factor = Mathf.Clamp01(1f - rate * dt);
            float speed = initial.magnitude;
            v = initial;
            if (speed <= .1f) { v = Vector3.zero; return Vector3.zero; }
            int steps = Mathf.FloorToInt(t / dt + .00001f);
            if (factor >= 1f) return initial * t;
            if (factor <= 0f) { v = Vector3.zero; return Vector3.zero; }
            int limit = Mathf.Max(1, Mathf.CeilToInt(Mathf.Log(.1f / speed) / Mathf.Log(factor)));
            int n = Mathf.Min(steps, limit);
            float power = Mathf.Pow(factor, n);
            v = steps >= limit ? Vector3.zero : initial * power;
            return initial * (dt * factor * (1f - power) / (1f - factor)) +
                v * (factor * Mathf.Max(0f, t - steps * dt));
        }

        void Awake()
        {
            player = GetComponent<Player>();
            body = GetComponent<Rigidbody>();
            if (!player || !body)
            {
                Debug.LogError("Place MovementTrajectoryPreview on the root with Player and Rigidbody.", this);
                enabled = false;
            }
        }

        void OnEnable()
        {
            size = head = 0;
            ready = false;
            previousRequest = Vector3.zero;
            LastDirectionChange = 0;
            LastTurnBucket = 0;
            flashUntil = 0;
        }

        void FixedUpdate()
        {
            if (!body) return;
            past[head] = body.position;
            times[head] = Time.fixedTime;
            head = (head + 1) % past.Length;
            size = Mathf.Min(size + 1, past.Length);
        }

        void LateUpdate()
        {
            if (!player || !body || !player.MainCameraTransform ||
                !player.TryGetGroundForecast(out var frame))
            {
                ready = false;
                previousRequest = Vector3.zero;
                flashUntil = 0f;
                ReleaseStop = Player.StopKind.None;
                ActualSpeed = PredictedCruiseSpeed = FacingErrorDegrees = BrakeTravelAtOneSecond = 0f;
                return;
            }
            origin = body.position;
            forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up).normalized;
            Vector3 velocity = body.linearVelocity;
            velocity.y = 0;
            ActualSpeed = velocity.magnitude;
            Vector2 input = frame.input;
            bool moving = input.sqrMagnitude > deadZone * deadZone;
            desired = moving ? Quaternion.Euler(0, player.MainCameraTransform.eulerAngles.y, 0) *
                new Vector3(input.x, 0, input.y).normalized : Vector3.zero;
            FacingErrorDegrees = moving ? Vector3.SignedAngle(forward, desired, Vector3.up) : 0;

            // Compare consecutive requests, independent of how fast the body turned.
            if (moving && previousRequest.sqrMagnitude > .5f)
            {
                float change = Vector3.SignedAngle(previousRequest, desired, Vector3.up);
                if (Mathf.Abs(change) >= 22.5f)
                {
                    LastDirectionChange = change;
                    LastTurnBucket = 45 * Mathf.RoundToInt(change / 45f);
                    flashOrigin = origin;
                    flashFrom = previousRequest;
                    flashTo = desired;
                    flashUntil = Time.time + 1.5f;
                }
            }
            previousRequest = desired;
            PredictedCruiseSpeed = moving ? frame.speed : 0f;
            ReleaseStop = frame.stop;
            Vector3 goal = desired * PredictedCruiseSpeed;
            Quaternion inverse = Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up));
            for (int i = 0; i < Count; ++i)
            {
                float t = (i + 1) * Step;
                Vector3 coast = Brake(velocity, frame.braking, t, out Vector3 brakeVelocity);
                if (frame.stop == Player.StopKind.None) coast = brakeVelocity = Vector3.zero;
                Vector3 predicted = brakeVelocity;
                Vector3 displacement = moving ? Spring(velocity, goal, responseSeconds, t, out predicted) : coast;
                float x = 2f * t / Mathf.Max(.01f, frame.turnSeconds);
                float blend = 1f - (1f + x) * Mathf.Exp(-x);
                facing[i] = Quaternion.AngleAxis(FacingErrorDegrees * blend, Vector3.up) * forward;
                future[i] = origin + displacement;
                brake[i] = origin + coast;
                samples[i] = new Point { seconds = t, localPosition = inverse * displacement,
                    localVelocity = inverse * predicted, localFacing = inverse * facing[i],
                    localBrakePosition = inverse * coast };
            }
            BrakeTravelAtOneSecond = samples[Count - 1].localBrakePosition.magnitude;
            ready = true;
        }

        void OnDrawGizmos()
        {
            if (!Application.isPlaying || !IsReady) return;
            Color old = Gizmos.color;
            Vector3 lift = Vector3.up * drawHeight;
            Vector3 p = origin + lift;
            Gizmos.color = Color.gray;
            for (int i = 0; i < size; ++i)
            {
                int k = (head - 1 - i + past.Length) % past.Length;
                if (Time.time - times[k] > .6f) break;
                Gizmos.DrawLine(p, past[k] + lift);
                p = past[k] + lift;
            }
            p = origin + lift;
            Gizmos.color = Color.cyan;
            for (int i = 0; i < Count; ++i)
            {
                Vector3 q = future[i] + lift;
                Gizmos.DrawLine(p, q);
                Gizmos.DrawWireSphere(q, .065f);
                Gizmos.DrawLine(q, q + facing[i] * .18f + Vector3.up * .08f);
                p = q;
            }
            if (ReleaseStop != Player.StopKind.None)
            {
                Gizmos.color = new Color(1f, .45f, .03f);
                p = origin + lift * 1.5f;
                foreach (Vector3 point in brake)
                {
                    Vector3 q = point + lift * 1.5f;
                    Gizmos.DrawLine(p, q);
                    p = q;
                }
                Gizmos.DrawWireCube(p, Vector3.one * .13f);
            }
            Gizmos.color = Color.white;
            Gizmos.DrawLine(origin + lift, origin + lift + forward * .55f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(origin + lift * 1.1f, origin + lift * 1.1f + desired * 1.1f);
            if (Time.time < flashUntil)
            {
                Gizmos.color = Color.magenta;
                Vector3 corner = flashOrigin + lift;
                Gizmos.DrawLine(corner - flashFrom, corner);
                Gizmos.DrawLine(corner, corner + flashTo);
            }
            Gizmos.color = old;
        }
    }
}
