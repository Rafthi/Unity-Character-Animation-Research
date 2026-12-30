using UnityEngine;

namespace GenshinImpactMovementSystem
{
    // Only queried by the 03 ground / fall fallback. No per-query arrays.
    internal static class SeamSupport
    {
        private static readonly Vector3[] Axes = MakeAxes();
        private static Vector3[] MakeAxes()
        {
            var axes = new Vector3[8];
            for (int i = 0; i < axes.Length; i++)
                axes[i] = Quaternion.AngleAxis(i * 22.5f, Vector3.up) * Vector3.right;
            return axes;
        }

        public static bool TryFind(Player player, out RaycastHit support)
        {
            support = default;
            var utility = player.ColliderUtility;
            float width = utility.TriggerColliderData.MaxGapWidth;
            if (width <= 0f) return false;
            var capsule = utility.CapsuleColliderData.Collider;
            var bounds = capsule.bounds;
            Vector3 origin = bounds.center;
            float feet = origin.y - capsule.center.y * player.transform.lossyScale.y;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.z);
            float ceiling = bounds.min.y + radius + .02f;
            int mask = player.LayerData.GroundLayer;

            bool Sample(Vector3 delta, out RaycastHit hit)
            {
                return Physics.Raycast(origin + delta, Vector3.down, out hit,
                           origin.y - feet + .06f, mask, QueryTriggerInteraction.Ignore)
                    && hit.normal.y >= .98f && hit.point.y <= ceiling;
            }

            // Find a conservative upper bound on distance to each bank.
            // Assumes flat, continuous platforms beyond either edge.
            float EdgeDistance(Vector3 direction, ref RaycastHit bank)
            {
                float lo = 0f, hi = width;
                for (int i = 0; i < 6; i++)
                {
                    float mid = (lo + hi) * .5f;
                    if (Sample(direction * mid, out var nearer) &&
                        Mathf.Abs(nearer.point.y - bank.point.y) <= .03f)
                    {
                        hi = mid;
                        bank = nearer;
                    }
                    else lo = mid;
                }
                return hi;
            }

            foreach (Vector3 axis in Axes)
            {
                if (!Sample(axis * width, out var a) || !Sample(-axis * width, out var b))
                    continue;
                if (Mathf.Abs(a.point.y - b.point.y) > .03f) continue;
                float span = EdgeDistance(axis, ref a) + EdgeDistance(-axis, ref b);
                if (span > width + .00001f || Mathf.Abs(a.point.y - b.point.y) > .03f)
                    continue;
                support = a.distance < b.distance ? a : b;
                return true;
            }
            return false;
        }
    }
}
