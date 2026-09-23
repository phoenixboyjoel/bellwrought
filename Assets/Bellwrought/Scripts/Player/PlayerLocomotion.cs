// Bellwrought.Player - the authored locomotion contract (D-024f). Twelve directional clips were delivered by B4 and
// used by nothing: an 8-way walk set and four directional dodges. This file is the single place their names, their
// body-frame directions and their authored foot speeds live, so the Animator blend tree (PlayerPrefabGenerator),
// the runtime driver (PlayerAnimatorDriver) and the tests all read one table.
//
// Every number here is copied from delivered art metadata. Nothing is invented:
//   Art/Generated/Player/clips.json "locomotion" : walkSpeedMetresPerSecond 1.875, runSpeedMetresPerSecond 3.833,
//       walkMetersPerCycle 1.5, runMetersPerCycle 2.3, and the rule
//       "scale playback rate by (motor speed / speedMetresPerSecond of the clip) to avoid foot slide".
//   Docs/ASSET_MANIFEST.json assets[unfinished].clips[*] : per-clip "direction", "metersPerCycle" and
//       "speedMetresPerSecond" - the lateral and diagonal clips are NOT authored at the forward walk speed
//       (E/W 1.375 m/s, the diagonals 1.625 m/s, N/S 1.875 m/s), so a single walk figure would slide the feet on
//       every strafe. The per-clip figures are used.
//
// Compass convention, verified against the manifest rather than assumed. The rig authors facing Blender -Y
// (SHARED_CONTRACTS section 13, armature custom property pfs_forward="-Y") and the FBX axis conversion takes
// Blender (x,y,z) to Unity (-x, z, -y). walk_n direction [0,-1] (Blender -Y) is therefore Unity +Z = forward;
// walk_e direction [-1,0] (Blender -X) is Unity +X = the character's right; dodge_left direction [+1,0] is Unity -X.
// So: N = forward (+Z), E = right (+X), S = back (-Z), W = left (-X), all in the body frame.
using UnityEngine;

namespace Bellwrought.Player
{
    /// <summary>The eight authored walk directions, clockwise from forward in the body frame.</summary>
    public enum LocomotionDirection : byte { N = 0, NE = 1, E = 2, SE = 3, S = 4, SW = 5, W = 6, NW = 7 }

    public static class PlayerLocomotion
    {
        public const int DirectionCount = 8;

        // ---------------------------------------------------------------- Animator parameter names
        // Written by PlayerAnimatorDriver, declared by PlayerPrefabGenerator, mirrored by Presentation's AnimHashes.
        public const string ParamSpeed = "Speed";
        public const string ParamStrafeX = "StrafeX";
        public const string ParamStrafeY = "StrafeY";
        public const string ParamLocked = "Locked";
        public const string ParamLocomotionRate = "LocomotionRate";
        /// <summary>The Animator state that carries the locomotion blend tree (also the controller's default state).</summary>
        public const string LocomotionStateName = "Locomotion";

        // ---------------------------------------------------------------- authored foot speeds (m/s)
        /// <summary>walk_n / walk_s: 1.5 m per 48-tick cycle (clips.json locomotion.walkSpeedMetresPerSecond).</summary>
        public const float WalkForwardSpeed = 1.875f;
        /// <summary>walk_ne / walk_nw / walk_se / walk_sw: 1.3 m per cycle.</summary>
        public const float WalkDiagonalSpeed = 1.625f;
        /// <summary>walk_e / walk_w: 1.1 m per cycle.</summary>
        public const float WalkLateralSpeed = 1.375f;
        /// <summary>run_loop: 2.3 m per 36-tick cycle (clips.json locomotion.runSpeedMetresPerSecond).</summary>
        public const float RunSpeed = 3.833f;
        public const int WalkCycleTicks = 48;
        public const int RunCycleTicks = 36;
        /// <summary>The idle loop's authored length. It is not a gait, but it IS a blend-tree child, so it is here.</summary>
        public const int IdleCycleTicks = 120;

        /// <summary>
        /// J3/J1 (Wave J). Mecanim time-synchronises a blend tree's children by normalized time, so a tree holding a
        /// 120-tick idle, eight 48-tick walks and a 36-tick run has no single cadence: the blended cycle is pulled
        /// between the children's lengths, and <see cref="ReferenceFootSpeed"/> assumes it is constant. The tree is
        /// therefore built with a per-child timeScale that normalises every child to ONE cycle length, and that length
        /// is the WALK cycle — not a choice: the walk ring's sample radii are `authored speed / base speed`, and for a
        /// clip at its own sample to play at rate 1 without sliding, its cycle must stay its authored 48 ticks. Fixing
        /// the length anywhere else would move all nine sample radii.
        ///
        /// The run is the one moving clip whose length is not the walk's, so normalising it changes its EFFECTIVE foot
        /// speed: 2.3 m per 48 ticks instead of per 36. Its on-screen cadence is unchanged, because the playback rate
        /// divides by this same figure and 0.75 x 1.617 is the 1.213 it always played at; what changes is that the
        /// number the blend tree and the rate rule agree on is now the number the clip actually produces.
        /// </summary>
        public const float RunEffectiveSpeed = RunSpeed * RunCycleTicks / WalkCycleTicks;   // 2.875 m/s

