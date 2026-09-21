// Bellwrought.Player — Wave F (lane F4). Two presentation facts the animation boundary had no way to carry, added as an
// OPTIONAL interface rather than by widening IPlayerAnimationDriver (that interface lives in PlayerAnimation.cs, which
// this lane does not own) or PlayerAnimationCue (Contracts). A driver that does not implement this is unaffected;
// PlayerController type-tests for it.
//
// 1. entryBlend. AttackDefinition.entryBlend is a real serialized field that had 0 occurrences in attacks.json, so one
//    hard-coded 0.045 s cross-fade served all 33 attacks and a 0.14 s Glaive jab blended in over the same time as a
//    0.68 s Maul wind-up. The values are now authored per attack and arrive here.
//
// 2. turn_l / turn_r. Both clips are authored at 18 ticks, exported, imported, and present as Animator states with
//    m_Transitions: []. Nothing played them and there is no PlayerState.Turn (PlayerState lives in Contracts/Ids.cs,
//    which this lane does not own). The pivot is not a state - it is a thing Locomotion does - so it is driven as a
//    per-frame cue from PlayerStateMachine.TurnInPlaceSign instead of by minting a state.
namespace Bellwrought.Player
{
    /// <summary>Optional companion to <see cref="IPlayerAnimationDriver"/>; implemented by <see cref="PlayerAnimatorDriver"/>.</summary>
    public interface IPlayerMotionCueReceiver
    {
        /// <summary>
        /// Cross-fade length, in seconds, for the NEXT <see cref="IPlayerAnimationDriver.OnStateEntered"/> call only.
        /// 0 means "use the driver's own default". Set from AttackDefinition.entryBlend.
        /// </summary>
        void SetNextEntryBlend(float seconds);

        /// <summary>
        /// Turn in place: +1 pivoting to the character's right (turn_r), -1 to the left (turn_l), 0 not pivoting.
        /// Called every rendered frame; the driver only acts on a change.
        /// </summary>
        void SetTurnInPlace(int sign);
    }
}
