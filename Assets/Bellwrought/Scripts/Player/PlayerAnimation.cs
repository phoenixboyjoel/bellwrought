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
                case PlayerState.HurtLight: return Subject + "_hurt_light";
                case PlayerState.HurtHeavy: return Subject + "_hurt_heavy";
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
            visit(Subject + "_hurt_light", baseline != null ? baseline.HurtLightTicks : 0);
            visit(Subject + "_hurt_heavy", baseline != null ? baseline.HurtHeavyTicks : 0);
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
