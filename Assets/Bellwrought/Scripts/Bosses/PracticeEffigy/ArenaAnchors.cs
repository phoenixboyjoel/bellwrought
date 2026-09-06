// Bellwrought.Bosses — pure arena-anchor resolution for IPracticeScenario placement rows (Contracts ScenarioActorPlacement:
// "center | edge.north|east|south|west | corner.ne|nw|se|sw"). World axes: north = +Z, east = +X (LabSceneBuilder: the
// effigy at +Z is "north of the player"). Yaw follows Unity: 0° faces +Z (north), 90° faces +X (east).
using System;
using UnityEngine;

namespace Bellwrought.Bosses
{
    public static class ArenaAnchors
    {
        public const string Center = "center";

        /// <summary>Resolve an anchor id to a world position on the arena floor. Edge/corner anchors sit <paramref name="edgeInset"/> inside the radius.</summary>
        public static bool TryResolve(string anchorId, Vector3 center, float radius, float edgeInset, out Vector3 position)
        {
            position = center;
            string id = anchorId == null ? "" : anchorId.Trim().ToLowerInvariant();
            if (id.Length == 0 || id == Center) return true;
            Vector3 dir;
            if (!TryDirection(id, out dir)) return false;
            float r = radius - edgeInset;
            if (r < 0f) r = 0f;
            position = center + dir * r;
            return true;
        }

        /// <summary>Unit direction on the floor for an edge/corner anchor (false for center/unknown).</summary>
        public static bool TryDirection(string anchorId, out Vector3 direction)
        {
            direction = Vector3.zero;
            string id = anchorId == null ? "" : anchorId.Trim().ToLowerInvariant();
            switch (id)
            {
                case "edge.north": direction = Vector3.forward; return true;
                case "edge.south": direction = Vector3.back; return true;
                case "edge.east": direction = Vector3.right; return true;
                case "edge.west": direction = Vector3.left; return true;
                case "corner.ne": direction = new Vector3(0.70710678f, 0f, 0.70710678f); return true;
                case "corner.nw": direction = new Vector3(-0.70710678f, 0f, 0.70710678f); return true;
                case "corner.se": direction = new Vector3(0.70710678f, 0f, -0.70710678f); return true;
                case "corner.sw": direction = new Vector3(-0.70710678f, 0f, -0.70710678f); return true;
                default: return false;
            }
        }

        public static bool IsKnown(string anchorId)
        {
            string id = anchorId == null ? "" : anchorId.Trim().ToLowerInvariant();
            if (id.Length == 0 || id == Center) return true;
            Vector3 d;
            return TryDirection(id, out d);
        }

        public static Vector3 ForwardFromYaw(float yawDegrees)
        {
            float r = yawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static float NormalizeYaw(float yawDegrees)
        {
            float y = yawDegrees % 360f;
            if (y < 0f) y += 360f;
            return y;
        }
    }

    /// <summary>Resolved actor placement for one scenario (pure; PracticeEffigyScenario applies it).</summary>
    public readonly struct ResolvedPlacement
    {
        public readonly Vector3 PlayerPosition;
        public readonly float PlayerYawDegrees;
        public readonly Vector3 BossPosition;
        public readonly float BossYawDegrees;
        /// <summary>True when both rows named the same anchor and the boss was pushed out along the player's facing.</summary>
        public readonly bool Coincident;
        public ResolvedPlacement(Vector3 playerPosition, float playerYaw, Vector3 bossPosition, float bossYaw, bool coincident)
        {
            PlayerPosition = playerPosition; PlayerYawDegrees = playerYaw; BossPosition = bossPosition; BossYawDegrees = bossYaw; Coincident = coincident;
        }
    }

    public static class PracticeScenarioPlacement
    {
        /// <summary>
        /// Resolve a scenario's placement block. Distinct anchors: both rows are honoured literally (position + facingDeg).
        /// Same anchor for both actors (every F1 catalog row says "center"/"center"): the player takes the anchor and its
        /// facing; the boss stands <paramref name="standoffMetres"/> ahead along the player's facing and faces the player
        /// (the boss row's facingDeg is ignored — noted in <paramref name="note"/>). Unknown anchors fall back to center.
        /// </summary>
        public static ResolvedPlacement Resolve(ScenarioPlacement placement, Vector3 center, float radius, float edgeInset, float standoffMetres, out string note)
        {
            string playerAnchor = placement != null && placement.player != null ? placement.player.arenaPos : ArenaAnchors.Center;
            string bossAnchor = placement != null && placement.boss != null ? placement.boss.arenaPos : ArenaAnchors.Center;
            float playerYaw = placement != null && placement.player != null ? ArenaAnchors.NormalizeYaw(placement.player.facingDeg) : 0f;
            float bossYaw = placement != null && placement.boss != null ? ArenaAnchors.NormalizeYaw(placement.boss.facingDeg) : 0f;
            note = "";

            Vector3 playerPos, bossPos;
            if (!ArenaAnchors.TryResolve(playerAnchor, center, radius, edgeInset, out playerPos)) { note = "unknown player anchor '" + playerAnchor + "' → center"; playerPos = center; playerAnchor = ArenaAnchors.Center; }
            if (!ArenaAnchors.TryResolve(bossAnchor, center, radius, edgeInset, out bossPos)) { note = Append(note, "unknown boss anchor '" + bossAnchor + "' → center"); bossPos = center; bossAnchor = ArenaAnchors.Center; }

            bool coincident = Same(playerAnchor, bossAnchor);
            if (coincident)
            {
                Vector3 fwd = ArenaAnchors.ForwardFromYaw(playerYaw);
                bossPos = playerPos + fwd * standoffMetres;
                bossYaw = ArenaAnchors.NormalizeYaw(playerYaw + 180f);
                note = Append(note, "same anchor '" + Canon(playerAnchor) + "': boss placed " + standoffMetres.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m ahead of the player, facing it");
            }
            return new ResolvedPlacement(playerPos, playerYaw, bossPos, bossYaw, coincident);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(Canon(a), Canon(b), StringComparison.Ordinal);
        }

        private static string Canon(string id)
        {
            string c = id == null ? "" : id.Trim().ToLowerInvariant();
            return c.Length == 0 ? ArenaAnchors.Center : c;
        }

        private static string Append(string note, string more)
        {
            return string.IsNullOrEmpty(note) ? more : note + "; " + more;
        }
    }
}
