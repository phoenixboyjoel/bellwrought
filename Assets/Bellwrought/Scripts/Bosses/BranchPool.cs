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

        /// <summary>Called at Telegraph entry: the cooldown starts when the branch is committed, not when it ends (A4 §5 cooldown column).</summary>
        public void MarkUsed(int branchIndex, long tick, int cooldownTicks)
        {
            _useCount[branchIndex]++;
            _lastUsed[branchIndex] = tick;
            _cooldownUntil[branchIndex] = tick + cooldownTicks;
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