        /// <summary>The per-child blend-tree timeScale that puts <paramref name="clipTicks"/> on the walk cycle.</summary>
        public static float CycleTimeScale(int clipTicks)
        {
            return clipTicks > 0 ? (float)clipTicks / WalkCycleTicks : 1f;
        }

        /// <summary>Foot speed of each walk clip, indexed by <see cref="LocomotionDirection"/>.</summary>
        public static readonly float[] WalkFootSpeeds =
        {
            WalkForwardSpeed, WalkDiagonalSpeed, WalkLateralSpeed, WalkDiagonalSpeed,
            WalkForwardSpeed, WalkDiagonalSpeed, WalkLateralSpeed, WalkDiagonalSpeed,
        };

        private const float Diag = 0.70710678f;

        /// <summary>Unit direction of each walk clip in the body frame, x = right, y = forward.</summary>
        public static readonly Vector2[] WalkAxes =
        {
            new Vector2(0f, 1f), new Vector2(Diag, Diag), new Vector2(1f, 0f), new Vector2(Diag, -Diag),
            new Vector2(0f, -1f), new Vector2(-Diag, -Diag), new Vector2(-1f, 0f), new Vector2(-Diag, Diag),
        };

        /// <summary>Clip names, indexed by <see cref="LocomotionDirection"/> (SHARED_CONTRACTS section 13 naming).</summary>
        public static readonly string[] WalkClips =
        {
            "unfinished_walk_n_loop", "unfinished_walk_ne_loop", "unfinished_walk_e_loop", "unfinished_walk_se_loop",
            "unfinished_walk_s_loop", "unfinished_walk_sw_loop", "unfinished_walk_w_loop", "unfinished_walk_nw_loop",
        };

        public const string IdleClip = "unfinished_idle_loop";
        public const string RunClip = "unfinished_run_loop";

        /// <summary>
        /// The two authored 18-tick turn-in-place clips. Delivered, imported, present as Animator states, and played by
        /// nothing until Wave F (F-4). Selection is <see cref="PlayerStateMachine.TurnInPlaceSign"/>: +1 turn_r, -1 turn_l.
        /// </summary>
        public const string TurnLeftClip = "unfinished_turn_l";
        public const string TurnRightClip = "unfinished_turn_r";
        /// <summary>Authored length of both turn clips, from Art/Generated/Player/clips.json.</summary>
        public const int TurnCycleTicks = 18;

        /// <summary>Clip for a pivot sign: +1 right, -1 left, 0 none.</summary>
        public static string TurnClip(int sign)
        {
            if (sign > 0) return TurnRightClip;
            return sign < 0 ? TurnLeftClip : null;
        }

        /// <summary>The four authored directional dodges (i-frames 10-23 on every one; the window is read from the definition, never the clip).</summary>
        public const string DodgeForwardClip = "unfinished_dodge_fwd";
        public const string DodgeRightClip = "unfinished_dodge_right";
        public const string DodgeBackClip = "unfinished_dodge_back";
        public const string DodgeLeftClip = "unfinished_dodge_left";

        /// <summary>
        /// An imported FBX take is named "&lt;take&gt;|&lt;clip&gt;" ("unfinished|unfinished_walk_e_loop"), so anything that
        /// compares an AnimationClip's name to the table above has to strip the take prefix first. Same rule as the
        /// canonical <c>WeaponDataGenerator.NormalizeClipName</c>, repeated here because that one is Editor-only.
        /// </summary>
        public static string ClipNameOf(string rawClipName)
        {
            if (string.IsNullOrEmpty(rawClipName)) return "";
            int bar = rawClipName.LastIndexOf('|');
            return bar >= 0 ? rawClipName.Substring(bar + 1) : rawClipName;
        }

        // ---------------------------------------------------------------- blend-tree geometry

        /// <summary>
        /// Where a walk clip sits in the (StrafeX, StrafeY) plane: its authored velocity divided by the motor's base
        /// speed, so the tree is a true velocity space and a parameter of magnitude 1 means "moving at base speed".
        /// </summary>
        public static Vector2 WalkSample(int direction, float baseMoveSpeed)
        {
            if (direction < 0 || direction >= DirectionCount || baseMoveSpeed <= 0f) return Vector2.zero;
            return WalkAxes[direction] * (WalkFootSpeeds[direction] / baseMoveSpeed);
        }

        /// <summary>
        /// The run clip's place in the same velocity space: straight ahead at the foot speed it actually produces once
        /// the tree has normalised it onto the walk cycle (<see cref="RunEffectiveSpeed"/>). Before Wave J this used
        /// the authored 3.833 m/s, which is the speed the clip has in isolation and not the one it has in the tree.
        /// </summary>
        public static Vector2 RunSample(float baseMoveSpeed)
        {
            if (baseMoveSpeed <= 0f) return Vector2.zero;
            return new Vector2(0f, RunEffectiveSpeed / baseMoveSpeed);
        }

