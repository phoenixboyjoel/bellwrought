// Bellwrought.Bosses — selection result, the §17.9 / A4 §3.3 BranchRecord as a fixed ring buffer, and the read-only view
// Diagnostics (F1 overlay) and Capture read. No allocation after construction; records are immutable value copies.
using System;

namespace Bellwrought.Bosses
{
    /// <summary>What <see cref="BossBrain.Select"/> decided. Carries the RNG facts needed to replay the draw offline.</summary>
    public readonly struct SelectionResult
    {
        public readonly SelectionReason Reason;
        /// <summary>Branch index into <see cref="BossRuntime.Branches"/>; -1 when Reason is Reposition/Support/None.</summary>
        public readonly int BranchIndex;
        public readonly RepositionGoal Reposition;
        /// <summary>
        /// The boss-to-player distance the reposition is walking to, in metres, or a negative value for "the motor's own
        /// preferred band" (R-040). The brain is the only thing that holds the branch bands, so it is the only thing that
        /// can say which distances are usable; before this existed, Reposition meant "the phase default", and a default
        /// the motor considered already satisfied froze the fight at 3.50 m.
        /// </summary>
        public readonly float RepositionDistanceMetres;
        public readonly uint RngStateBefore;
        public readonly float RngDraw;
        public readonly float TotalWeight;
        public readonly int CandidateCount;

        public SelectionResult(SelectionReason reason, int branchIndex, RepositionGoal reposition, uint rngStateBefore, float rngDraw, float totalWeight, int candidateCount,
            float repositionDistanceMetres = -1f)
        {
            Reason = reason; BranchIndex = branchIndex; Reposition = reposition; RngStateBefore = rngStateBefore; RngDraw = rngDraw; TotalWeight = totalWeight; CandidateCount = candidateCount;
            RepositionDistanceMetres = repositionDistanceMetres;
        }

        public bool HasBranch => BranchIndex >= 0;
    }

    /// <summary>
    /// One row of the development selection log (A4 §3.3 BranchRecord, spec §15.4 "log branch selection in development").
    /// Written before Telegraph entry; the tell/recover/cancel facts are stamped later by replacing the ring slot with a copy.
    /// </summary>
    public readonly struct SelectionRecord
    {
        public readonly uint AttemptSeed;
        public readonly int BossIdHash;
        public readonly int PhaseIndex;
        public readonly SelectionReason Reason;
        public readonly int BranchIndex;
        public readonly int BranchIdHash;
        public readonly long SelectionTick;
        public readonly uint RngStateBefore;
        public readonly float RngDraw;
        public readonly float TotalWeight;
        public readonly int CandidateCount;
        public readonly uint SnapshotHash;
        public readonly float DistanceAtSelection;
        public readonly float AngleAtSelection;
        public readonly PlayerCommittedState PlayerStateAtSelection;
        public readonly long TellStartTick;
        public readonly long RecoverStartTick;
        public readonly BranchCancelReason Cancel;
        public readonly long CancelTick;
        public readonly int CancelStepIndex;

        public SelectionRecord(uint attemptSeed, int bossIdHash, int phaseIndex, in SelectionResult result, int branchIdHash, in SelectionSnapshot snapshot)
        {
            AttemptSeed = attemptSeed; BossIdHash = bossIdHash; PhaseIndex = phaseIndex;
            Reason = result.Reason; BranchIndex = result.BranchIndex; BranchIdHash = branchIdHash;
            SelectionTick = snapshot.Tick; RngStateBefore = result.RngStateBefore; RngDraw = result.RngDraw; TotalWeight = result.TotalWeight; CandidateCount = result.CandidateCount;
            SnapshotHash = snapshot.ComputeHash(); DistanceAtSelection = snapshot.Distance; AngleAtSelection = snapshot.SignedAngleDegrees; PlayerStateAtSelection = snapshot.PlayerState;
            TellStartTick = -1; RecoverStartTick = -1; Cancel = BranchCancelReason.None; CancelTick = -1; CancelStepIndex = -1;
        }

        private SelectionRecord(in SelectionRecord src, long tellStartTick, long recoverStartTick, BranchCancelReason cancel, long cancelTick, int cancelStepIndex)
        {
            AttemptSeed = src.AttemptSeed; BossIdHash = src.BossIdHash; PhaseIndex = src.PhaseIndex; Reason = src.Reason; BranchIndex = src.BranchIndex; BranchIdHash = src.BranchIdHash;
            SelectionTick = src.SelectionTick; RngStateBefore = src.RngStateBefore; RngDraw = src.RngDraw; TotalWeight = src.TotalWeight; CandidateCount = src.CandidateCount;
            SnapshotHash = src.SnapshotHash; DistanceAtSelection = src.DistanceAtSelection; AngleAtSelection = src.AngleAtSelection; PlayerStateAtSelection = src.PlayerStateAtSelection;
            TellStartTick = tellStartTick; RecoverStartTick = recoverStartTick; Cancel = cancel; CancelTick = cancelTick; CancelStepIndex = cancelStepIndex;
        }

        public SelectionRecord WithTellStart(long tick) => new SelectionRecord(in this, tick, RecoverStartTick, Cancel, CancelTick, CancelStepIndex);
        public SelectionRecord WithRecoverStart(long tick) => new SelectionRecord(in this, TellStartTick, tick, Cancel, CancelTick, CancelStepIndex);
        public SelectionRecord WithCancel(BranchCancelReason reason, long tick, int stepIndex) => new SelectionRecord(in this, TellStartTick, RecoverStartTick, reason, tick, stepIndex);

        /// <summary>Value equality on the selection facts (used by the determinism tests).</summary>
        public bool SameSelectionAs(in SelectionRecord o)
        {
            return AttemptSeed == o.AttemptSeed && BossIdHash == o.BossIdHash && PhaseIndex == o.PhaseIndex && Reason == o.Reason && BranchIndex == o.BranchIndex
                && BranchIdHash == o.BranchIdHash && SelectionTick == o.SelectionTick && RngStateBefore == o.RngStateBefore && RngDraw == o.RngDraw
                && TotalWeight == o.TotalWeight && CandidateCount == o.CandidateCount && SnapshotHash == o.SnapshotHash;
        }
    }

