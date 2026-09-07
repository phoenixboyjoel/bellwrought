// Bellwrought.Bosses.Morrowfang — the Courtyard of the First Toll as a readable diagram (§11.7): every position the
// fight, the capture rig and Practice need, resolved by name. Generic ids (center, edge.*, corner.*) fall through to the
// shared ArenaAnchors maths so a scenario written for any arena still resolves here; the bespoke ids are §16.3's.
//
// World axes follow the project convention: north = +Z, east = +X, yaw 0° faces north. The entrance is at south and the
// silent bell arch is at visual north (§16.3), so the player walks in facing the arch and the boss.
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang
{
    [DisallowMultipleComponent]
    public sealed class MorrowfangAnchors : MonoBehaviour
    {
        [SerializeField] private Vector3 arenaCentre = Vector3.zero;
        [SerializeField] private float arenaRadius = MorrowfangTuning.ArenaRadius;
        [SerializeField, Tooltip("How far inside the radius edge and corner anchors sit, so nothing is authored inside the cloister wall.")]
        private float edgeInset = 1.6f;

        [Header("Bespoke anchors (§16.3)")]
        [SerializeField] private Transform entranceSouth;
        [SerializeField] private Transform bellArchNorth;
        [SerializeField] private Transform bossIntro;
        [SerializeField] private Transform bossPractice;
        [SerializeField] private Transform playerPractice;
        [SerializeField] private Transform deathStaging;

        public Vector3 ArenaCentre => arenaCentre;
        public float ArenaRadius => arenaRadius;
        public float EdgeInset => edgeInset;

        public void AuthorSerializedReferences(Vector3 centre, float radius, float inset,
            Transform entrance, Transform arch, Transform intro, Transform practiceBoss, Transform practicePlayer, Transform death)
        {
            arenaCentre = centre;
            arenaRadius = radius;
            edgeInset = inset;
            entranceSouth = entrance;
            bellArchNorth = arch;
            bossIntro = intro;
            bossPractice = practiceBoss;
            playerPractice = practicePlayer;
            deathStaging = death;
        }

        /// <summary>Resolve an anchor id to a floor position. Bespoke ids win; anything else falls through to ArenaAnchors.</summary>
        public bool TryResolve(string anchorId, out Vector3 position)
        {
            Transform t = Bespoke(anchorId);
            if (t != null) { position = t.position; return true; }
            switch (anchorId)
            {
                case MorrowfangIds.AnchorCentre:
                    position = arenaCentre;
                    return true;
                case MorrowfangIds.AnchorEntranceSouth:
                    return ArenaAnchors.TryResolve("edge.south", arenaCentre, arenaRadius, edgeInset, out position);
                case MorrowfangIds.AnchorBellArchNorth:
                    return ArenaAnchors.TryResolve("edge.north", arenaCentre, arenaRadius, edgeInset, out position);
                case MorrowfangIds.AnchorBossIntro:
                    // §16.3 boss intro staging: forward of the arch, on the north inlay ring, facing the entrance.
                    position = arenaCentre + Vector3.forward * MorrowfangTuning.FloorInlayRingRadii[2];
                    return true;
                case MorrowfangIds.AnchorBossPractice:
                    position = arenaCentre + Vector3.forward * MorrowfangTuning.FloorInlayRingRadii[0];
                    return true;
                case MorrowfangIds.AnchorPlayerPractice:
                    position = arenaCentre + Vector3.back * 1.4f;
                    return true;
                case MorrowfangIds.AnchorDeathStaging:
                    position = arenaCentre + Vector3.forward * MorrowfangTuning.FloorInlayRingRadii[1];
                    return true;
                default:
                    return ArenaAnchors.TryResolve(anchorId, arenaCentre, arenaRadius, edgeInset, out position);
            }
        }

        /// <summary>Yaw an actor placed at <paramref name="anchorId"/> should face by default (looking at the arena centre).</summary>
        public float DefaultYawAt(string anchorId)
        {
            Vector3 p;
            if (!TryResolve(anchorId, out p)) return 0f;
            Vector3 toCentre = arenaCentre - p; toCentre.y = 0f;
            if (toCentre.sqrMagnitude < 1e-6f) return 0f;
            return Mathf.Atan2(toCentre.x, toCentre.z) * Mathf.Rad2Deg;
        }

        private Transform Bespoke(string anchorId)
        {
            switch (anchorId)
            {
                case MorrowfangIds.AnchorEntranceSouth: return entranceSouth;
                case MorrowfangIds.AnchorBellArchNorth: return bellArchNorth;
                case MorrowfangIds.AnchorBossIntro: return bossIntro;
                case MorrowfangIds.AnchorBossPractice: return bossPractice;
                case MorrowfangIds.AnchorPlayerPractice: return playerPractice;
                case MorrowfangIds.AnchorDeathStaging: return deathStaging;
                default: return null;
            }
        }
    }
}
