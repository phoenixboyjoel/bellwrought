// Bellwrought.Bosses — the only input BossBrain sees (A4 §4.2, CR-4; spec §15.4 allowed inputs).
// Immutable, value-only, built by BossPerception from IPlayerObservable + boss state + arena/camera queries once per decision tick.
// It contains NO input types, NO references to the player object, NO pending/buffered input; every field is committed past
// evidence (EditMode test Snapshot_HasNoInputTypes asserts this by reflection).
using UnityEngine;

namespace Bellwrought.Bosses
{
    public readonly struct SelectionSnapshot
    {
        // ---- clock / phase
        public readonly long Tick;
        public readonly int PhaseIndex;

        // ---- geometry (sim space; Y = floor)
        public readonly Vector3 BossPosition;
        public readonly Vector3 BossForward;
        public readonly Vector3 PlayerPosition;
        public readonly Vector3 PlayerForward;
        public readonly Vector3 PlayerVelocity;
        /// <summary>Horizontal boss-pivot → player distance in metres; float.MaxValue when there is no player.</summary>
        public readonly float Distance;
        /// <summary>Signed bearing of the player from the boss forward, degrees, positive to the boss's left.</summary>
        public readonly float SignedAngleDegrees;
        public readonly float DistanceToArenaEdge;
        public readonly float FreeRunwayForward;
        public readonly float FreeRunwayBehind;
        /// <summary>
        /// Clear chest-to-chest sight line against ArenaSolid (D-024e). This is the §15.4 input the fairness gate is
        /// built on now; the two camera-frame booleans that used to sit beside it are gone, because a filter the player
        /// can flip by turning the camera is an off switch, not a gate (R-042 supersedes R-033).
        /// </summary>
        public readonly bool LineOfSight;

        // ---- committed player state (past evidence only)
        public readonly PlayerCommittedState PlayerState;
        public readonly long PlayerStateEnteredTick;
        public readonly bool PlayerGuardActive;
        public readonly bool PlayerInIFrames;
        /// <summary>Guard activations in the last 4 s (spec §15.4 "guarded repeatedly in the recent past").</summary>
        public readonly int GuardStreak4s;
        public readonly float RetreatDistanceLast1_5s;
        public readonly float TimeInCloseRangeSeconds;
        /// <summary>Heals started this attempt (Healing state entries), counted by perception; D-012 first-heal exemption.</summary>
        public readonly int HealCountThisAttempt;
        /// <summary>Tick of the last heal-punish selection; long.MinValue when none (D-012 20 s cap).</summary>
        public readonly long LastHealPunishTick;

        // ---- boss history (previous two, anti-repeat)
        public readonly int LastBranchIndex;
        public readonly int PrevBranchIndex;
        public readonly int LastGroupHash;
        public readonly long LastAttackEndedTick;
        public readonly float NeutralSeconds;

        // ---- boss resources
        public readonly float BossHealth;
        public readonly float BossHealthFraction;
        public readonly float BreakMeter;
        public readonly int BreakCountThisPhase;

        // ---- duo / projectiles
        public readonly bool CommitTokenHeld;
        public readonly long TokenGraceUntilTick;
        public readonly int ProjectilesLive;
        /// <summary>Free slots under the normal cap (90).</summary>
        public readonly int ProjectileBudgetFree;
        /// <summary>Free slots under the peak cap (160); only branches flagged usesPeakBudget compare against it.</summary>
        public readonly int ProjectileBudgetFreePeak;

        public SelectionSnapshot(in Builder b)
        {
            Tick = b.Tick; PhaseIndex = b.PhaseIndex;
            BossPosition = b.BossPosition; BossForward = b.BossForward; PlayerPosition = b.PlayerPosition; PlayerForward = b.PlayerForward; PlayerVelocity = b.PlayerVelocity;
            Distance = b.Distance; SignedAngleDegrees = b.SignedAngleDegrees; DistanceToArenaEdge = b.DistanceToArenaEdge;
            FreeRunwayForward = b.FreeRunwayForward; FreeRunwayBehind = b.FreeRunwayBehind;
            LineOfSight = b.LineOfSight;
            PlayerState = b.PlayerState; PlayerStateEnteredTick = b.PlayerStateEnteredTick; PlayerGuardActive = b.PlayerGuardActive; PlayerInIFrames = b.PlayerInIFrames;
            GuardStreak4s = b.GuardStreak4s; RetreatDistanceLast1_5s = b.RetreatDistanceLast1_5s; TimeInCloseRangeSeconds = b.TimeInCloseRangeSeconds;
            HealCountThisAttempt = b.HealCountThisAttempt; LastHealPunishTick = b.LastHealPunishTick;
            LastBranchIndex = b.LastBranchIndex; PrevBranchIndex = b.PrevBranchIndex; LastGroupHash = b.LastGroupHash; LastAttackEndedTick = b.LastAttackEndedTick; NeutralSeconds = b.NeutralSeconds;
            BossHealth = b.BossHealth; BossHealthFraction = b.BossHealthFraction; BreakMeter = b.BreakMeter; BreakCountThisPhase = b.BreakCountThisPhase;
            CommitTokenHeld = b.CommitTokenHeld; TokenGraceUntilTick = b.TokenGraceUntilTick; ProjectilesLive = b.ProjectilesLive; ProjectileBudgetFree = b.ProjectileBudgetFree;
            ProjectileBudgetFreePeak = b.ProjectileBudgetFreePeak;
        }

        public bool HasPlayer => Distance < float.MaxValue;

        /// <summary>Order-stable digest of every field (logged in <see cref="SelectionRecord"/> so a draw can be replayed offline).</summary>
        public uint ComputeHash()
        {
            uint h = StableHash.Seed;
            h = StableHash.Mix(h, Tick); h = StableHash.Mix(h, PhaseIndex);
            h = MixVector(h, BossPosition); h = MixVector(h, BossForward); h = MixVector(h, PlayerPosition); h = MixVector(h, PlayerForward); h = MixVector(h, PlayerVelocity);
            h = StableHash.Mix(h, Distance); h = StableHash.Mix(h, SignedAngleDegrees); h = StableHash.Mix(h, DistanceToArenaEdge);
            h = StableHash.Mix(h, FreeRunwayForward); h = StableHash.Mix(h, FreeRunwayBehind);
            h = StableHash.Mix(h, LineOfSight);
            h = StableHash.Mix(h, (int)PlayerState); h = StableHash.Mix(h, PlayerStateEnteredTick); h = StableHash.Mix(h, PlayerGuardActive); h = StableHash.Mix(h, PlayerInIFrames);
            h = StableHash.Mix(h, GuardStreak4s); h = StableHash.Mix(h, RetreatDistanceLast1_5s); h = StableHash.Mix(h, TimeInCloseRangeSeconds);
            h = StableHash.Mix(h, HealCountThisAttempt); h = StableHash.Mix(h, LastHealPunishTick);
            h = StableHash.Mix(h, LastBranchIndex); h = StableHash.Mix(h, PrevBranchIndex); h = StableHash.Mix(h, LastGroupHash); h = StableHash.Mix(h, LastAttackEndedTick); h = StableHash.Mix(h, NeutralSeconds);
            h = StableHash.Mix(h, BossHealth); h = StableHash.Mix(h, BossHealthFraction); h = StableHash.Mix(h, BreakMeter); h = StableHash.Mix(h, BreakCountThisPhase);
            h = StableHash.Mix(h, CommitTokenHeld); h = StableHash.Mix(h, TokenGraceUntilTick); h = StableHash.Mix(h, ProjectilesLive); h = StableHash.Mix(h, ProjectileBudgetFree);
            h = StableHash.Mix(h, ProjectileBudgetFreePeak);
            return h;
        }

        private static uint MixVector(uint h, Vector3 v)
        {
            h = StableHash.Mix(h, v.x); h = StableHash.Mix(h, v.y); return StableHash.Mix(h, v.z);
        }

        /// <summary>Mutable staging area for perception and tests; <see cref="ToSnapshot"/> freezes it.</summary>
        public struct Builder
        {
            public long Tick; public int PhaseIndex;
            public Vector3 BossPosition, BossForward, PlayerPosition, PlayerForward, PlayerVelocity;
            public float Distance, SignedAngleDegrees, DistanceToArenaEdge, FreeRunwayForward, FreeRunwayBehind;
            public bool LineOfSight;
            public PlayerCommittedState PlayerState; public long PlayerStateEnteredTick; public bool PlayerGuardActive, PlayerInIFrames;
            public int GuardStreak4s; public float RetreatDistanceLast1_5s, TimeInCloseRangeSeconds;
            public int HealCountThisAttempt; public long LastHealPunishTick;
            public int LastBranchIndex, PrevBranchIndex, LastGroupHash; public long LastAttackEndedTick; public float NeutralSeconds;
            public float BossHealth, BossHealthFraction, BreakMeter; public int BreakCountThisPhase;
            public bool CommitTokenHeld; public long TokenGraceUntilTick; public int ProjectilesLive, ProjectileBudgetFree, ProjectileBudgetFreePeak;

            /// <summary>Neutral defaults: no player (Distance = MaxValue), no history, clear line of sight, token held, large budget.</summary>
            public static Builder Neutral(long tick)
            {
                Builder b = default;
                b.Tick = tick;
                b.BossForward = Vector3.forward;
                b.PlayerForward = Vector3.back;
                b.Distance = float.MaxValue;
                b.LineOfSight = true;
                b.LastBranchIndex = -1;
                b.PrevBranchIndex = -1;
                b.LastGroupHash = 0;
                b.LastAttackEndedTick = long.MinValue;
                b.LastHealPunishTick = long.MinValue;
                b.PlayerStateEnteredTick = long.MinValue;
                b.CommitTokenHeld = true;
                b.TokenGraceUntilTick = long.MinValue;
                b.ProjectileBudgetFree = int.MaxValue;
                b.ProjectileBudgetFreePeak = int.MaxValue;
                b.BossHealthFraction = 1f;
                b.DistanceToArenaEdge = float.MaxValue;
                b.FreeRunwayForward = float.MaxValue;
                b.FreeRunwayBehind = float.MaxValue;
                return b;
            }

            public SelectionSnapshot ToSnapshot() => new SelectionSnapshot(in this);
        }
    }
}
