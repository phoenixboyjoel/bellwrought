// Bellwrought.Presentation — the single place Animator hashes are computed (A3 §3.8 A-11; spec §10.8 "no scattered
// string Animator calls"). Animator controller states are named exactly like the PlayerState / BossState enum members.
using UnityEngine;

namespace Bellwrought.Presentation
{
    public static class AnimHashes
    {
        /// <summary>A3 §1.2's 35, plus PlayerState.Knockdown in Wave F (F-6). The table itself is built from Enum.GetNames,
        /// so this is the cross-check, not the source.</summary>
        public const int PlayerStateCount = 36;

        public static readonly int[] PlayerStates = BuildPlayerStates();
        public static readonly int[] BossStates = BuildBossStates();

        // The locomotion parameter set. Mirrors Bellwrought.Player.PlayerLocomotion.Param* by name; Presentation
        // publishes the hashes but, since Wave J (J3), writes none of them. The whole set has one writer —
        // Bellwrought.Player.PlayerAnimatorDriver — because the pose parameters and the cadence parameter are only
        // correct together, and the cadence needs the motor's base speed and the clips' authored foot speeds, neither of
        // which Presentation can reach without duplicating a magnitude. See PlayerAnimationDriver's header.
        public static readonly int Speed = Animator.StringToHash("Speed");
        public static readonly int StrafeX = Animator.StringToHash("StrafeX");
        public static readonly int StrafeY = Animator.StringToHash("StrafeY");
        public static readonly int Locked = Animator.StringToHash("Locked");
        /// <summary>D-024f: the locomotion state's speed multiplier (the clips.json no-foot-slide rule). Mirrors Bellwrought.Player.PlayerLocomotion.ParamLocomotionRate.</summary>
        public static readonly int LocomotionRate = Animator.StringToHash("LocomotionRate");
        public static readonly int ChargeFraction = Animator.StringToHash("ChargeFraction");
        public static readonly int Hurt = Animator.StringToHash("Hurt");
        public static readonly int Break = Animator.StringToHash("Break");
        public static readonly int Recover = Animator.StringToHash("Recover");

        public static int ForPlayerState(PlayerState state)
        {
            int i = (int)state;
            return i >= 0 && i < PlayerStates.Length ? PlayerStates[i] : PlayerStates[0];
        }

        public static int ForBossState(BossState state)
        {
            int i = (int)state;
            return i >= 0 && i < BossStates.Length ? BossStates[i] : BossStates[0];
        }

        private static int[] BuildPlayerStates()
        {
            string[] names = System.Enum.GetNames(typeof(PlayerState));
            int[] hashes = new int[names.Length];
            for (int i = 0; i < names.Length; i++) hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }

        private static int[] BuildBossStates()
        {
            string[] names = System.Enum.GetNames(typeof(BossState));
            int[] hashes = new int[names.Length];
            for (int i = 0; i < names.Length; i++) hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }
    }
}
