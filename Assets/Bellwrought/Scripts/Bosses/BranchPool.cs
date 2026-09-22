// Bellwrought.Bosses — boss-wide per-branch runtime state (cooldowns, use counts). Read by BossBrain through the view
// interface (deterministic input, never mutated by the brain); written only by BossStateMachine when a branch is used.
using System;

namespace Bellwrought.Bosses
{
    public interface IBranchPoolView
    {
        int Count { get; }
        long CooldownUntil(int branchIndex);
        int UseCount(int branchIndex);
        long LastUsedTick(int branchIndex);
    }

    public sealed class BranchPool : IBranchPoolView
    {
        private readonly long[] _cooldownUntil;
        private readonly int[] _useCount;
        private readonly long[] _lastUsed;

        public BranchPool(int branchCount)
        {
            if (branchCount < 0) throw new ArgumentOutOfRangeException(nameof(branchCount));
            _cooldownUntil = new long[branchCount];
            _useCount = new int[branchCount];
            _lastUsed = new long[branchCount];
            Reset();
        }

        public int Count => _cooldownUntil.Length;
        public long CooldownUntil(int branchIndex) => _cooldownUntil[branchIndex];
        public int UseCount(int branchIndex) => _useCount[branchIndex];
        public long LastUsedTick(int branchIndex) => _lastUsed[branchIndex];

        /// <summary>
        /// Called at Telegraph entry. It counts the use, stamps the commit tick, and arms a PROVISIONAL cooldown from
        /// here so the branch is unavailable while it is running; <see cref="ArmCooldownFrom"/> re-arms it from the tick
        /// the branch actually ends.
        /// </summary>
        public void MarkUsed(int branchIndex, long tick, int cooldownTicks)
        {
            _useCount[branchIndex]++;
            _lastUsed[branchIndex] = tick;
            _cooldownUntil[branchIndex] = tick + cooldownTicks;
        }

        /// <summary>
        /// WAVE G / G2. Re-arm the cooldown from the tick the branch ENDED (recovery complete, or the tick a cancel
        /// counted as a use). A4 §5's cooldown column says "the cooldown starts when the branch is committed", and taken
        /// literally that made a branch's own duration eat its own cooldown: <c>foreclaw_rake</c> runs 1.65 s (tell 0.55
        /// + active 0.25 + recovery 0.85) against a 2.0 s cooldown, so 0.35 s of lockout survived the branch, and
        /// <c>bell_jaw_snap</c> kept 0.48 s of 1.6 s. Every authored cooldown was therefore roughly the number the table
        /// says MINUS the length of the attack it governs, which is why a melee player saw the same two branches trade
        /// places: nothing was ever really locked out. The authored numbers did not move; the clock they run on did.
        ///
        /// <see cref="LastUsedTick"/> deliberately stays the COMMIT tick — it is what the culmination repeat rule and the
        /// audit replay mean by "when was this last used" — so only availability moved.
        /// </summary>
        public void ArmCooldownFrom(int branchIndex, long endTick, int cooldownTicks)
        {
            if (branchIndex < 0 || branchIndex >= _cooldownUntil.Length) return;
            long until = endTick + cooldownTicks;
            if (until > _cooldownUntil[branchIndex]) _cooldownUntil[branchIndex] = until;
        }

        public void Reset()
        {
            for (int i = 0; i < _cooldownUntil.Length; i++)
            {
                _cooldownUntil[i] = long.MinValue;
                _useCount[i] = 0;
                _lastUsed[i] = long.MinValue;
            }
        }
    }
}
