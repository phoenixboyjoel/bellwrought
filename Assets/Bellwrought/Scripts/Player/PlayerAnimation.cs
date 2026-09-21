// Bellwrought.Player — the thin animation boundary. PlayerStateChanged (Contracts) is the truth; this file adds the
// clip-name table (SHARED_CONTRACTS §13 naming: unfinished[_<weapon>]_<clip>) so B4's clips bind by name, and the
// IPlayerAnimationDriver hook PlayerController forwards state entries to. The Animator is never read for gameplay.
using System;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    /// <summary>Implemented by an animation component on the player prefab (PlayerAnimatorDriver here; Presentation may replace it once Contracts carries an AnimationCue event).</summary>
    public interface IPlayerAnimationDriver
    {
        void OnStateEntered(PlayerState state, string clipName, int durationTicks, bool loop, long tick);
        void OnLocomotion(bool moving, float speedNormalized);
        void SetRate(float rate);

        /// <summary>
        /// Per-frame locomotion pose for the 8-way blend tree (D-024f). <paramref name="strafeX"/> / <paramref name="strafeY"/>
        /// are the planar velocity decomposed into the body frame (right, forward) and divided by the baseline move speed;
        /// <paramref name="playbackRate"/> is the clips.json no-foot-slide rule from <see cref="PlayerLocomotion.PlaybackRate"/>.
        /// A driver with no blend tree may ignore all of it.
        /// </summary>
        void SetLocomotion(float strafeX, float strafeY, float speedNormalized, bool locked, float playbackRate);
    }

    public static class PlayerClipTable
    {
        public const string Subject = "unfinished";
        /// <summary>Weapon-independent idle. Prefer <see cref="IdleLoopFor"/>: B4 ships a per-weapon carry idle for each kit.</summary>
        public const string IdleLoop = "unfinished_idle_loop";
        public const string RunLoop = "unfinished_run_loop";

        // ---------------------------------------------------------------- hit reactions (Wave F, F-6)
        //
        // B4 authored four directional light-hurt clips and a real knockdown, all five were imported, and C# named
        // exactly one of them: HurtLight resolved to "unfinished_hurt_light", which clips.json lists as an ALIAS of
        // unfinished_hurt_front. So every light hit flinched forward — including one taken in the back — and the
        // 96-tick knockdown had no state that could reach it. The clips were always there; the table was not.

        /// <summary>Hit taken from in front. The alias unfinished_hurt_light points here, which is why nothing noticed.</summary>
        public const string HurtFrontClip = "unfinished_hurt_front";
        public const string HurtBackClip = "unfinished_hurt_back";
        public const string HurtLeftClip = "unfinished_hurt_left";
        public const string HurtRightClip = "unfinished_hurt_right";
        public const string HurtHeavyClip = "unfinished_hurt_heavy";
        public const string HurtKnockdownClip = "unfinished_hurt_knockdown";

        /// <summary>
        /// Authored length of <see cref="HurtKnockdownClip"/> in ticks (Art/Generated/Player/clips.json). It is the
        /// knockdown state's duration: the reaction IS the clip, and SHARED_CONTRACTS' clip-length rule says the two
        /// may not disagree. It lives here rather than on PlayerBaselineDefinition because the baseline is generated
        /// from Data/Weapons/attacks.json and the number is an ART fact, not a balance one — the body reaches the
        /// floor at tick 34 and starts to rise at 54, and moving either of those means re-authoring the clip.
        /// </summary>
        public const int KnockdownTicks = 96;

        /// <summary>
        /// The idle the player stands in while carrying <paramref name="weapon"/> (unfinished_&lt;token&gt;_idle_loop; the
        /// shared body clips are authored with the Vigil carry and the per-weapon idle re-poses the upper body, clips.json
        /// "sharedClipPolicy"). Falls back to the weapon-independent idle when no weapon is equipped.
        /// </summary>
        public static string IdleLoopFor(WeaponDefinition weapon)
        {
            if (weapon == null || string.IsNullOrEmpty(weapon.ClipToken)) return IdleLoop;
            return Subject + "_" + weapon.ClipToken + "_idle_loop";
        }

        /// <summary>True for the run loop of any kit (the locomotion driver switches between this and the idle without a state change).</summary>
        public static bool IsRunLoop(string clip)
        {
            return clip != null && clip.EndsWith("_run_loop", StringComparison.Ordinal);
        }

        /// <summary>Clip for a state entry. Attack states use the definition's authored clip name.</summary>
        public static string ClipFor(PlayerState state, AttackDefinition attack, WeaponDefinition weapon, bool moving)
        {
            return ClipFor(state, attack, weapon, moving, 0f);
        }

        /// <summary>
        /// Clip for a state entry, with the roll direction (travel yaw minus body yaw, positive to the character's right)
        /// that selects one of B4's four authored dodges. Selection only: i-frames, travel and duration come from the
        /// dodge definition (D-024f).
        /// </summary>
        public static string ClipFor(PlayerState state, AttackDefinition attack, WeaponDefinition weapon, bool moving, float dodgeRelativeYaw)
        {
            return ClipFor(state, attack, weapon, moving, dodgeRelativeYaw, 0f);
        }

        /// <summary>
        /// Clip for a state entry, with the roll direction AND the hurt direction (Wave F, F-6).
        /// <paramref name="hurtRelativeYaw"/> is the yaw of the direction the blow THREW the player, measured against
        /// body facing and positive to the character's right — i.e. PlayerStateMachine.StateDirection, which
        /// ApplyReaction already computes as the planar opposite of the contact normal. Selection only: the reaction's
        /// duration, its i-frames and its displacement are all decided before this is called.
        /// </summary>
        public static string ClipFor(PlayerState state, AttackDefinition attack, WeaponDefinition weapon, bool moving,
            float dodgeRelativeYaw, float hurtRelativeYaw)
        {
            if (attack != null && !string.IsNullOrEmpty(attack.ClipName))
            {
                switch (state)
                {
                    case PlayerState.Light1: case PlayerState.Light2: case PlayerState.Light3: case PlayerState.HeavyWindup: case PlayerState.HeavyActive:
                    case PlayerState.ChargedRelease: case PlayerState.DodgeAttack: case PlayerState.GuardCounter: case PlayerState.Utility:
                    case PlayerState.ArtVigilStance: case PlayerState.ArtVigilDeflectCut: case PlayerState.ArtVigilTimeoutCut:
                    case PlayerState.ArtMaulLeap: case PlayerState.ArtMaulLand:
                    case PlayerState.ArtGlaivePart1: case PlayerState.ArtGlaivePart2: case PlayerState.ArtGlaivePart3:
                        return attack.ClipName;
                }
            }
            string w = weapon != null && !string.IsNullOrEmpty(weapon.ClipToken) ? "_" + weapon.ClipToken : "";
            switch (state)
            {
                case PlayerState.Locomotion: return moving ? RunLoop : IdleLoopFor(weapon);
                case PlayerState.ChargeHold: return Subject + w + "_heavy_charged_hold";
                case PlayerState.Dodge: return PlayerLocomotion.DodgeClip(dodgeRelativeYaw);
                case PlayerState.GuardEnter: return Subject + w + "_guard_enter";
                case PlayerState.GuardLoop: return Subject + w + "_guard_loop";
                case PlayerState.GuardImpact: return Subject + w + "_guard_impact";
                case PlayerState.Deflect: return Subject + w + "_deflect";
                case PlayerState.GuardExit: return Subject + w + "_guard_exit";
                case PlayerState.GuardBreak: return Subject + "_guard_break";
                case PlayerState.Heal: return Subject + "_heal";
                case PlayerState.ArtGlaiveRecover: return Subject + "_glaive_art_recover";
                case PlayerState.HurtLight: return HurtClip(hurtRelativeYaw);
                case PlayerState.HurtHeavy: return HurtHeavyClip;
                case PlayerState.Knockdown: return HurtKnockdownClip;
                case PlayerState.Grabbed: return Subject + "_grabbed";
                case PlayerState.Death: return Subject + "_death";
                case PlayerState.ControlLocked: return IdleLoopFor(weapon);
                case PlayerState.Victory: return Subject + "_victory";
                case PlayerState.Interact: return Subject + "_interact";
                default: return IdleLoopFor(weapon);
            }
        }

        public static bool IsLoop(string clip)
        {
            return clip != null && clip.EndsWith("_loop", StringComparison.Ordinal);
        }

        /// <summary>
        /// Which of B4's four directional light-hurt clips a flinch uses, from the direction the blow threw the player
        /// measured against body facing (positive yaw is to the character's right, CapsuleMath: 0 = +Z, 90 = +X).
        ///
        /// The clips are named for where the hit CAME FROM, and the push points the other way, so the quadrants are the
        /// mirror of <see cref="PlayerLocomotion.DodgeClip"/>'s: thrown forwards means struck from behind. The
        /// boundaries are the same ±45 / ±135 quadrants as the dodge, deliberately — two different answers for "which
        /// of four directions is this" in the same kit would be a defect waiting to happen.
        ///
        /// All four clips are 17 ticks, exactly the length HurtLight already runs, so this is a pure swap: no timing,
        /// window or balance value changes with the direction.
        /// </summary>
        public static string HurtClip(float pushRelativeYawDegrees)
        {
            float d = pushRelativeYawDegrees;
            d %= 360f;
            if (d > 180f) d -= 360f;
            else if (d <= -180f) d += 360f;
            float a = d < 0f ? -d : d;
            if (a <= 45f) return HurtBackClip;     // thrown straight forward: the blow came from behind
            if (a >= 135f) return HurtFrontClip;   // thrown backwards: the blow came from the front
            return d > 0f ? HurtLeftClip : HurtRightClip;   // thrown to the right: the blow came from the left
        }

        /// <summary>The clip a reaction plays, for callers that hold a <see cref="ReactionKind"/> rather than a state.</summary>
        public static string HurtClipFor(ReactionKind reaction, float pushRelativeYawDegrees)
        {
            switch (reaction)
            {
                case ReactionKind.LightStagger: return HurtClip(pushRelativeYawDegrees);
                case ReactionKind.HeavyStagger: return HurtHeavyClip;
                case ReactionKind.Knockdown: return HurtKnockdownClip;
                case ReactionKind.Grabbed: return Subject + "_grabbed";
                default: return null;
            }
        }

        /// <summary>
        /// Every clip the player kit expects with its authored tick length (0 = untimed loop or boss-driven), for the prefab
        /// generator's clips.json cross-check. Shared clips first, then each weapon's 11 attack clips + guard family.
        /// </summary>
        public static void ForEachRequiredClip(PlayerBaselineDefinition baseline, WeaponDefinition[] weapons, Action<string, int> visit)
        {
            if (visit == null) return;
            visit(IdleLoop, 0);
            visit(RunLoop, 0);
            // D-024f: the eight authored walk loops the locomotion blend tree samples, and the four authored dodges the
            // roll selects between. Before Wave E these twelve clips were delivered, imported, and referenced by nothing,
            // so the cross-check never noticed if B4 stopped shipping one.
            for (int d = 0; d < PlayerLocomotion.DirectionCount; d++) visit(PlayerLocomotion.WalkClips[d], 0);
            int dodgeTicks = baseline != null ? baseline.DodgeDurationTicks : 0;
            visit(PlayerLocomotion.DodgeForwardClip, dodgeTicks);
            visit(PlayerLocomotion.DodgeBackClip, dodgeTicks);
            visit(PlayerLocomotion.DodgeLeftClip, dodgeTicks);
            visit(PlayerLocomotion.DodgeRightClip, dodgeTicks);
            visit(Subject + "_guard_break", baseline != null ? baseline.GuardBreakTicks : 0);
            visit(Subject + "_heal", baseline != null ? baseline.PhialDurationTicks : 0);
            // Wave F, F-6: the four directional light-hurt clips and the knockdown. They were delivered, imported and
            // visited by nothing, so the cross-check would not have noticed if B4 stopped shipping one — the same
            // failure mode D-024f found for the eight walk loops and the four dodges.
            int hurtLightTicks = baseline != null ? baseline.HurtLightTicks : 0;
            visit(Subject + "_hurt_light", hurtLightTicks);
            visit(HurtFrontClip, hurtLightTicks);
            visit(HurtBackClip, hurtLightTicks);
            visit(HurtLeftClip, hurtLightTicks);
            visit(HurtRightClip, hurtLightTicks);
            visit(HurtKnockdownClip, KnockdownTicks);
            visit(HurtHeavyClip, baseline != null ? baseline.HurtHeavyTicks : 0);
            visit(Subject + "_grabbed", 0);
            visit(Subject + "_death", 0);
            visit(Subject + "_victory", 0);
            visit(Subject + "_interact", 0);
            if (weapons == null) return;
            for (int i = 0; i < weapons.Length; i++)
            {
                WeaponDefinition w = weapons[i];
                if (w == null) continue;
                string t = "_" + w.ClipToken;
                visit(IdleLoopFor(w), 0);   // the carry idle the player stands in with this kit (and the controller's default state)
                visit(Subject + t + "_guard_enter", baseline != null ? baseline.GuardEnterTicks : 0);
                visit(Subject + t + "_guard_loop", 0);
                visit(Subject + t + "_guard_impact", baseline != null ? baseline.GuardImpactTicks : 0);
                visit(Subject + t + "_deflect", baseline != null ? baseline.DeflectTicks : 0);
                visit(Subject + t + "_guard_exit", baseline != null ? baseline.GuardExitTicks : 0);
                visit(Subject + t + "_heavy_charged_hold", 0);
                VisitAttack(w.Light1, visit); VisitAttack(w.Light2, visit); VisitAttack(w.Light3, visit); VisitAttack(w.Heavy, visit);
                VisitAttack(w.Charged, visit); VisitAttack(w.DodgeAttack, visit); VisitAttack(w.GuardCounter, visit); VisitAttack(w.Utility, visit);
                for (int a = 0; a < w.ArtPartCount; a++) VisitAttack(w.ArtPart(a), visit);
                if (w.WeaponId == WeaponId.ThornGlaive) visit(Subject + "_glaive_art_recover", w.ArtRecoverTicks);
            }
        }

        private static void VisitAttack(AttackDefinition d, Action<string, int> visit)
        {
            if (d == null || string.IsNullOrEmpty(d.ClipName)) return;
            int ticks = d.Ticks.RecoveryEndMax > d.Ticks.RecoveryEnd ? d.Ticks.RecoveryEndMax : d.Ticks.RecoveryEnd;
            visit(d.ClipName, ticks);
        }
    }
}