    /// <summary>Read-only face handed to Diagnostics / Capture. Index 0 = oldest retained record.</summary>
    public interface ISelectionAuditView
    {
        int Count { get; }
        int Capacity { get; }
        /// <summary>Total records ever appended (so a consumer can detect drops when Count == Capacity).</summary>
        long TotalAppended { get; }
        SelectionRecord Get(int index);
        bool TryGetLatest(out SelectionRecord record);
    }

    /// <summary>Fixed-capacity ring of <see cref="SelectionRecord"/>. Owner (state machine) appends and stamps; everyone else reads.</summary>
    public sealed class SelectionAuditLog : ISelectionAuditView
    {
        public const int DefaultCapacity = 256;

        private readonly SelectionRecord[] _ring;
        private int _head;   // index of the oldest
        private int _count;
        private long _total;

        public SelectionAuditLog(int capacity = DefaultCapacity)
        {
            if (capacity < 1) capacity = 1;
            _ring = new SelectionRecord[capacity];
        }

        public int Count => _count;
        public int Capacity => _ring.Length;
        public long TotalAppended => _total;

        public SelectionRecord Get(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
            return _ring[(_head + index) % _ring.Length];
        }

        public bool TryGetLatest(out SelectionRecord record)
        {
            if (_count == 0) { record = default; return false; }
            record = _ring[(_head + _count - 1) % _ring.Length];
            return true;
        }

        public void Append(in SelectionRecord record)
        {
            if (_count < _ring.Length)
            {
                _ring[(_head + _count) % _ring.Length] = record;
                _count++;
            }
            else
            {
                _ring[_head] = record;
                _head = (_head + 1) % _ring.Length;
            }
            _total++;
        }

        /// <summary>Replace the newest record (tell start / recover start / cancel stamps).</summary>
        public void ReplaceLatest(in SelectionRecord record)
        {
            if (_count == 0) return;
            _ring[(_head + _count - 1) % _ring.Length] = record;
        }

        public void Clear()
        {
            _head = 0;
            _count = 0;
            _total = 0;
        }
    }
}
