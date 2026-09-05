// Bellwrought.Combat — pure capsule geometry for the sim-side hit truth (A3 §5.2). No PhysX, no allocation.
using UnityEngine;

namespace Bellwrought.Combat
{
    public static class CapsuleMath
    {
        private const float Epsilon = 1e-7f;

        /// <summary>Unit forward vector for a yaw in degrees (0 = +Z, 90 = +X).</summary>
        public static Vector3 YawToForward(float yawDegrees)
        {
            float r = yawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        /// <summary>Yaw in degrees of a planar direction (0 = +Z, 90 = +X). Zero vector returns 0.</summary>
        public static float ForwardToYaw(Vector3 planar)
        {
            if (planar.x * planar.x + planar.z * planar.z < Epsilon) return 0f;
            return Mathf.Atan2(planar.x, planar.z) * Mathf.Rad2Deg;
        }

        /// <summary>Normalises to (-180, 180].</summary>
        public static float WrapDegrees(float degrees)
        {
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            else if (degrees <= -180f) degrees += 360f;
            return degrees;
        }

        /// <summary>Rotates <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxStep"/> degrees.</summary>
        public static float MoveTowardsYaw(float current, float target, float maxStep)
        {
            float delta = WrapDegrees(target - current);
            if (delta > maxStep) delta = maxStep;
            else if (delta < -maxStep) delta = -maxStep;
            return WrapDegrees(current + delta);
        }

        /// <summary>Rotates a root-space point (+Z forward) by yaw about +Y and translates it to <paramref name="origin"/>.</summary>
        public static Vector3 ToWorld(Vector3 local, Vector3 origin, float yawDegrees)
        {
            float r = yawDegrees * Mathf.Deg2Rad;
            float s = Mathf.Sin(r);
            float c = Mathf.Cos(r);
            return new Vector3(origin.x + local.x * c + local.z * s, origin.y + local.y, origin.z - local.x * s + local.z * c);
        }

        public static Capsule ToWorld(in Capsule local, Vector3 origin, float yawDegrees)
        {
            return new Capsule(ToWorld(local.A, origin, yawDegrees), ToWorld(local.B, origin, yawDegrees), local.Radius);
        }

        /// <summary>Inverse of <see cref="ToWorld(Vector3,Vector3,float)"/>.</summary>
        public static Vector3 ToLocal(Vector3 world, Vector3 origin, float yawDegrees)
        {
            float r = -yawDegrees * Mathf.Deg2Rad;
            float s = Mathf.Sin(r);
            float c = Mathf.Cos(r);
            Vector3 d = world - origin;
            return new Vector3(d.x * c + d.z * s, d.y, -d.x * s + d.z * c);
        }

        public static Capsule Lerp(in Capsule from, in Capsule to, float u)
        {
            return new Capsule(Vector3.LerpUnclamped(from.A, to.A, u), Vector3.LerpUnclamped(from.B, to.B, u), from.Radius + (to.Radius - from.Radius) * u);
        }

        /// <summary>Largest endpoint displacement between two capsule poses (the sub-sampling driver, A3 §5.2).</summary>
        public static float MaxEndpointTravel(in Capsule from, in Capsule to)
        {
            float a = (to.A - from.A).magnitude;
            float b = (to.B - from.B).magnitude;
            return a > b ? a : b;
        }

        /// <summary>
        /// Closest points between segments p0p1 and q0q1 (Ericson, Real-Time Collision Detection 5.1.9), robust to
        /// degenerate (point) segments.
        /// </summary>
        public static float ClosestPointsSegments(Vector3 p0, Vector3 p1, Vector3 q0, Vector3 q1, out Vector3 onP, out Vector3 onQ)
        {
            Vector3 d1 = p1 - p0;
            Vector3 d2 = q1 - q0;
            Vector3 r = p0 - q0;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= Epsilon && e <= Epsilon)
            {
                onP = p0; onQ = q0;
                return (p0 - q0).magnitude;
            }
            if (a <= Epsilon)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= Epsilon)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom != 0f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }
            onP = p0 + d1 * s;
            onQ = q0 + d2 * t;
            return (onP - onQ).magnitude;
        }

        /// <summary>Surface-to-surface distance (negative when overlapping).</summary>
        public static float Distance(in Capsule x, in Capsule y)
        {
            Vector3 px, py;
            float d = ClosestPointsSegments(x.A, x.B, y.A, y.B, out px, out py);
            return d - x.Radius - y.Radius;
        }

        /// <summary>
        /// Overlap test. <paramref name="point"/> lies on the surface of <paramref name="hurt"/> and
        /// <paramref name="normal"/> points from the hurtbox toward the weapon (A3 §5.2 contact output).
        /// </summary>
        public static bool Overlap(in Capsule weapon, in Capsule hurt, out Vector3 point, out Vector3 normal, out float distance)
        {
            Vector3 pw, ph;
            float d = ClosestPointsSegments(weapon.A, weapon.B, hurt.A, hurt.B, out pw, out ph);
            distance = d - weapon.Radius - hurt.Radius;
            Vector3 dir = pw - ph;
            if (d > Epsilon) normal = dir / d;
            else normal = Vector3.up; // coincident axes: any normal is honest; up keeps VFX visible
            point = ph + normal * hurt.Radius;
            return distance <= 0f;
        }

        /// <summary>Planar (XZ) unsigned angle in degrees between two directions; 0 when either is zero-length.</summary>
        public static float PlanarAngle(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            float la = a.magnitude;
            float lb = b.magnitude;
            if (la < Epsilon || lb < Epsilon) return 0f;
            float cos = Vector3.Dot(a, b) / (la * lb);
            if (cos > 1f) cos = 1f; else if (cos < -1f) cos = -1f;
            return Mathf.Acos(cos) * Mathf.Rad2Deg;
        }

        public static Vector3 Planar(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        public static Vector3 PlanarNormalized(Vector3 v)
        {
            v.y = 0f;
            float m = v.magnitude;
            return m < Epsilon ? Vector3.zero : v / m;
        }
    }
}
