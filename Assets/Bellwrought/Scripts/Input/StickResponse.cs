// Bellwrought.Input — pure stick math: radial dead zone, response curve, camera-relative rotation, flick detection.
// (spec §12.3 "controller dead-zone and acceleration settings"; A3 §3.1–3.2; A6 §4.4, §4.7). No UnityEngine.Time anywhere.
using System;
using UnityEngine;

namespace Bellwrought.Input
{
    public static class StickResponse
    {
        /// <summary>
        /// Radial dead zone identical in shape to the Input System's <c>stickDeadzone</c> processor: magnitudes below
        /// <paramref name="min"/> are zero, above <paramref name="max"/> are 1, and the band in between is re-normalised
        /// to 0..1 so the first movement out of the dead zone starts at zero speed (no jump).
        /// </summary>
        public static Vector2 RadialDeadZone(Vector2 raw, float min, float max)
        {
            float mag = raw.magnitude;
            if (mag <= min || mag <= 0f) return Vector2.zero;
            if (max <= min) return raw / mag;
            float t = (mag - min) / (max - min);
            if (t > 1f) t = 1f;
            return raw * (t / mag);
        }

        /// <summary>Response curve on the magnitude only (direction preserved): exponent 1 = linear, 2 = quadratic, 3 = cubic.</summary>
        public static Vector2 ApplyCurve(Vector2 deadZoned, float exponent)
        {
            float mag = deadZoned.magnitude;
            if (mag <= 0f) return Vector2.zero;
            if (mag > 1f) { deadZoned /= mag; mag = 1f; }
            if (exponent <= 0f || Math.Abs(exponent - 1f) < 1e-6f) return deadZoned;
            float shaped = (float)Math.Pow(mag, exponent);
            return deadZoned * (shaped / mag);
        }

        /// <summary>Clamps the planar vector to the unit disc (spec §12.3 "normalize diagonals").</summary>
        public static Vector2 ClampUnit(Vector2 v)
        {
            float sq = v.sqrMagnitude;
            return sq > 1f ? v / (float)Math.Sqrt(sq) : v;
        }

        /// <summary>
        /// Screen-relative to world: (x, y) → Rotate(yaw) × (x, 0, y). Yaw is the camera's planar yaw in degrees
        /// (ICameraFrame.PlanarYawDegrees); stick "up" moves along the camera's floor-projected forward.
        /// </summary>
        public static Vector3 ToWorld(Vector2 planar, float yawDegrees)
        {
            float rad = yawDegrees * Mathf.Deg2Rad;
            float s = (float)Math.Sin(rad);
            float c = (float)Math.Cos(rad);
            // Rotation about +Y by yaw: x' = x cos + z sin ; z' = -x sin + z cos  (Unity left-handed, matches Quaternion.Euler(0,yaw,0))
            return new Vector3(planar.x * c + planar.y * s, 0f, -planar.x * s + planar.y * c);
        }

        /// <summary>Planar direction from <paramref name="origin"/> to <paramref name="point"/>; false when closer than <paramref name="minDistance"/>.</summary>
        public static bool TryDirectionTo(Vector3 origin, Vector3 point, float minDistance, out Vector3 direction)
        {
            float dx = point.x - origin.x;
            float dz = point.z - origin.z;
            float d2 = dx * dx + dz * dz;
            if (d2 < minDistance * minDistance || d2 <= 0f)
            {
                direction = Vector3.forward;
                return false;
            }
            float inv = 1f / (float)Math.Sqrt(d2);
            direction = new Vector3(dx * inv, 0f, dz * inv);
            return true;
        }
    }

    /// <summary>
    /// Right-stick flick detector for duo target switching (A6 §4.7): magnitude must rise from below <see cref="RestThreshold"/>
    /// to above <see cref="FlickThreshold"/> within <see cref="WindowFrames"/> rendered frames, then a <see cref="CooldownFrames"/>
    /// cooldown applies and the stick must return below rest before the next flick. Frames are supplied by the caller.
    /// </summary>
    public sealed class FlickDetector
    {
        public const float RestThreshold = 0.3f;
        public const float FlickThreshold = 0.75f;
        public const int WindowFrames = 4;
        /// <summary>250 ms at 60 rendered frames per second.</summary>
        public const int CooldownFrames = 15;

        private bool _armed = true;
        private int _restFrame = int.MinValue;
        private int _lastFlickFrame = int.MinValue;
        private bool _seenRest;

        public int FlickCount { get; private set; }

        public void Reset()
        {
            _armed = true;
            _seenRest = false;
            _restFrame = int.MinValue;
            _lastFlickFrame = int.MinValue;
        }

        /// <summary>Feed the stick once per rendered frame. Returns true (with the flick direction) on the frame a flick is recognised.</summary>
        public bool Update(Vector2 stick, int frame, out Vector2 direction)
        {
            direction = Vector2.zero;
            float mag = stick.magnitude;
            if (mag < RestThreshold)
            {
                _restFrame = frame;
                _seenRest = true;
                _armed = true;
                return false;
            }
            if (!_armed || !_seenRest) return false;
            if (mag >= FlickThreshold)
            {
                bool fast = frame - _restFrame <= WindowFrames;
                bool cool = _lastFlickFrame == int.MinValue || frame - _lastFlickFrame >= CooldownFrames;
                _armed = false; // one attempt per excursion above rest
                if (fast && cool)
                {
                    _lastFlickFrame = frame;
                    direction = stick / mag;
                    FlickCount++;
                    return true;
                }
            }
            return false;
        }
    }
}
