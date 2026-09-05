// Bellwrought.Bosses — duo Commit Token contract (spec §19.4; A4 §7). Fencepost 1 ships the interface plus the trivial
// single-boss implementation; DuoCoordinator (lease handoffs ≥ 1.2 s, reservations, 0.55 s Break grace) lands in F3 and
// reads its constants from BossBalanceDefinition.
namespace Bellwrought.Bosses
{
    public readonly struct TokenLease
    {
        public readonly CombatantId Holder;
        public readonly long LeaseStartTick;
        public readonly long ExpectedEndTick;
        public readonly int BranchIdHash;

        public TokenLease(CombatantId holder, long leaseStartTick, long expectedEndTick, int branchIdHash)
        {
            Holder = holder; LeaseStartTick = leaseStartTick; ExpectedEndTick = expectedEndTick; BranchIdHash = branchIdHash;
        }

        public static readonly TokenLease None = new TokenLease(CombatantId.None, long.MinValue, long.MinValue, 0);
        public bool IsNone => Holder.IsNone;
    }

    /// <summary>Only the holder may telegraph branches with requiresCommitToken. Pure with respect to the scene; keyed on combat ticks.</summary>
    public interface ICommitToken
    {
        CombatantId Holder { get; }
        TokenLease CurrentLease { get; }
        /// <summary>Tick until which the partner of a Broken body may only defend/reposition (0.55 s grace); long.MinValue when none.</summary>
        long GraceUntilTick { get; }
        bool IsHeldBy(CombatantId body);
        /// <summary>Called at Telegraph entry of a token-requiring branch. False = not grantable now (the brain already filtered; this is the schedule-time guarantee).</summary>
        bool TryAcquire(CombatantId body, long tick, long expectedEndTick, int branchIdHash);
        /// <summary>Called at Recover exit / Stagger / Death of the holder.</summary>
        void Release(CombatantId body, long tick);
        void NotifyBreak(CombatantId brokenBody, long tick);
        void Reset();
    }

    /// <summary>Single-boss token: the owner always holds it, no grace, no handoffs. Lets every boss run the same selection path.</summary>
    public sealed class SingleBossCommitToken : ICommitToken
    {
        private readonly CombatantId _owner;
        private TokenLease _lease;

        public SingleBossCommitToken(CombatantId owner)
        {
            _owner = owner;
            _lease = TokenLease.None;
        }

        public CombatantId Holder => _owner;
        public TokenLease CurrentLease => _lease;
        public long GraceUntilTick => long.MinValue;
        public bool IsHeldBy(CombatantId body) => body == _owner;

        public bool TryAcquire(CombatantId body, long tick, long expectedEndTick, int branchIdHash)
        {
            if (body != _owner) return false;
            _lease = new TokenLease(body, tick, expectedEndTick, branchIdHash);
            return true;
        }

        public void Release(CombatantId body, long tick)
        {
            if (body == _owner) _lease = TokenLease.None;
        }

        public void NotifyBreak(CombatantId brokenBody, long tick)
        {
            // No partner to protect; the single boss's own RiposteWindow handles the punish.
        }

        public void Reset()
        {
            _lease = TokenLease.None;
        }
    }
}
