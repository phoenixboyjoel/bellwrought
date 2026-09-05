// Bellwrought.Tests.Combat.Support — IWorldQuery over axis-aligned planar walls (A3 §3.6 "PlanarFakeWorldQuery").
// Layer masks are honoured per wall so ArenaSolid vs ArenaLow can be tested without PhysX.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Tests.Combat.Support
{
    public sealed class PlanarFakeWorldQuery : IWorldQuery
    {
        public struct Wall
        {
            public float MinX, MaxX, MinZ, MaxZ;
            public int Mask;
            public int Id;
        }

        public const int SolidMask = 1;
        public const int LowMask = 2;
        public const int BlockingMask = SolidMask | LowMask;

        private readonly List<Wall> _walls = new List<Wall>();
        private int _nextId = 1;

        public int WallCount => _walls.Count;

        public int AddWall(float minX, float maxX, float minZ, float maxZ, int mask = SolidMask)
        {
            Wall w = new Wall { MinX = minX, MaxX = maxX, MinZ = minZ, MaxZ = maxZ, Mask = mask, Id = _nextId++ };
            _walls.Add(w);
            return w.Id;
        }

        /// <summary>Four thick walls enclosing [-half, half]² (arena box).</summary>
        public void AddArenaBox(float half, float thickness = 1f, int mask = SolidMask)
        {
            AddWall(-half - thickness, -half, -half - thickness, half + thickness, mask);
            AddWall(half, half + thickness, -half - thickness, half + thickness, mask);
            AddWall(-half - thickness, half + thickness, -half - thickness, -half, mask);
            AddWall(-half - thickness, half + thickness, half, half + thickness, mask);
        }

        public void Clear()
        {
            _walls.Clear();
        }

        /// <summary>Planar circle sweep: the capsule's footprint circle (radius) against walls expanded by the radius (Minkowski).</summary>
        public bool CapsuleSweep(Vector3 p0, Vector3 p1, float radius, Vector3 delta, int mask, out Vector3 hitPoint, out Vector3 hitNormal, out float hitFraction)
        {
            Vector2 start = new Vector2(p0.x, p0.z);
            Vector2 d = new Vector2(delta.x, delta.z);
            float best = float.MaxValue;
            Vector2 bestNormal = Vector2.zero;
            for (int i = 0; i < _walls.Count; i++)
            {
                Wall w = _walls[i];
                if ((w.Mask & mask) == 0) continue;
                float minX = w.MinX - radius, maxX = w.MaxX + radius, minZ = w.MinZ - radius, maxZ = w.MaxZ + radius;
                float t;
                Vector2 n;
                if (RayBox(start, d, minX, maxX, minZ, maxZ, out t, out n) && t < best)
                {
                    best = t;
                    bestNormal = n;
                }
            }
            if (best == float.MaxValue)
            {
                hitPoint = p0 + delta;
                hitNormal = Vector3.zero;
                hitFraction = 1f;
                return false;
            }
            hitFraction = Mathf.Clamp01(best);
            hitPoint = p0 + delta * hitFraction;
            hitNormal = new Vector3(bestNormal.x, 0f, bestNormal.y);
            return true;
        }

        /// <summary>Slab test of a segment start→start+d against the box; t in [0,1]. Starting inside returns t = 0 with the shallowest exit normal.</summary>
        private static bool RayBox(Vector2 start, Vector2 d, float minX, float maxX, float minZ, float maxZ, out float t, out Vector2 normal)
        {
            t = 0f;
            normal = Vector2.zero;
            bool insideX = start.x > minX && start.x < maxX;
            bool insideZ = start.y > minZ && start.y < maxZ;
            if (insideX && insideZ)
            {
                // already overlapping: report contact at 0 along the axis of least penetration
                float px = Math.Min(start.x - minX, maxX - start.x);
                float pz = Math.Min(start.y - minZ, maxZ - start.y);
                normal = px < pz ? new Vector2(start.x - minX < maxX - start.x ? -1f : 1f, 0f) : new Vector2(0f, start.y - minZ < maxZ - start.y ? -1f : 1f);
                return true;
            }
            float tmin = 0f, tmax = 1f;
            Vector2 nmin = Vector2.zero;
            if (Math.Abs(d.x) < 1e-8f)
            {
                if (start.x <= minX || start.x >= maxX) return false;
            }
            else
            {
                float inv = 1f / d.x;
                float t1 = (minX - start.x) * inv, t2 = (maxX - start.x) * inv;
                Vector2 n1 = new Vector2(-1f, 0f), n2 = new Vector2(1f, 0f);
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; Vector2 tn = n1; n1 = n2; n2 = tn; }
                if (t1 > tmin) { tmin = t1; nmin = n1; }
                if (t2 < tmax) tmax = t2;
                if (tmin > tmax) return false;
            }
            if (Math.Abs(d.y) < 1e-8f)
            {
                if (start.y <= minZ || start.y >= maxZ) return false;
            }
            else
            {
                float inv = 1f / d.y;
                float t1 = (minZ - start.y) * inv, t2 = (maxZ - start.y) * inv;
                Vector2 n1 = new Vector2(0f, -1f), n2 = new Vector2(0f, 1f);
                if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; Vector2 tn = n1; n1 = n2; n2 = tn; }
                if (t1 > tmin) { tmin = t1; nmin = n1; }
                if (t2 < tmax) tmax = t2;
                if (tmin > tmax) return false;
            }
            if (tmin < 0f || tmin > 1f) return false;
            t = tmin;
            normal = nmin;
            return true;
        }

        public bool Linecast(Vector3 from, Vector3 to, int mask)
        {
            Vector3 d = to - from;
            Vector3 hp, hn; float f;
            return CapsuleSweep(from, from, 0f, d, mask, out hp, out hn, out f);
        }

        public int OverlapCapsule(Vector3 p0, Vector3 p1, float radius, int mask, Span<int> results)
        {
            int n = 0;
            for (int i = 0; i < _walls.Count && n < results.Length; i++)
            {
                Wall w = _walls[i];
                if ((w.Mask & mask) == 0) continue;
                float cx = Mathf.Clamp(p0.x, w.MinX, w.MaxX), cz = Mathf.Clamp(p0.z, w.MinZ, w.MaxZ);
                float dx = p0.x - cx, dz = p0.z - cz;
                if (dx * dx + dz * dz <= radius * radius) results[n++] = w.Id;
            }
            return n;
        }
    }
}
