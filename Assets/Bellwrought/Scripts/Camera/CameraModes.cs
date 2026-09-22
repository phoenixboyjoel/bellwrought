// Bellwrought.Camera — camera modes, their data profiles and the authority rules for changing them.
//
// WAVE E (D-024a). Every number in this file moved, because the camera changed identity. The shipped envelope was
// 15-19 m at FOV 24-32 with a fixed 42-48 / 48-56 degree arena angle and a yaw allowance of at most 15 degrees; that
// describes a 2.5D lens, and IsWithinSpec REJECTED every value a Dark Souls 3 camera needs. The envelope is rewritten
// rather than widened: it now expresses "a third-person orbit camera a few metres behind the player's shoulder", and it
// is still narrow enough to catch a typo — it rejects the old 17 m / 28 degree pose, a radius inside the player, an
// unclamped pitch and an upside-down pitch band. Validation is not weaker, it is about a different camera.
//
// The other structural change: a profile no longer describes a CinemachinePositionComposer. There is no screen position,
// no dead zone, no per-axis composer damping and no group weighting, because there is no composer and no target group in
// the pipeline any more (D-024b). What a profile describes now is a SPHERE: how far the camera stands from the player,
// how high the orbit centre is, how far the pitch may swing, how fast it eases home, and how much authority a lock
// target has over the yaw (D-024d).
using System;
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>Spec 11.2 modes, in the order listed there.</summary>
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
    /// One mode's orbit: radius, pivot, lens, pitch band, ease timings, lock authority and the presentation flags that
    /// survived the rewrite (collision, shake budget, blend length, UI visibility).
    /// </summary>
    [Serializable]
    public sealed class CameraModeProfile
    {
        // ---- the envelope. These are the numbers IsWithinSpec enforces, named so a rejection message can cite them.

        /// <summary>Closest a camera may orbit. Inside this the near plane starts eating the player's own body.</summary>
        public const float MinRadiusMetres = 2.5f;
        /// <summary>Furthest a COMBAT camera may orbit. Past this the fight stops reading as a soulslike and starts reading as the 2.5D lens this wave replaced.</summary>
        public const float MaxCombatRadiusMetres = 7.0f;
        /// <summary>The Unrung Cloister is a navigation space (14.2), not an arena: it keeps the player dolly (O-D1) and gets a little more reach.</summary>
        public const float MaxHubRadiusMetres = 8.0f;
        /// <summary>Widest a zoom band may reach in either direction.</summary>
        public const float MinBandMetres = 2.0f;
        public const float MaxBandMetres = 8.0f;
        /// <summary>Vertical FOV band. D-024a fixes roughly 55-60; the band leaves room on both sides and nothing more.</summary>
        public const float MinFieldOfView = 50f;
        public const float MaxFieldOfView = 65f;
        /// <summary>Orbit centre height above the player's feet. 1.55 m is the neck line of the 1.7 m player capsule.</summary>
        public const float MinPivotHeightMetres = 1.1f;
        public const float MaxPivotHeightMetres = 2.0f;
        /// <summary>How far UP the player may push the camera (negative pitch). Past this the camera is under the floor at any usable radius.</summary>
        public const float PitchFloorDegrees = -45f;
        /// <summary>How far DOWN. Past this it is a top-down camera, which is a different game.</summary>
        public const float PitchCeilingDegrees = 75f;
        /// <summary>A mode has to leave the player at least this much pitch swing, or the camera is fixed again by the back door.</summary>
        public const float MinPitchSpanDegrees = 20f;
        /// <summary>Soft aim lead, as a fraction of the radius. Deliberately tiny: DS3's camera does not lead.</summary>
        public const float MaxAimLeadFraction = 0.08f;
        /// <summary>
        /// WAVE G. Furthest the composition may step the camera sideways, metres. 1.5 m at a 4.3 m arm is 19 degrees
        /// off the orbit axis and puts the player's body centre 15.5% of the frame width off centre; past that the
        /// player is against the frame edge and the camera has stopped looking where it is pointed.
        /// </summary>
        public const float MaxShoulderMetres = 1.5f;
        /// <summary>WAVE G. Furthest the composition may raise the camera off the orbit sphere, metres. The orbit PITCH is the right lever; this is trim.</summary>
        public const float MaxCompositionRaiseMetres = 0.5f;

        public CameraMode mode;

        [Tooltip("Orbit radius: metres from the pivot to the camera, before collision (2.5-7 combat, 8 hub).")]
        public float distance = 4f;
        [Tooltip("Near end of the player's dolly band, metres. Only a mode with allowZoom lets the player reach it.")]
        public float zoomMin = 4f;
        public float zoomMax = 4f;
        [Tooltip("Vertical field of view in degrees (50-65).")] public float fieldOfView = 58f;
        [Tooltip("Metres from the player's render root (feet) to the orbit centre.")] public float pivotHeightMetres = 1.55f;
        [Tooltip("Metres the aim point sits above the orbit centre; drops the player into the lower middle of the frame.")] public float lookHeightOffsetMetres = 0.2f;
        [Tooltip("Metres of clearance the camera keeps above the player's foot plane when the pitch would put it underground.")] public float groundClearanceMetres = 0.4f;
        [Tooltip("Pitch the camera eases back to. Positive looks DOWN.")] public float restPitchDegrees = 10f;
        [Tooltip("How far the player may look UP, degrees (negative).")] public float pitchMinDegrees = -20f;
        [Tooltip("How far the player may look DOWN, degrees.")] public float pitchMaxDegrees = 58f;
        [Tooltip("Time constant, seconds, with which the orbit pivot follows the player's render root.")] public float followSeconds = 0.07f;
        [Tooltip("Soft aim lead: the pivot is pushed this fraction of the radius along the player's facing. 0 = none.")] public float aimLeadFraction = 0.04f;
        [Tooltip("How much authority a lock target has over the camera yaw: 0 free, 1 the yaw IS the bearing to the target (hard lock).")] public float lockYawWeight = 0f;
        [Tooltip("Time constant, seconds, with which a hard lock follows a moving target.")] public float lockTrackSeconds = 0.12f;
        [Tooltip("Ceiling on how fast a hard lock may turn the camera, degrees/second. 0 = uncapped (an acquisition then cuts at up to 1400 deg/s and drags the movement stick with it).")] public float lockMaxTurnDegreesPerSecond = 540f;
        [Tooltip("Where a hard lock aims between the player (0) and the target's lock point (1).")] public float lockMidBias = 0.55f;
        [Tooltip("Metres the lock aim may sit ahead of the player, whatever lockMidBias asks for. Caps the long-lock case that pushes the player's feet into the bottom HUD band. 0 = no cap, which is what the cinematic modes want.")] public float lockAimMaxAheadMetres = 0f;
        [Tooltip("WAVE G: metres the PLAYER's body is pushed to the RIGHT of frame (the camera steps to its own left). Pure translation, so the movement frame never moves. D-025 put the HUD cluster bottom-LEFT, which is why the player goes right.")] public float shoulderMetres = 0f;
        [Tooltip("WAVE G: metres the camera is raised off the orbit sphere without rotating. Trim only; the orbit pitch is the lever that separates the actors vertically.")] public float compositionRaiseMetres = 0f;
        [Tooltip("Does the player drive this camera at all? False in the cinematic modes.")] public bool playerControlled = true;
        [Tooltip("May the player dolly inside [zoomMin, zoomMax]? DS3 has no combat zoom; the hub keeps it (O-D1).")] public bool allowZoom = false;
        [Tooltip("Run the deoccluder against the CameraCollision layer.")] public bool collision = true;
        [Tooltip("Multiplier on the impulse budget while this mode is live (0 disables shake).")] public float shakeBudgetScale = 1f;
        [Tooltip("Blend length into this mode, seconds.")] public float transitionSeconds = 0.5f;
        public bool uiVisible = true;
        [Tooltip("Seconds the camera is held where the player left it before the auto-recentre ease begins.")] public float recenterHoldSeconds = 1.2f;
        [Tooltip("Time constant of the ease back behind the player, seconds. 0 snaps.")] public float recenterSeconds = 0.6f;
        [Tooltip("Does this mode drift back behind the player on its own? O-D1: a fight does, the cloister does not — there the camera is a navigation tool and stays where it was put.")] public bool autoRecenter = true;

        public CameraModeProfile Clone()
        {
            return (CameraModeProfile)MemberwiseClone();
        }

        /// <summary>D-024a starting values for every mode. Every one of these is a starting value, not a measurement.</summary>
        public static CameraModeProfile Default(CameraMode mode)
        {
            CameraModeProfile p = new CameraModeProfile { mode = mode };
            switch (mode)
            {
                case CameraMode.Hub:
                    // The cloister is walked, not fought in, so it keeps the dolly O-D1 gave it and a slightly longer
                    // default arm — the Warden Doors sit on a 13.2 m ring and the player needs to see one coming.
                    p.distance = 4.5f; p.zoomMin = 3f; p.zoomMax = 6.5f; p.allowZoom = true;
                    p.fieldOfView = 60f;
                    p.restPitchDegrees = 12f; p.pitchMinDegrees = -15f; p.pitchMaxDegrees = 55f;
                    p.followSeconds = 0.1f; p.aimLeadFraction = 0.03f;
                    p.recenterHoldSeconds = 1.6f; p.recenterSeconds = 0.7f; p.autoRecenter = false;
                    p.transitionSeconds = 0.8f; p.shakeBudgetScale = 0.5f;
                    break;
                case CameraMode.ArenaIntro:
                    p.distance = 5.5f; p.zoomMin = 5.5f; p.zoomMax = 5.5f;
                    p.fieldOfView = 55f; p.lookHeightOffsetMetres = 0.3f;
                    p.restPitchDegrees = 8f; p.pitchMinDegrees = -10f; p.pitchMaxDegrees = 45f;
                    p.playerControlled = false; p.followSeconds = 0.25f; p.aimLeadFraction = 0f;
                    p.lockYawWeight = 1f; p.lockTrackSeconds = 0.5f; p.lockMidBias = 0.65f;
                    p.transitionSeconds = 1.2f; p.uiVisible = false; p.shakeBudgetScale = 0.5f;
                    break;
                case CameraMode.FreeCombat:
                    // The shipped pose. 4.0 m / FOV 58 / pitch 10 puts the camera 2.25 m off the floor looking slightly
                    // down at a 1.75 m player who fills a little under half the frame height.
                    break;
                case CameraMode.SoftLockCombat:
                    // Soft lock is an ASSIST, never a fight with the stick: the bearing only wins once the player has
                    // stopped pushing and the auto-recentre has started.
                    //
                    // WAVE G. The weight is now a RATE, not a blend of two homes (CameraOrbitTuning.LockYawWeight).
                    // 0.35 used to mean "rest 35% of the way from the player's facing to the bearing", which — because
                    // the player's unlocked facing IS the camera yaw plus the stick angle — had its equilibrium at
                    // bearing + 1.857 theta and parked a held 45-degree diagonal 83.6 degrees off the boss, outside the
                    // frame. It now means "return to the bearing at 0.35 of the recentre rate", i.e. a 1.71 s time
                    // constant onto the boss and an equilibrium ON the boss. This is the mode the player is in for most
                    // of a fight, because it is the default the moment a boss registers, so it is the one that decides
                    // whether they can see what is hitting them.
                    p.lockYawWeight = 0.35f; p.aimLeadFraction = 0.03f;
                    break;
                case CameraMode.HardLockCombat:
                    // D-024d. The yaw IS the bearing to the target; the player's orbit input is ignored (the stick is
                    // the target switch while locked). A little more arm, because the frame now has to hold two actors.
                    //
                    // WAVE G, defect 4 — THE COMPOSITION. Wave E's lock put the camera, the player and the target
                    // collinear in plan and added no lateral term, so BOTH actors projected to x = 0 at every range and
                    // the player's head (48-55% of frame height) sat exactly on the target's chest (48-50%). Measured
                    // at 3.0-3.9% of screen width apart while circling: one silhouette, not two. Three numbers fix it
                    // and each buys a different axis:
                    //   * shoulderMetres 1.3  — the HORIZONTAL. A pure camera translation, so the planar yaw (and the
                    //     movement stick) is untouched; the player's body centre moves to 65.5% of the frame width and
                    //     the target, being further away, moves only half as far. Right, not left, because D-025 put
                    //     the bottom HUD cluster at bottom-LEFT.
                    //   * restPitch 16 (was 10) — the VERTICAL. Raising the camera by PITCH rather than by translation
                    //     climbs the orbit sphere AND tilts down, so the near player drops in frame while the far
                    //     target does not and the player's feet stay in shot. A raise by translation loses the feet
                    //     (measured: 96.9% of frame height at a 0.7 m lift) and separates the actors by less.
                    //   * lockAimMaxAheadMetres 2.5 — the LONG LOCK. 0.55 of the way to a 14 m target is 7 m ahead,
                    //     which pitched the frame down onto empty floor; capping it lifts the target into the upper
                    //     half at range (41% of frame height at 12 m, was 48%) and takes the player's feet back out of
                    //     the bottom HUD band (23 rows in, was 60).
                    p.distance = 4.3f; p.zoomMin = 4.3f; p.zoomMax = 4.3f;
                    p.lookHeightOffsetMetres = 0.25f;
                    p.restPitchDegrees = 16f;
                    p.lockYawWeight = 1f; p.lockTrackSeconds = 0.12f; p.lockMidBias = 0.55f;
                    p.lockAimMaxAheadMetres = 2.5f; p.lockMaxTurnDegreesPerSecond = 540f;
                    p.shoulderMetres = 1.3f;
                    p.followSeconds = 0.06f; p.aimLeadFraction = 0f;
                    p.recenterHoldSeconds = 0.3f; p.recenterSeconds = 0.3f;
                    p.transitionSeconds = 0.3f;
                    break;
                case CameraMode.BossTransition:
                    p.distance = 5.5f; p.zoomMin = 5.5f; p.zoomMax = 5.5f;
                    p.fieldOfView = 55f; p.lookHeightOffsetMetres = 0.35f;
                    p.restPitchDegrees = 8f; p.pitchMinDegrees = -10f; p.pitchMaxDegrees = 45f;
                    p.playerControlled = false; p.followSeconds = 0.25f; p.aimLeadFraction = 0f;
                    p.lockYawWeight = 1f; p.lockTrackSeconds = 0.45f; p.lockMidBias = 0.7f;
                    p.transitionSeconds = 0.8f; p.uiVisible = false; p.shakeBudgetScale = 0.75f;
                    break;
                case CameraMode.StaggerFocus:
                    p.distance = 3.4f; p.zoomMin = 3.4f; p.zoomMax = 3.4f;
                    p.fieldOfView = 55f; p.lookHeightOffsetMetres = 0.25f;
                    p.restPitchDegrees = 8f; p.pitchMinDegrees = -15f; p.pitchMaxDegrees = 50f;
                    p.playerControlled = false; p.followSeconds = 0.05f; p.aimLeadFraction = 0f;
                    p.lockYawWeight = 1f; p.lockTrackSeconds = 0.1f; p.lockMidBias = 0.65f;
                    p.transitionSeconds = 0.3f;
                    break;
                case CameraMode.Death:
                    // The one mode that genuinely wants to look down: the player is on the floor.
                    p.distance = 3.2f; p.zoomMin = 3.2f; p.zoomMax = 3.2f;
                    p.fieldOfView = 55f; p.pivotHeightMetres = 1.2f; p.lookHeightOffsetMetres = 0f;
                    p.restPitchDegrees = 28f; p.pitchMinDegrees = 0f; p.pitchMaxDegrees = 60f;
                    p.playerControlled = false; p.followSeconds = 0.35f; p.aimLeadFraction = 0f;
                    p.transitionSeconds = 1.8f; p.uiVisible = false; p.shakeBudgetScale = 0f;
                    break;
                case CameraMode.Victory:
                    p.distance = 5f; p.zoomMin = 5f; p.zoomMax = 5f;
                    p.fieldOfView = 55f; p.lookHeightOffsetMetres = 0.25f;
                    p.restPitchDegrees = 10f; p.pitchMinDegrees = -10f; p.pitchMaxDegrees = 45f;
                    p.playerControlled = false; p.followSeconds = 0.3f; p.aimLeadFraction = 0f;
                    p.lockYawWeight = 0.5f; p.lockTrackSeconds = 0.6f;
                    p.transitionSeconds = 1.5f; p.shakeBudgetScale = 0f;
                    break;
                case CameraMode.PracticeReplay:
                    p.lockYawWeight = 0.35f; p.aimLeadFraction = 0.03f; p.uiVisible = false;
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
        /// The D-024a envelope, enforced. Used by the rig generator (which refuses to save a prefab that fails) and by
        /// the EditMode suite (which proves the envelope still rejects the camera this wave replaced).
        /// </summary>
        public bool IsWithinSpec(out string problem)
        {
            bool hub = mode == CameraMode.Hub;
            float maxRadius = hub ? MaxHubRadiusMetres : MaxCombatRadiusMetres;

            if (!(distance >= MinRadiusMetres) || distance > maxRadius)
            { problem = mode + ": orbit radius " + distance + " outside " + MinRadiusMetres + "-" + maxRadius + " m"; return false; }

            if (fieldOfView < MinFieldOfView || fieldOfView > MaxFieldOfView)
            { problem = mode + ": FOV " + fieldOfView + " outside " + MinFieldOfView + "-" + MaxFieldOfView + " degrees"; return false; }

            if (pivotHeightMetres < MinPivotHeightMetres || pivotHeightMetres > MaxPivotHeightMetres)
            { problem = mode + ": pivot height " + pivotHeightMetres + " outside " + MinPivotHeightMetres + "-" + MaxPivotHeightMetres + " m"; return false; }

            if (lookHeightOffsetMetres < 0f || lookHeightOffsetMetres > 0.6f)
            { problem = mode + ": look height offset " + lookHeightOffsetMetres + " outside 0-0.6 m"; return false; }

            if (groundClearanceMetres < 0.15f || groundClearanceMetres > 1f)
            { problem = mode + ": ground clearance " + groundClearanceMetres + " outside 0.15-1 m"; return false; }

            if (pitchMinDegrees < PitchFloorDegrees || pitchMinDegrees > 0f)
            { problem = mode + ": pitch minimum " + pitchMinDegrees + " outside " + PitchFloorDegrees + "-0 degrees (negative looks up)"; return false; }

            if (pitchMaxDegrees > PitchCeilingDegrees || pitchMaxDegrees < 20f)
            { problem = mode + ": pitch maximum " + pitchMaxDegrees + " outside 20-" + PitchCeilingDegrees + " degrees"; return false; }

            if (pitchMaxDegrees - pitchMinDegrees < MinPitchSpanDegrees)
            { problem = mode + ": pitch band " + pitchMinDegrees + ".." + pitchMaxDegrees + " spans less than " + MinPitchSpanDegrees + " degrees; a camera the player cannot tilt is the camera this wave replaced"; return false; }

            if (restPitchDegrees < pitchMinDegrees || restPitchDegrees > pitchMaxDegrees)
            { problem = mode + ": rest pitch " + restPitchDegrees + " outside its own band " + pitchMinDegrees + ".." + pitchMaxDegrees; return false; }

            if (zoomMin > zoomMax || zoomMin < MinBandMetres || zoomMax > MaxBandMetres)
            { problem = mode + ": zoom band " + zoomMin + "-" + zoomMax + " invalid (" + MinBandMetres + "-" + MaxBandMetres + " m)"; return false; }

            if (allowZoom && (distance < zoomMin || distance > zoomMax))
            { problem = mode + ": radius " + distance + " outside its own zoom band " + zoomMin + "-" + zoomMax; return false; }

            if (allowZoom && !hub)
            { problem = mode + ": allowZoom is a hub navigation rule (O-D1); a fight keeps the authored radius"; return false; }

            if (aimLeadFraction < 0f || aimLeadFraction > MaxAimLeadFraction)
            { problem = mode + ": aim lead " + aimLeadFraction + " above " + MaxAimLeadFraction + " of the radius"; return false; }

            if (lockYawWeight < 0f || lockYawWeight > 1f)
            { problem = mode + ": lock yaw weight " + lockYawWeight + " outside 0-1"; return false; }

            if (lockMidBias < 0f || lockMidBias > 1f)
            { problem = mode + ": lock mid bias " + lockMidBias + " outside 0-1"; return false; }

            if (lockAimMaxAheadMetres < 0f || lockAimMaxAheadMetres > MaxCombatRadiusMetres)
            { problem = mode + ": lock aim cap " + lockAimMaxAheadMetres + " outside 0-" + MaxCombatRadiusMetres + " m (0 = uncapped)"; return false; }

            if (lockMaxTurnDegreesPerSecond < 0f || (lockMaxTurnDegreesPerSecond > 0f && lockMaxTurnDegreesPerSecond < 90f))
            { problem = mode + ": lock turn ceiling " + lockMaxTurnDegreesPerSecond + " is neither 0 (uncapped) nor at least 90 deg/s; below that a lock cannot follow a boss that circles"; return false; }

            if (Mathf.Abs(shoulderMetres) > MaxShoulderMetres)
            { problem = mode + ": shoulder " + shoulderMetres + " beyond +/-" + MaxShoulderMetres + " m; the player would be against the frame edge"; return false; }

            if (Mathf.Abs(shoulderMetres) > 1e-4f && lockYawWeight < 0.999f)
            { problem = mode + ": a shoulder offset only composes a frame whose yaw is the bearing to something; an unlocked camera with a lateral offset is just a camera pointed off to one side"; return false; }

            if (compositionRaiseMetres < 0f || compositionRaiseMetres > MaxCompositionRaiseMetres)
            { problem = mode + ": composition raise " + compositionRaiseMetres + " outside 0-" + MaxCompositionRaiseMetres + " m"; return false; }

            if (allowZoom && autoRecenter)
            { problem = mode + ": a mode that lets the player dolly must not drift back on its own; the dolly would be undone every time they stopped moving (O-D1)"; return false; }

            if (followSeconds < 0f || lockTrackSeconds < 0f || recenterHoldSeconds < 0f || recenterSeconds < 0f)
            { problem = mode + ": damping and recentre timings must be at least 0"; return false; }

            if (playerControlled && CameraModeRules.IsCombat(mode) && !collision)
            { problem = mode + ": a combat camera 4 m from the player without collision walks through the arena wall"; return false; }

            problem = null;
            return true;
        }

        /// <summary>The orbit rules this profile hands <see cref="CameraOrbitState"/>, with the player's autoRecenter setting folded in.</summary>
        public CameraOrbitTuning OrbitTuning(bool playerAutoRecenter)
        {
            return OrbitTuning(playerAutoRecenter, 1f);
        }

        /// <summary>
        /// As above, with <c>SettingsData.camera.softLockStrength</c> folded into the soft-lock assist rate.
        /// <para>
        /// That setting had exactly one consumer before Wave G and it was a boolean test, <c>softLockStrength &gt; 0</c>,
        /// which chose the MODE. A 0-1 slider that only ever reads as on/off is a slider that lies, and now that the
        /// weight is a rate rather than a blend there is something honest for it to scale. A hard lock is deliberately
        /// not scaled: it is not an assist.
        /// </para>
        /// </summary>
        public CameraOrbitTuning OrbitTuning(bool playerAutoRecenter, float softLockStrength)
        {
            float weight = lockYawWeight;
            if (weight > 0f && weight < 0.999f) weight *= Mathf.Clamp01(softLockStrength);
            return new CameraOrbitTuning(pitchMinDegrees, pitchMaxDegrees, restPitchDegrees, playerControlled, allowZoom,
                                         recenterHoldSeconds, recenterSeconds, autoRecenter && playerAutoRecenter,
                                         weight, lockTrackSeconds, lockMaxTurnDegreesPerSecond);
        }

        /// <summary>Camera height above the player's foot plane at a given pitch, metres. The number E5 sizes walls and sky against.</summary>
        public float CameraHeightAt(float pitchDegrees)
        {
            float h = pivotHeightMetres + distance * Mathf.Sin(pitchDegrees * Mathf.Deg2Rad);
            return Mathf.Max(groundClearanceMetres, h);
        }
    }

    /// <summary>
    /// Authority over mode changes (SHARED_CONTRACTS 2/7: the camera-mode service is the only writer). Higher priority
    /// wins; sticky modes (intro, transition, stagger) are left only by their own release or a higher request; Death and
    /// Victory are terminal until an explicit Reset. Unchanged by Wave E: the mode GRAPH was never about the lens.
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

        /// <summary>The combat mode implied by lock state and the soft-lock setting (spec 11.2).</summary>
        public static CameraMode CombatModeFor(bool hardLocked, bool softLockActive)
        {
            if (hardLocked) return CameraMode.HardLockCombat;
            return softLockActive ? CameraMode.SoftLockCombat : CameraMode.FreeCombat;
        }
    }
}
