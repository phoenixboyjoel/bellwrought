// Bellwrought.Bosses — the frozen branch (A4 §3.2). Value type, immutable: once BossStateMachine enters Telegraph there is no
// API that replaces it; the only exits are Recover completion or a Cancel (Stagger / Death / InvalidPath) — QA_MATRIX E12.
using System;

namespace Bellwrought.Bosses
{
    public readonly struct BranchInstance : IEquatable<BranchInstance>
    {
        public readonly int BranchIndex;
        public readonly int BranchIdHash;
        public readonly int StepCount;
        public readonly SelectionReason Reason;
        public readonly long SelectionTick;
        public readonly long TellStartTick;
        public readonly uint RngStateBefore;
        public readonly float RngDraw;
        public readonly uint SnapshotHash;

        public BranchInstance(int branchIndex, int branchIdHash, int stepCount, SelectionReason reason, long selectionTick, long tellStartTick, uint rngStateBefore, float rngDraw, uint snapshotHash)
        {
            BranchIndex = branchIndex; BranchIdHash = branchIdHash; StepCount = stepCount; Reason = reason; SelectionTick = selectionTick; TellStartTick = tellStartTick;
            RngStateBefore = rngStateBefore; RngDraw = rngDraw; SnapshotHash = snapshotHash;
        }

        public static readonly BranchInstance None = new BranchInstance(-1, 0, 0, SelectionReason.None, -1, -1, 0u, 0f, 0u);
        public bool IsValid => BranchIndex >= 0;

        public bool Equals(BranchInstance o)
        {
            return BranchIndex == o.BranchIndex && BranchIdHash == o.BranchIdHash && StepCount == o.StepCount && Reason == o.Reason && SelectionTick == o.SelectionTick
                && TellStartTick == o.TellStartTick && RngStateBefore == o.RngStateBefore && RngDraw == o.RngDraw && SnapshotHash == o.SnapshotHash;
        }

        public override bool Equals(object obj) => obj is BranchInstance b && Equals(b);
        public override int GetHashCode() => unchecked(BranchIndex * 397 ^ (int)SnapshotHash ^ (int)SelectionTick);
        public static bool operator ==(BranchInstance a, BranchInstance b) => a.Equals(b);
        public static bool operator !=(BranchInstance a, BranchInstance b) => !a.Equals(b);
        public override string ToString() => IsValid ? "branch#" + BranchIndex + "@" + SelectionTick + " tell " + TellStartTick : "none";
    }
}