        // ---------------------------------------------------------------- playback rate (the no-foot-slide rule)

        /// <summary>
        /// The foot speed of the walk ring in the direction of (<paramref name="strafeX"/>, <paramref name="strafeY"/>),
        /// interpolated by angle between the two authored clips that bracket it. Exact at the eight samples.
        /// </summary>
        public static float RingFootSpeed(float strafeX, float strafeY)
        {
            if (strafeX * strafeX + strafeY * strafeY < 1e-12f) return WalkForwardSpeed;
            float degrees = Mathf.Atan2(strafeX, strafeY) * Mathf.Rad2Deg;   // 0 = forward, +90 = right
            if (degrees < 0f) degrees += 360f;
            float octant = degrees / 45f;
            int lo = (int)octant;
            float t = octant - lo;
            lo %= DirectionCount;
            int hi = (lo + 1) % DirectionCount;
            return WalkFootSpeeds[lo] + (WalkFootSpeeds[hi] - WalkFootSpeeds[lo]) * t;
        }

        /// <summary>
        /// The foot speed the blended pose is actually producing, in m/s. Inside the walk ring the tree is blending the
        /// walk clip against the idle at the origin, which already scales the stride, so the reference tracks the motor
        /// exactly and the rate comes out 1. Outside the ring the forward hemisphere migrates onto the run sample.
        /// </summary>
        public static float ReferenceFootSpeed(float strafeX, float strafeY, float baseMoveSpeed)
        {
            if (baseMoveSpeed <= 0f) return WalkForwardSpeed;
            float m = Mathf.Sqrt(strafeX * strafeX + strafeY * strafeY);
            float ring = RingFootSpeed(strafeX, strafeY);
            float ringRatio = ring / baseMoveSpeed;
            // Wave J: the idle-to-walk branch is only true when the blended CADENCE is constant across that blend,
            // which is what the tree's per-child timeScale now guarantees (PlayerPrefabGenerator, J3's finding 2).
            // Before that the cadence stretched toward the 120-tick idle and this line returned a speed the feet were
            // not producing - a 1.75x slide at half stick, rising toward 2.5x near idle.
            if (m <= ringRatio) return m * baseMoveSpeed;                    // idle-to-walk blend: rate stays 1
            float runRatio = RunEffectiveSpeed / baseMoveSpeed;
            float forwardness = m > 1e-6f ? strafeY / m : 0f;                // 1 straight ahead, 0 at 90 degrees, 0 behind
            if (forwardness < 0f) forwardness = 0f;
            float t = runRatio > ringRatio ? (m - ringRatio) / (runRatio - ringRatio) : 1f;
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            t *= forwardness;
            return ring + (RunEffectiveSpeed - ring) * t;
        }

        /// <summary>
        /// clips.json locomotion rule, applied: playback rate = motor speed / the foot speed the clips are producing.
        /// Fed to the Animator as <see cref="ParamLocomotionRate"/>, which only the locomotion state consumes, so hit-stop
        /// and Frame Lab slow-motion (animator.speed = clock rate) still multiply on top of it.
        /// </summary>
        public static float PlaybackRate(float strafeX, float strafeY, float baseMoveSpeed)
        {
            if (baseMoveSpeed <= 0f) return 1f;
            float m = Mathf.Sqrt(strafeX * strafeX + strafeY * strafeY);
            if (m < 1e-4f) return 1f;
            float reference = ReferenceFootSpeed(strafeX, strafeY, baseMoveSpeed);
            if (reference < 1e-4f) return 1f;
            return m * baseMoveSpeed / reference;
        }

        // ---------------------------------------------------------------- directional dodge selection

        /// <summary>
        /// Which authored dodge clip a roll uses, from the travel direction measured against body facing
        /// (positive yaw is to the character's right). Quadrants: +/-45 forward, 45..135 right, 135..180 back,
        /// -45..-135 left. Selection only - the i-frame window, the travel distance and the tick length all come from
        /// the dodge definition, and the exporter zeroes the clips' Root XZ curves, so no clip can move the player.
        /// </summary>
        public static string DodgeClip(float relativeYawDegrees)
        {
            float d = relativeYawDegrees;
            d %= 360f;
            if (d > 180f) d -= 360f;
            else if (d <= -180f) d += 360f;
            float a = d < 0f ? -d : d;
            if (a <= 45f) return DodgeForwardClip;
            if (a >= 135f) return DodgeBackClip;
            return d > 0f ? DodgeRightClip : DodgeLeftClip;
        }

        /// <summary>True when a roll is more sideways than it is toward or away from <paramref name="relativeYawDegrees"/>.</summary>
        public static bool IsLateral(float relativeYawDegrees)
        {
            string clip = DodgeClip(relativeYawDegrees);
            return clip == DodgeLeftClip || clip == DodgeRightClip;
        }
    }
}
