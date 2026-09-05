// Bellwrought.Core — the only place gameplay touches PhysX (SHARED_CONTRACTS §2 determinism contract, A3 §3.6).
using System;
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>
    /// <see cref="IWorldQuery"/> over Unity physics for <b>static arena geometry only</b> (layers ArenaSolid /
    /// ArenaLow / CameraCollision). Motors sweep capsules through it; the resolver linecasts walls through it.
    /// No PhysX collider participates in hit detection. Triggers are always ignored. Determinism against static
    /// geometry is an open verification item (RISK_REGISTER R-014); the interface isolates it.
    /// </summary>
    public sealed class PhysxWorldQuery : IWorldQuery
    {
        private const float MinSweepDistance = 1e-6f;
        private readonly Collider[] _overlapBuffer;

        /// <param name="maxOverlapResults">Capacity of the reusable non-alloc overlap buffer.</param>
        public PhysxWorldQuery(int maxOverlapResults = 32)
        {
            _overlapBuffer = new Collider[Math.Max(1, maxOverlapResults)];
        }

        /// <summary>
        /// Sweeps the capsule (p0, p1, radius) along <paramref name="delta"/>. Returns the first blocking contact;
        /// <paramref name="hitFraction"/> is the fraction of <paramref name="delta"/> travelled before contact
        /// (0 when the capsule already overlaps at the start, as PhysX reports distance 0 there).
        /// </summary>
        public bool CapsuleSweep(Vector3 p0, Vector3 p1, float radius, Vector3 delta, int mask,
            out Vector3 hitPoint, out Vector3 hitNormal, out float hitFraction)
        {
            float distance = delta.magnitude;
            if (distance <= MinSweepDistance)
            {
                hitPoint = p0;
                hitNormal = Vector3.zero;
                hitFraction = 1f;
                return false;
            }

            Vector3 direction = delta / distance;
            RaycastHit hit;
            if (Physics.CapsuleCast(p0, p1, radius, direction, out hit, distance, mask, QueryTriggerInteraction.Ignore))
            {
                hitPoint = hit.point;
                hitNormal = hit.normal;
                hitFraction = Mathf.Clamp01(hit.distance / distance);
                return true;
            }

            hitPoint = p0 + delta;
            hitNormal = Vector3.zero;
            hitFraction = 1f;
            return false;
        }

        /// <summary>True when a blocking collider on <paramref name="mask"/> lies between the two points.</summary>
        public bool Linecast(Vector3 from, Vector3 to, int mask)
        {
            return Physics.Linecast(from, to, mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Writes the instance ids of the colliders overlapping the capsule into <paramref name="results"/>;
        /// returns how many were written (capped by the span length and the buffer capacity).
        /// </summary>
        public int OverlapCapsule(Vector3 p0, Vector3 p1, float radius, int mask, Span<int> results)
        {
            int found = Physics.OverlapCapsuleNonAlloc(p0, p1, radius, _overlapBuffer, mask, QueryTriggerInteraction.Ignore);
            int written = 0;
            for (int i = 0; i < found; i++)
            {
                Collider c = _overlapBuffer[i];
                _overlapBuffer[i] = null; // never retain scene references between queries
                if (c == null || written >= results.Length) continue;
                results[written++] = c.GetInstanceID();
            }
            return written;
        }
    }
}
