// Bellwrought.Camera — camera modes, their data profiles and the authority rules for changing them (spec §11.1–11.2;
// SHARED_CONTRACTS §7). Every number is a starting value (A5 mid preset: yaw 45°, pitch 52°, 17 m, FOV 28°).
// Fix wave 2 (critic cycle 1, defects 8/11): group framing is no longer CinemachineGroupFraming; every combat mode runs the
// HUD-safe CameraFramingSolver, and a profile says whether the solver may dolly inside the zoom range and whether its
// preference is the player's feet (free/soft) or the centre of the actor pair (lock, stagger, intro, transition, victory).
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
        /// <summary>
        /// Spec §11.1's "optional small horizontal orbit only if it improves controller aiming and does not compromise
        /// readability", expressed as the combat bound on |yaw offset| and capped by <see cref="CombatOrbitCeilingDegrees"/>.
        /// 12° is what CameraOrbitSafeFrameTests proves safe against the boss's own off-screen gate; do not raise it
        /// without re-running that sweep (R-033).
        /// </summary>
        public const float CombatOrbitAllowanceDegrees = 12f;
        /// <summary>Hard ceiling on a combat profile's rotation allowance (spec §11.1 "small").</summary>
        public const float CombatOrbitCeilingDegrees = 15f;
        /// <summary>
        /// The Hub is a navigation space (§14.2), not an arena, and its camera has to reach a 13.2 m ring of doors from the
        /// centre. §11.1's 14–22 m zoom band is an arena rule, so the hub band is checked against its own ceiling — set at
        /// 26 m, 3 m above the 23.0 m orbit-reachability threshold measured in CameraHubFramingTests.
        /// </summary>
        public const float HubZoomCeilingMetres = 26f;

        public CameraMode mode;
        [Tooltip("Player-to-camera distance in metres (spec 15–19).")] public float distance = 17f;
        [Tooltip("Zoom range the HUD-safe solver may dolly within when allowDolly is on (per boss; Morrowfang 15.5–18.5).")] public float zoomMin = 15.5f;
        public float zoomMax = 18.5f;
        [Tooltip("Vertical field of view in degrees (spec 24–32). Never changed by framing: px/m stays readable (A5).")] public float fieldOfView = 28f;
        [Tooltip("Position composer damping in seconds per axis (camera-local x, y, z).")] public Vector3 damping = new Vector3(0.35f, 0.35f, 0.5f);
        [Tooltip("Soft aim lead as a fraction of screen width (spec: no more than 8%).")] public float aimLeadFraction = 0.05f;
        [Tooltip("Horizontal rotation allowance in degrees (0 = camera anchored to arena orientation).")] public float rotationAllowanceDegrees = 0f;
        public bool collision = true;
        [Tooltip("Normalized margin of the 16:9 safe frame used by ICameraFrameQuery.IsInSafeFrame callers.")] public float safeFrameMargin = 0.08f;
        [Tooltip("Multiplier on the impulse budget while this mode is live (0 disables shake).")] public float shakeBudgetScale = 1f;
        [Tooltip("Blend length into this mode, seconds.")] public float transitionSeconds = 0.6f;
        public bool uiVisible = true;
        [Tooltip("Preferred composition: 0 = centre, +y is DOWN the screen; 0.05 puts the player's feet ~45% from the bottom. The HUD-safe solver moves away from it only as far as the actors need.")] public Vector2 screenPosition = new Vector2(0f, 0.05f);
        [Tooltip("Composer dead zone (fraction of screen); small so micro-positioning never drifts the camera.")] public Vector2 deadZone = new Vector2(0.04f, 0.03f);
        [Tooltip("Weight of the lock/primary target in the framing group's weighted average (0 = follow the player only; 1 = the pair's midpoint).")] public float targetWeight = 0f;
        [Tooltip("Weight of the player in the framing group.")] public float playerWeight = 1f;
        [Tooltip("Let the HUD-safe solver dolly inside [zoomMin, zoomMax] when the pair cannot fit at the mode distance (lock framing rule, §7).")] public bool allowDolly = false;
        [Tooltip("True: screenPosition is where the centre of the actor pair should sit (lock modes). False: where the player's feet should sit.")] public bool preferPairCentre = false;
        [Tooltip("Reserve the HUD band at the top and keep the target's top below it (critic cycle 1, defect 8).")] public bool hudSafe = true;
        [Tooltip("Hub navigation (O-D1): the yaw orbit wraps the full circle and the player drives the dolly inside [zoomMin, zoomMax]. Combat profiles never set this — a fight keeps the authored distance.")] public bool freeOrbit = false;
        [Tooltip("Seconds the manual yaw offset is held after the last orbit input before the auto-recenter ease begins.")] public float recenterHoldSeconds = 0.45f;
        [Tooltip("Time constant of the ease back to the authored yaw, seconds. 0 snaps.")] public float recenterSeconds = 0.55f;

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
                    // Wave D / D-3. The shipped band (18–20 m, allowDolly off) could not see the cloister it stood in:
                    // from dead centre the HUD-safe frame reaches 6.45 m up-screen and 12.36 m into its top corners, and
                    // the Warden Doors sit at 13.2 m with their plaques at 12.21 m, so NO door was ever on screen. The
                    // arithmetic that fixes it is measured, not guessed (CameraHubFramingTests):
                    //   * a fixed frame that holds all six doors at once needs 62.0 m at this pitch and FOV, where the
                    //     0.15 m inscription renders 4.1 px tall — "all six legible at once from the centre" is
                    //     impossible, not merely expensive, and no zoom band can deliver it;
                    //   * 23.0 m is the threshold at which EVERY door can be brought inside the HUD-safe band by the yaw
                    //     orbit (at 22.5 m none can, at any offset). zoomMax 24 m keeps 1 m of margin and leaves the
                    //     worst orbit-framed inscription at 10.1 px;
                    //   * zoomMin 16 m is the reading end, below the authored distance: the inscription that measures
                    //     14.8–15.7 px at 19 m only gets taller as the player pulls in.
                    // distance stays the authored 19 m, so arriving in the hub looks exactly as it did.
                    p.distance = 19f; p.zoomMin = 16f; p.zoomMax = 24f; p.fieldOfView = 32f;
                    p.damping = new Vector3(0.6f, 0.6f, 0.8f); p.aimLeadFraction = 0f; p.transitionSeconds = 1.0f;
                    p.deadZone = new Vector2(0.06f, 0.05f); p.shakeBudgetScale = 0.5f;
                    p.allowDolly = true;
                    p.freeOrbit = true; p.rotationAllowanceDegrees = 180f; p.recenterHoldSeconds = 0f; p.recenterSeconds = 0.45f;
                    break;
                case CameraMode.ArenaIntro:
                    p.distance = 18.5f; p.damping = new Vector3(1.0f, 1.0f, 1.2f); p.aimLeadFraction = 0f;
                    p.targetWeight = 1f; p.playerWeight = 0.4f; p.allowDolly = true; p.preferPairCentre = true;
                    p.screenPosition = new Vector2(0f, 0.02f);
                    p.transitionSeconds = 1.2f; p.uiVisible = false; p.shakeBudgetScale = 0.5f;
                    break;
                case CameraMode.FreeCombat:
                    // A light pull toward the boss; the solver keeps it readable regardless. allowDolly is on because at the
                    // kit's widest separation (player −7.3 m, effigy +1.7 m) the pair does not fit between the top HUD band and
                    // the bottom cluster at 17 m: without the dolly the player's feet are forced to row 983 of 1080.
                    p.targetWeight = 0.2f; p.allowDolly = true;
                    p.rotationAllowanceDegrees = CombatOrbitAllowanceDegrees;
                    break;
                case CameraMode.SoftLockCombat:
                    p.targetWeight = 0.35f; p.allowDolly = true;
                    p.rotationAllowanceDegrees = CombatOrbitAllowanceDegrees;
                    break;
                case CameraMode.HardLockCombat:
                    p.targetWeight = 1f; p.allowDolly = true; p.preferPairCentre = true; // the pair's midpoint, centred (§7 lock framing)
                    p.zoomMax = 19f; // lock frames the whole pair, so it gets the full spec §11.1 distance range (15–19 m)
                    p.screenPosition = new Vector2(0f, 0.04f);
                    p.damping = new Vector3(0.3f, 0.3f, 0.45f); p.transitionSeconds = 0.35f;
                    // A hard lock is an act of framing, so it takes the offset back faster than the free camera does.
                    p.rotationAllowanceDegrees = CombatOrbitAllowanceDegrees; p.recenterHoldSeconds = 0.25f; p.recenterSeconds = 0.30f;
                    break;
                case CameraMode.BossTransition:
                    p.distance = 18f; p.targetWeight = 1f; p.playerWeight = 0.3f; p.allowDolly = true; p.preferPairCentre = true;
                    p.screenPosition = new Vector2(0f, 0.02f);
                    p.damping = new Vector3(0.8f, 0.8f, 1.0f); p.aimLeadFraction = 0f; p.transitionSeconds = 0.8f;
                    p.uiVisible = false; p.shakeBudgetScale = 0.75f;
                    break;
                case CameraMode.StaggerFocus:
                    p.distance = 15.8f; p.zoomMin = 15.5f; p.zoomMax = 17f; p.targetWeight = 0.9f; p.allowDolly = true; p.preferPairCentre = true;
                    p.screenPosition = new Vector2(0f, 0.04f);
                    p.damping = new Vector3(0.25f, 0.25f, 0.35f); p.transitionSeconds = 0.35f;
                    break;
                case CameraMode.Death:
                    p.distance = 16f; p.damping = new Vector3(1.5f, 1.5f, 1.8f); p.aimLeadFraction = 0f;
                    p.transitionSeconds = 1.8f; p.uiVisible = false; p.shakeBudgetScale = 0f;
                    break;
                case CameraMode.Victory:
                    p.distance = 18.5f; p.targetWeight = 0.6f; p.allowDolly = true; p.preferPairCentre = true;
                    p.screenPosition = new Vector2(0f, 0.02f);
                    p.damping = new Vector3(1.0f, 1.0f, 1.2f); p.aimLeadFraction = 0f; p.transitionSeconds = 1.5f; p.shakeBudgetScale = 0f;
                    break;
                case CameraMode.PracticeReplay:
                    p.targetWeight = 0.35f; p.uiVisible = false;
                    p.rotationAllowanceDegrees = CombatOrbitAllowanceDegrees;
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

        /// <summary>
        /// Spec §11.1 ranges; used by the generator and the EditMode test. Mode-aware since Wave D: §11.1 constrains the
        /// ARENA camera, so the zoom-band ceiling and the orbit ceiling are the arena's for every mode except Hub, which
        /// is checked against the documented hub navigation band instead. Everything else — distance, FOV, aim lead,
        /// weights — is unchanged for every mode including Hub.
        /// </summary>
        public bool IsWithinSpec(out string problem)
        {
            bool hub = mode == CameraMode.Hub;
            float zoomCeiling = hub ? HubZoomCeilingMetres : 22f;
            if (distance < 15f || distance > 19f) { problem = mode + ": distance " + distance + " outside 15–19 m"; return false; }
            if (fieldOfView < 24f || fieldOfView > 32f) { problem = mode + ": FOV " + fieldOfView + " outside 24–32°"; return false; }
            if (aimLeadFraction < 0f || aimLeadFraction > 0.08f) { problem = mode + ": aim lead " + aimLeadFraction + " above 8% of width"; return false; }
            if (zoomMin > zoomMax || zoomMin < 14f || zoomMax > zoomCeiling) { problem = mode + ": zoom range " + zoomMin + "–" + zoomMax + " invalid (ceiling " + zoomCeiling + " m)"; return false; }
            if (freeOrbit && !hub) { problem = mode + ": freeOrbit is a hub navigation rule; a fight keeps the authored angle (O-D1)"; return false; }
            float orbitCeiling = freeOrbit ? 180f : CombatOrbitCeilingDegrees;
            if (rotationAllowanceDegrees < 0f || rotationAllowanceDegrees > orbitCeiling) { problem = mode + ": rotation allowance " + rotationAllowanceDegrees + " outside 0–" + orbitCeiling + "°"; return false; }
            if (recenterHoldSeconds < 0f || recenterSeconds < 0f) { problem = mode + ": recenter timings must be ≥ 0"; return false; }
            if (allowDolly && (distance < zoomMin || distance > zoomMax)) { problem = mode + ": distance " + distance + " outside its own zoom range " + zoomMin + "–" + zoomMax; return false; }
            if (targetWeight < 0f || playerWeight <= 0f) { problem = mode + ": group weights must be ≥ 0 (target) and > 0 (player)"; return false; }
            problem = null;
            return true;
        }

        /// <summary>The orbit rules this profile hands <see cref="CameraOrbitState"/>, with the player's autoRecenter setting folded in.</summary>
        public CameraOrbitTuning OrbitTuning(bool autoRecenter)
        {
            if (rotationAllowanceDegrees <= 0f) return CameraOrbitTuning.Locked;
            return new CameraOrbitTuning(rotationAllowanceDegrees, freeOrbit, recenterHoldSeconds, recenterSeconds, autoRecenter);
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
