// Bellwrought.Bosses.Morrowfang — the three-stage tracking contract (spec §15.5; A4 §6) expressed as pure data plus the
// arithmetic that proves it. Nothing here touches Unity: the EditMode tests evaluate the same functions the driver does.
//
// How the three stages map onto the shared framework, without a parallel API:
//   Acquisition  = BossState.Acquire. BossEncounter turns the motor at MorrowfangDriver-set
//                  BossMotor.TurnRateDegreesPerSecond × PhaseRuntime.AcquireTurnRateScale (full rate).
//   Commitment   = BossState.Telegraph. BossEncounter turns at a hard-coded 0.4 × that rate, so authoring the
//                  acquisition rate authors the commitment rate at exactly 40% — the A4 §6 ceiling, by construction.
//   Active       = BossState.Attack. BossEncounter calls BossMotor.LockFacing(true) at the first active tick, and no
//                  TurnToward runs in Attack at all, so correction is structurally zero. Where an attack locks EARLIER
//                  than that (Chain Pounce: 0.15 s before launch, spec §16.5), MorrowfangDriver locks it early; where
//                  the spec explicitly authorises steering inside the active window (Shoulder Rush first third, §16.5),
//                  MorrowfangDriver unlocks for that window only and spends a hard cap of total degrees.
//
// There is no path by which a hit volume follows a successful dodge: the volumes ride the body, the body's facing is
// frozen, and the frozen branch cannot be replaced (BossStateMachine.CurrentBranch has no setter).
namespace Bellwrought.Bosses.Morrowfang
{
    /// <summary>Per-step tracking authoring (A4 §6 TrackingProfile). Seconds are relative to the step's own tell start.</summary>
    public sealed class MorrowfangTracking
    {
        /// <summary>Acquisition turn rate in degrees per second; the commitment rate is 40% of this (framework constant).</summary>
        public float AcquisitionDegreesPerSecond = 180f;

        /// <summary>
        /// Seconds BEFORE the tell ends at which facing freezes. 0 = freeze when the tell ends (the framework default for
        /// every attack whose active window opens at the tell end). Chain Pounce and each Twin Pounce leap author 0.15
        /// (spec §16.5 "target direction locks 0.15 seconds before launch").
        /// </summary>
        public float LockLeadSecondsBeforeTellEnd = 0f;

        /// <summary>Seconds after the active window opens during which the spec explicitly authorises steering (0 = none).</summary>
        public float ActiveSteerSeconds = 0f;

        /// <summary>Turn rate during <see cref="ActiveSteerSeconds"/>.</summary>
        public float ActiveSteerDegreesPerSecond = 0f;

        /// <summary>Hard ceiling on the TOTAL degrees the active window may steer, whatever the rate or duration.</summary>
        public float ActiveCorrectionCapDegrees = 0f;

        /// <summary>True only for attacks whose hit volume sweeps around the boss's own body along a path fixed at selection.</summary>
        public bool SweepAroundBody = false;

        /// <summary>
        /// WAVE H / H4 - A LEAP AIMS WHERE THE ANIMAL IS GOING (H-R3's gap-closer rule, and the answer to the kiting
        /// measurement).
        ///
        /// A pounce resolves its landing point ONCE, at the lock tick, and then flies for 0.44 s. Against a player who
        /// is standing still that is exact. Against a player who is moving it lands where they WERE 0.59 s ago, which
        /// is why the measured contact band of both pounces against a chained roller was empty - not narrow, empty.
        ///
        /// With this set, the landing point is displaced by the radial ground the player gave up DURING THE WIND-UP,
        /// scaled by (time still to fly / length of the wind-up). No speed constant and no prediction of intent: it is
        /// committed, already-happened displacement, read once, at the same tick everything else about this step is
        /// frozen. A player who changes direction after the lock - which is what a dodge is - defeats it completely,
        /// and that is the distinction this lane exists to make mechanical: <b>dodging still works, kiting does not.</b>
        /// The lead is still clamped by MorrowfangMotion.ClampTargetDistance, so the leap can never exceed its own
        /// authored travel band.
        /// </summary>
        public bool LeadsTargetByWindUpDrift = false;

        /// <summary>Commitment rate implied by the framework's fixed 0.4 factor on the Telegraph state.</summary>
        public float CommitmentDegreesPerSecond => AcquisitionDegreesPerSecond * FrameworkCommitmentFactor;

        /// <summary>BossEncounter.Tick, case BossState.Telegraph: `0.4f * AcquireTurnRateScale`. Mirrored, never redefined.</summary>
        public const float FrameworkCommitmentFactor = 0.4f;

        /// <summary>A4 §6: the commitment rate may not exceed 40% of the acquisition rate.</summary>
        public const float MaxCommitmentFraction = 0.4f;

        public bool CommitmentWithinContract => CommitmentDegreesPerSecond <= AcquisitionDegreesPerSecond * MaxCommitmentFraction + 1e-4f;

        /// <summary>Locks strictly before the active window opens (the launch), as §15.5 stage 3 requires.</summary>
        public bool LocksBeforeActive(float activeStartSecondsAfterTell)
        {
            return LockLeadSecondsBeforeTellEnd > 0f || activeStartSecondsAfterTell >= 0f;
        }

        /// <summary>
        /// Degrees this step may still correct after the lock point. Zero for everything except the one attack the spec
        /// authorises to steer, and even there it is bounded by the smaller of (rate × window) and the hard cap.
        /// </summary>
        public float MaxActiveCorrectionDegrees()
        {
            if (ActiveSteerSeconds <= 0f || ActiveSteerDegreesPerSecond <= 0f) return 0f;
            float byRate = ActiveSteerSeconds * ActiveSteerDegreesPerSecond;
            return byRate < ActiveCorrectionCapDegrees ? byRate : ActiveCorrectionCapDegrees;
        }

        public MorrowfangTracking Clone()
        {
            return new MorrowfangTracking
            {
                AcquisitionDegreesPerSecond = AcquisitionDegreesPerSecond,
                LockLeadSecondsBeforeTellEnd = LockLeadSecondsBeforeTellEnd,
                ActiveSteerSeconds = ActiveSteerSeconds,
                ActiveSteerDegreesPerSecond = ActiveSteerDegreesPerSecond,
                ActiveCorrectionCapDegrees = ActiveCorrectionCapDegrees,
                SweepAroundBody = SweepAroundBody,
                LeadsTargetByWindUpDrift = LeadsTargetByWindUpDrift,
            };
        }
    }
}
