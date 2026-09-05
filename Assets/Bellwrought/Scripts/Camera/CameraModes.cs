// Bellwrought.Camera — camera modes, their data profiles and the authority rules for changing them (spec §11.1–11.2;
// SHARED_CONTRACTS §7). Every number is a starting value (A5 mid preset: yaw 45°, pitch 52°, 17 m, FOV 28°).
using System;
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>Spec §11.2 modes, in the order listed there.</summary>
    public enum CameraMode : byte
    {
        Hub, ArenaIntro, FreeCombat, SoftLockCombat, HardLockCombat, BossTransition, StaggerFocus, Death, Victory, PracticeReplay
    }

    /// <summary>Which CinemachineCamera family is live: the Combat Lab rig, a boss arena, or the Unrung Cloister.</summary>
    public enum CameraContext : byte { Lab, Arena, Hub }

    public enum CameraModeReason : byte
    {
        Explicit, LockChanged, PlayerDeath, PlayerVictory, PhaseTransition, PhaseTransitionEnded, Stagger, StaggerEnded,
        ControlLock, ControlReturn, Reset
    }

    /// <summary>
    /// One mode's authored framing (spec §11.2 "Each mode owns: target group; zoom range; damping; aim lead; rotation
    /// allowance; collision behavior; screen-space safe regions; shake budget; transition duration; UI visibility").
    /// </summary>
    [Serializable]
    public sealed class CameraModeProfile
    {
        public CameraMode mode;
        [Tooltip("Player-to-camera distance in metres (spec 15–19).")] public float distance = 17f;
        [Tooltip("Zoom range the group framing may dolly within (per boss; Morrowfang 15.5–18.5).")] public float zoomMin = 15.5f;
        public float zoomMax = 18.5f;
        [Tooltip("Vertical field of view in degrees (spec 24–32).")] public float fieldOfView = 28f;
        [Tooltip("Position composer damping in seconds per axis (camera-local x, y, z).")] public Vector3 damping = new Vector3(0.35f, 0.35f, 0.5f);
        [Tooltip("Soft aim lead as a fraction of screen width (spec: no more than 8%).")] public float aimLeadFraction = 0.05f;
        [Tooltip("Horizontal rotation allowance in degrees (0 = camera anchored to arena orientation).")] public float rotationAllowanceDegrees = 0f;
        public bool collision = true;
        [Tooltip("Normalized margin of the 16:9 safe frame used by ICameraFrameQuery.IsInSafeFrame callers.")] public float safeFrameMargin = 0.08f;
        [Tooltip("Multiplier on the impulse budget while this mode is live (0 disables shake).")] public float shakeBudgetScale = 1f;
        [Tooltip("Blend length into this mode, seconds.")] public float transitionSeconds = 0.6f;
        public bool uiVisible = true;
        [Tooltip("Composer screen position: 0 = centre, +y is DOWN the screen; 0.05 puts the player ~45% from the bottom.")] public Vector2 screenPosition = new Vector2(0f, 0.05f);
        [Tooltip("Composer dead zone (fraction of screen); small so micro-positioning never drifts the camera.")] public Vector2 deadZone = new Vector2(0.04f, 0.03f);
        [Tooltip("Weight of the lock/boss target in the framing group (0 = follow the player only).")] public float targetWeight = 0f;
        [Tooltip("Weight of the player in the framing group.")] public float playerWeight = 1f;
        [Tooltip("Enable group framing (dolly within the zoom range so player and target both stay readable).")] public bool useGroupFraming = false;
        [Tooltip("Fraction of the screen the framed group should fill.")] public float framingSize = 0.7f;

        public CameraModeProfile Clone()
        {
            return (CameraModeProfile)MemberwiseClone();
        }

        /// <summary>Spec/A5 starting values for every mode.</summary>
        public static CameraModeProfile Default(CameraMode mode)
        {
            CameraModeProfile p = new CameraModeProfile { mode = mode };
            switch (mode)
            {
                case CameraMode.Hub:
                    p.distance = 19f; p.zoomMin = 18f; p.zoomMax = 20f; p.fieldOfView = 32f;
                    p.damping = new Vector3(0.6f, 0.6f, 0.8f); p.aimLeadFraction = 0f; p.transitionSeconds = 1.0f;
                    p.deadZone = new Vector2(0.06f, 0.05f); p.shakeBudgetScale = 0.5f;
                    break;
                case CameraMode.ArenaIntro:
                    p.distance = 18.5f; p.damping = new Vector3(1.0f, 1.0f, 1.2f); p.aimLeadFraction = 0f;
                    p.targetWeight = 1f; p.playerWeight = 0.4f; p.useGroupFraming = true; p.framingSize = 0.75f;
                    p.transitionSeconds = 1.2f; p.uiVisible = false; p.shakeBudgetScale = 0.5f;
                    break;
                case CameraMode.FreeCombat:
                    p.targetWeight = 0.35f; // soft group framing keeps the boss visible when reasonably close
                    break;
                case CameraMode.SoftLockCombat:
                    p.targetWeight = 0.45f;
                    break;
                case CameraMode.HardLockCombat:
                    p.targetWeight = 0.8f; p.useGroupFraming = true; p.framingSize = 0.7f;
                    p.damping = new Vector3(0.3f, 0.3f, 0.45f); p.transitionSeconds = 0.4f;
                    break;
                case CameraMode.BossTransition:
                    p.distance = 18f; p.targetWeight = 1f; p.playerWeight = 0.3f; p.useGroupFraming = true; p.framingSize = 0.8f;
                    p.damping = new Vector3(0.8f, 0.8f, 1.0f); p.aimLeadFraction = 0f; p.transitionSeconds = 0.8f;
                    p.uiVisible = false; p.shakeBudgetScale = 0.75f;
                    break;
                case CameraMode.StaggerFocus:
                    p.distance = 15.8f; p.zoomMin = 15.5f; p.zoomMax = 17f; p.targetWeight = 0.9f; p.useGroupFraming = true; p.framingSize = 0.65f;
                    p.damping = new Vector3(0.25f, 0.25f, 0.35f); p.transitionSeconds = 0.35f;
                    break;
                case CameraMode.Death:
                    p.distance = 16f; p.damping = new Vector3(1.5f, 1.5f, 1.8f); p.aimLeadFraction = 0f;
                    p.transitionSeconds = 1.8f; p.uiVisible = false; p.shakeBudgetScale = 0f;
                    break;
                case CameraMode.Victory:
                    p.distance = 18.5f; p.targetWeight = 0.6f; p.useGroupFraming = true; p.framingSize = 0.75f;
                    p.damping = new Vector3(1.0f, 1.0f, 1.2f); p.aimLeadFraction = 0f; p.transitionSeconds = 1.5f; p.shakeBudgetScale = 0f;
                    break;
                case CameraMode.PracticeReplay:
                    p.targetWeight = 0.35f; p.uiVisible = false;
                    break;
            }
            return p;
        }

        public static CameraModeProfile[] Defaults()
        {
            CameraModeProfile[] all = new CameraModeProfile[CameraModeRules.ModeCount];
            for (int i = 0; i < all.Length; i++) all[i] = Default((CameraMode)i);
            return all;
        }

        /// <summary>Spec §11.1 ranges; used by the generator and the EditMode test.</summary>
        public bool IsWithinSpec(out string problem)
        {
            if (distance < 15f || distance > 19f) { problem = mode + ": distance " + distance + " outside 15–19 m"; return false; }
            if (fieldOfView < 24f || fieldOfView > 32f) { problem = mode + ": FOV " + fieldOfView + " outside 24–32°"; return false; }
            if (aimLeadFraction < 0f || aimLeadFraction > 0.08f) { problem = mode + ": aim lead " + aimLeadFraction + " above 8% of width"; return false; }
            if (zoomMin > zoomMax || zoomMin < 14f || zoomMax > 22f) { problem = mode + ": zoom range " + zoomMin + "–" + zoomMax + " invalid"; return false; }
            if (rotationAllowanceDegrees < 0f || rotationAllowanceDegrees > 15f) { problem = mode + ": rotation allowance " + rotationAllowanceDegrees; return false; }
            problem = null;
            return true;
        }
    }

    /// <summary>
    /// Authority over mode changes (SHARED_CONTRACTS §2/§7: the camera-mode service is the only writer). Higher priority
    /// wins; sticky modes (intro, transition, stagger) are left only by their own release or a higher request; Death and
    /// Victory are terminal until an explicit Reset.
    /// </summary>
    public static class CameraModeRules
    {
        public const int ModeCount = 10;

        public static int Priority(CameraMode mode)
        {
            switch (mode)
            {
                case CameraMode.Death: return 100;
                case CameraMode.Victory: return 90;
                case CameraMode.BossTransition: return 80;
                case CameraMode.ArenaIntro: return 70;
                case CameraMode.StaggerFocus: return 60;
                case CameraMode.HardLockCombat: return 50;
                case CameraMode.SoftLockCombat: return 40;
                case CameraMode.FreeCombat: return 30;
                case CameraMode.PracticeReplay: return 25;
                default: return 20; // Hub
            }
        }

        public static bool IsTerminal(CameraMode mode) => mode == CameraMode.Death || mode == CameraMode.Victory;

        /// <summary>Held until released by the owning event (ControlReturn, PhaseTransitionEnded, Stagger exit).</summary>
        public static bool IsSticky(CameraMode mode) => mode == CameraMode.BossTransition || mode == CameraMode.ArenaIntro || mode == CameraMode.StaggerFocus;

        public static bool IsCombat(CameraMode mode) => mode == CameraMode.FreeCombat || mode == CameraMode.SoftLockCombat || mode == CameraMode.HardLockCombat;

        /// <summary>
        /// May <paramref name="from"/> change to <paramref name="to"/>? <paramref name="release"/> is true when the request comes
        /// from the event that ends a sticky mode (or Reset for terminal modes).
        /// </summary>
        public static bool CanTransition(CameraMode from, CameraMode to, bool release)
        {
            if (from == to) return true;
            if (IsTerminal(from)) return release;
            if (IsSticky(from) && !release && Priority(to) <= Priority(from)) return false;
            return true;
        }

        /// <summary>The combat mode implied by lock state and the soft-lock setting (spec §11.2).</summary>
        public static CameraMode CombatModeFor(bool hardLocked, bool softLockActive)
        {
            if (hardLocked) return CameraMode.HardLockCombat;
            return softLockActive ? CameraMode.SoftLockCombat : CameraMode.FreeCombat;
        }
    }
}
