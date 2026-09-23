// Bellwrought.Presentation — WHAT A FLOOR CUE IS, IN NUMBERS (Wave J, lane J2).
//
// WHY THIS FILE EXISTS AT ALL, AND WHY THE NUMBERS ARE COPIED.
// `Bellwrought.Presentation` references Contracts and Core and nothing else (SHARED_CONTRACTS §9). It cannot see
// `MorrowfangAttackDefinitions`, where the toll's ring geometry is synthesized, and it must not: presentation reading
// the boss's own tables is the coupling A4 spent a wave removing. So the numbers live here, authored, with every one
// of them naming the constant it mirrors — the same shape `VictimReaction.JoltBreakDamage` already uses for
// Morrowfang's Break anchors, and with the same guard: `FloorCueTests` re-derives every id and every tell length from
// the SHIPPED catalog (`Data/Bosses/Morrowfang/morrowfang-attacks.json`) and fails when they drift apart.
//
// WHAT IT DESCRIBES. Two different things, deliberately kept apart because they must not look alike:
//
//   * THE TELL (`opensBranch`) — the authored accessibility cue `floorcue.broken_ring` (A4 §9, SHARED_CONTRACTS §8),
//     the thing the branch already carries on `TelegraphStarted`. It is an affordance layered on the animation, it is
//     governed by `Docs/WaveG/THE_DANCE_SPEC.md` §6, and it is NOT allowed to become a danger zone: it marks where the
//     collar is about to land, not where the attack will reach.
//   * THE HAZARD (`ExpandingRing` / `ShardLanes`) — the attack's own body. Collar Toll's ring is a real volume that
//     leaves the boss and crosses 7.15 m of floor over 0.79 s (`BossHazard`, D-7); §16.5 authors it in as many words:
//     "A bright physical pressure ring expands across the floor." Drawing it is not decoration and not an affordance.
//     Not drawing it is damage arriving from an object that does not exist on screen, which §15.4 forbids.
//
// THE ART IS WIDER THAN THE HITBOX, ON PURPOSE. Ring collision is 0.35 m; `RingArtThicknessMetres` is 0.50 m and the
// ratio 0.70 is under SHARED_CONTRACTS §4's 0.8 ceiling. The drawn band therefore CONTAINS the band that hurts, so a
// player who dodges the edge they can see is always outside the edge that can touch them. The error only ever runs in
// the player's favour, and that is the whole reason the drawn ring is allowed to be the fair warning.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>What a floor cue draws. `None` is a row that exists but is deliberately not drawn.</summary>
    public enum FloorCueShape : byte
    {
        None = 0,
        /// <summary>A planar ring leaving the strike point at a fixed speed, out to an authored maximum radius.</summary>
        ExpandingRing = 1,
        /// <summary>Lanes of shards leaving the strike point ahead of the boss (§16.7 "three narrow brass shard lanes").</summary>
        ShardLanes = 2,
    }

    /// <summary>One attack step's floor presence. Keyed by the step's attack id, hashed with the project-wide hash (D-019).</summary>
    [Serializable]
    public struct FloorCueRow
    {
        [Tooltip("Boss step attack id, exactly as the boss publishes it on TelegraphStarted / HitboxActivated.")]
        public string attackId;

        public FloorCueShape shape;

        [Tooltip("True when this step is its branch's step 0 — the id TelegraphStarted carries, and the only step that gets the gathering tell mark.")]
        public bool opensBranch;

        [Tooltip("Authored tell length in seconds (catalog windUpEnd). Shapes the gather; the mark still ends on the strike, whatever this says.")]
        public float tellSeconds;

        [Tooltip("Radius the hazard leaves the strike at, in metres.")]
        public float startRadiusMetres;
        [Tooltip("Outward speed in metres per second.")]
        public float speedMetresPerSecond;
        [Tooltip("Radius the hazard stops at.")]
        public float maxRadiusMetres;
        [Tooltip("Drawn band width. Must be >= the collision thickness so the visible edge contains the edge that hurts.")]
        public float artThicknessMetres;
        [Tooltip("Height the band is drawn at. The ring lies low; the shards ride higher (§16.7 'a different height').")]
        public float heightMetres;

        [Tooltip("ShardLanes only: lane count.")]
        public int lanes;
        [Tooltip("ShardLanes only: shards per lane.")]
        public int perLane;
        [Tooltip("ShardLanes only: total spread across all lanes, in degrees, centred on the boss's facing.")]
        public float laneSpreadDegrees;
        [Tooltip("ShardLanes only: metres between consecutive shards along one lane — the authored gap a player stands in.")]
        public float spacingMetres;
        [Tooltip("ShardLanes only: drawn half-size of one shard.")]
        public float shardArtRadiusMetres;

        /// <summary>Seconds the hazard is alive: the time its leading edge needs to cross from the strike to its maximum.</summary>
        public float HazardSeconds
        {
            get
            {
                if (speedMetresPerSecond <= 0f) return 0f;
                if (shape == FloorCueShape.ShardLanes)
                {
                    // The LAST shard of a lane still has to cross the range (mirrors MorrowfangAttackDefinitions.ShardLifeTicks).
                    float last = maxRadiusMetres + (perLane > 1 ? (perLane - 1) * spacingMetres : 0f);
                    return last / speedMetresPerSecond;
                }
                float span = maxRadiusMetres - startRadiusMetres;
                return span > 0f ? span / speedMetresPerSecond : 0f;
            }
        }
    }

    /// <summary>
    /// The rows, plus a hash index built once. Serializable so a scene or a generator can override the defaults
    /// without a code change; `EnsureBuilt` is idempotent and safe to call from OnEnable.
    /// </summary>
    [Serializable]
    public sealed class FloorCueTable
    {
        // ---------------------------------------------------------------- Morrowfang, spec §16.5 / §16.7

        /// <summary>`MorrowfangIds.CollarTollRingOne`.</summary>
        public const string CollarTollRingOne = "morrowfang.p1.collar_toll_ring_one";
        /// <summary>`MorrowfangIds.CollarTollRingTwo`.</summary>
        public const string CollarTollRingTwo = "morrowfang.p1.collar_toll_ring_two";
        /// <summary>`MorrowfangIds.BrokenTollRingOne`.</summary>
        public const string BrokenTollRingOne = "morrowfang.p2.broken_toll_ring_one";
        /// <summary>`MorrowfangIds.BrokenTollShards`.</summary>
        public const string BrokenTollShards = "morrowfang.p2.broken_toll_shards";
        /// <summary>`MorrowfangIds.BrokenTollRingTwo`.</summary>
        public const string BrokenTollRingTwo = "morrowfang.p2.broken_toll_ring_two";

        /// <summary>`MorrowfangAttackDefinitions.RingStartRadiusMetres` = BodyRadius 1.10 + 0.25 — where the collar strike ends and the ring leaves.</summary>
        public const float RingStartRadiusMetres = 1.35f;
        /// <summary>`MorrowfangAttackTable.RingSpeedMetresPerSecond` (A4 §5.1).</summary>
        public const float RingSpeedMetresPerSecond = 9f;
        /// <summary>`MorrowfangAttackTable.RingMaxRadiusMetres` (A4 §5.1). Collar Toll's DistanceMax is re-banded to exactly this.</summary>
        public const float RingMaxRadiusMetres = 8.5f;
        /// <summary>`MorrowfangAttackTable.RingArtThicknessMetres`. Collision is 0.35; 0.35/0.50 = 0.70, under §4's 0.80 ceiling.</summary>
        public const float RingArtThicknessMetres = 0.50f;
        /// <summary>`MorrowfangAttackDefinitions.RingHeightMetres` — a low planar attack (§16.5).</summary>
        public const float RingHeightMetres = 0.18f;

        /// <summary>`MorrowfangAttackDefinitions.ShardLanes` (§16.7 "three narrow brass shard lanes").</summary>
        public const int ShardLanes = 3;
        /// <summary>`MorrowfangAttackDefinitions.ShardsPerLane`.</summary>
        public const int ShardsPerLane = 4;
        /// <summary>`MorrowfangAttackDefinitions.ShardLaneSpreadDegrees`.</summary>
        public const float ShardLaneSpreadDegrees = 60f;
        /// <summary>`MorrowfangAttackDefinitions.ShardSpacingMetres` — §16.7 "The lanes have visible gaps"; this is the gap.</summary>
        public const float ShardSpacingMetres = 0.9f;
        /// <summary>`MorrowfangAttackDefinitions.ShardSpeedMetresPerSecond` — faster than the ring, which is what makes them read as a second axis.</summary>
        public const float ShardSpeedMetresPerSecond = 14f;
        /// <summary>`MorrowfangAttackDefinitions.ShardMaxRangeMetres`.</summary>
        public const float ShardMaxRangeMetres = 12f;
        /// <summary>`MorrowfangAttackDefinitions.ShardArtRadiusMetres`. Collision is 0.22; ratio 0.73.</summary>
        public const float ShardArtRadiusMetres = 0.30f;
        /// <summary>`MorrowfangAttackDefinitions.ShardHeightMetres` — §16.7 "a different height/color language from the floor ring".</summary>
        public const float ShardHeightMetres = 0.55f;

        /// <summary>The tolls' authored tell (catalog `windUpEnd` on both openers).</summary>
        public const float TollTellSeconds = 0.62f;
        /// <summary>A mid-branch toll step's own tell. Far inside reaction; it is a LEARNED beat, not a reacted one (RESEARCH_boss_grammar R16).</summary>
        public const float FollowUpTellSeconds = 0.06f;

        [SerializeField] private FloorCueRow[] rows = MorrowfangDefaults();

        [NonSerialized] private int[] _hashes;

        public int Count => rows != null ? rows.Length : 0;

        public FloorCueRow Get(int index) => rows[index];

        /// <summary>Builds the hash index. Idempotent; call it before the first lookup and after any SetRows.</summary>
        public void EnsureBuilt()
        {
            if (rows == null) rows = new FloorCueRow[0];
            if (_hashes != null && _hashes.Length == rows.Length) return;
            _hashes = new int[rows.Length];
            for (int i = 0; i < rows.Length; i++) _hashes[i] = Bellwrought.AttackIdHash.Of(rows[i].attackId);
        }

        public void SetRows(FloorCueRow[] value)
        {
            rows = value ?? new FloorCueRow[0];
            _hashes = null;
            EnsureBuilt();
        }

        /// <summary>Row index for a step attack-id hash, or -1. The hash is the project-wide one (`Bellwrought.AttackIdHash`).</summary>
        public int IndexOf(int attackIdHash)
        {
            EnsureBuilt();
            for (int i = 0; i < _hashes.Length; i++) if (_hashes[i] == attackIdHash) return i;
            return -1;
        }

        public bool TryGet(int attackIdHash, out FloorCueRow row)
        {
            int i = IndexOf(attackIdHash);
            if (i < 0) { row = default(FloorCueRow); return false; }
            row = rows[i];
            return true;
        }

        public int HashAt(int index)
        {
            EnsureBuilt();
            return _hashes[index];
        }

        /// <summary>
        /// The five steps that put something on the floor. Every other Morrowfang step is deliberately absent: a rake,
        /// a bite, a pounce and a rush are read off the BODY, and giving them a floor mark would be exactly the
        /// modern-action-game danger zone `RESEARCH_atmosphere` §11 and THE_DANCE_SPEC §6 both refuse.
        /// </summary>
        public static FloorCueRow[] MorrowfangDefaults()
        {
            return new[]
            {
                Ring(CollarTollRingOne, true, TollTellSeconds),
                Ring(CollarTollRingTwo, false, FollowUpTellSeconds),
                Ring(BrokenTollRingOne, true, TollTellSeconds),
                Shards(BrokenTollShards, FollowUpTellSeconds),
                Ring(BrokenTollRingTwo, false, FollowUpTellSeconds),
            };
        }

        private static FloorCueRow Ring(string id, bool opener, float tellSeconds)
        {
            return new FloorCueRow
            {
                attackId = id,
                shape = FloorCueShape.ExpandingRing,
                opensBranch = opener,
                tellSeconds = tellSeconds,
                startRadiusMetres = RingStartRadiusMetres,
                speedMetresPerSecond = RingSpeedMetresPerSecond,
                maxRadiusMetres = RingMaxRadiusMetres,
                artThicknessMetres = RingArtThicknessMetres,
                heightMetres = RingHeightMetres,
            };
        }

        private static FloorCueRow Shards(string id, float tellSeconds)
        {
            return new FloorCueRow
            {
                attackId = id,
                shape = FloorCueShape.ShardLanes,
                opensBranch = false,
                tellSeconds = tellSeconds,
                startRadiusMetres = 0f,
                speedMetresPerSecond = ShardSpeedMetresPerSecond,
                maxRadiusMetres = ShardMaxRangeMetres,
                artThicknessMetres = ShardArtRadiusMetres * 2f,
                heightMetres = ShardHeightMetres,
                lanes = ShardLanes,
                perLane = ShardsPerLane,
                laneSpreadDegrees = ShardLaneSpreadDegrees,
                spacingMetres = ShardSpacingMetres,
                shardArtRadiusMetres = ShardArtRadiusMetres,
            };
        }
    }
}
