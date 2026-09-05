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
    }

    public static class PlayerClipTable
    {
        public const string Subject = "unfinished";
        public const string IdleLoop = "unfinished_idle_loop";
        public const string RunLoop = "unfinished_run_loop";

        /// <summary>Clip for a state entry. Attack states use the definition's authored clip name.</summary>
        public static string ClipFor(PlayerState state, AttackDefinition attack, WeaponDefinition weapon, bool moving)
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
                case PlayerState.Locomotion: return moving ? RunLoop : IdleLoop;
                case PlayerState.ChargeHold: return Subject + w + "_heavy_charged_hold";
                case PlayerState.Dodge: return Subject + "_dodge";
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
                case PlayerState.ControlLocked: return IdleLoop;
                case PlayerState.Victory: return Subject + "_victory";
                case PlayerState.Interact: return Subject + "_interact";
                default: return IdleLoop;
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
            visit(Subject + "_dodge", baseline != null ? baseline.DodgeDurationTicks : 0);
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

    /// <summary>
    /// Placeholder driver: plays the Animator state named exactly like the clip (the prefab generator builds one state per
    /// clip). Presentation only: it reads PlayerStateChanged through PlayerController and never writes combat truth.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAnimatorDriver : MonoBehaviour, IPlayerAnimationDriver
    {
        [SerializeField] private Animator animator;
        [SerializeField] private float locomotionBlend = 0.08f;

        private int _current;
        private bool _locomotionMoving;

        public Animator Animator { get { return animator; } set { animator = value; } }

        public void OnStateEntered(PlayerState state, string clipName, int durationTicks, bool loop, long tick)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(clipName)) return;
            int hash = Animator.StringToHash(clipName);
            if (!animator.HasState(0, hash)) return;
            _current = hash;
            if (state == PlayerState.Locomotion) animator.CrossFade(hash, locomotionBlend, 0, 0f);
            else animator.Play(hash, 0, 0f);
        }

        public void OnLocomotion(bool moving, float speedNormalized)
        {
            if (animator == null || animator.runtimeAnimatorController == null || moving == _locomotionMoving) return;
            _locomotionMoving = moving;
            int hash = Animator.StringToHash(moving ? PlayerClipTable.RunLoop : PlayerClipTable.IdleLoop);
            if (animator.HasState(0, hash)) { _current = hash; animator.CrossFade(hash, locomotionBlend, 0, 0f); }
        }

        public void SetRate(float rate)
        {
            if (animator != null) animator.speed = rate;
        }
    }
}
