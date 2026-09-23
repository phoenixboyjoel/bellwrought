// Bellwrought.Tests.EditMode.Player - the authored locomotion contract (D-024f). Twelve directional clips were
// delivered in Wave B and referenced by nothing; these tests make the table in PlayerLocomotion answerable to the art
// that actually shipped, so a re-export that renames a clip, re-times a cycle or changes a foot speed fails here
// instead of quietly sliding the feet.
using System.Globalization;
using System.IO;
using Bellwrought.Player;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("F1")]
    [Category("Content")]
    public sealed class PlayerLocomotionTests
    {
        private const float BaseMoveSpeed = 4.65f;   // BALANCE section 1; asserted against the compiled data below

        [Test]
        public void EM_Locomotion_BaseMoveSpeedUsedHereIsTheOneTheMotorUses()
        {
            Assert.AreEqual(BaseMoveSpeed, Bellwrought.Tests.Combat.Support.CombatHarness.SharedCatalog.Player.BaseMoveSpeed, 1e-3f,
                "these expectations are arithmetic on the baseline speed; if BALANCE moves, they must be re-derived, not nudged");
        }

        private static string ProjectRoot
        {
            get { return Directory.GetParent(Application.dataPath).FullName; }
        }

        private static string ManifestPath
        {
            get { return Path.Combine(ProjectRoot, Path.Combine("Docs", "ASSET_MANIFEST.json")); }
        }

        private static string ClipsJsonPath
        {
            get { return Path.Combine(Application.dataPath, "Bellwrought/Art/Generated/Player/clips.json".Replace('/', Path.DirectorySeparatorChar)); }
        }

        /// <summary>
        /// Pulls one numeric or array field out of the clip object named <paramref name="clip"/> in ASSET_MANIFEST.json.
        /// The manifest is pretty-printed with sorted keys, so "clip" always precedes the fields read here and the next
        /// "clip": bounds the object.
        /// </summary>
        private static string FieldOf(string manifest, string clip, string field)
        {
            int at = manifest.IndexOf("\"clip\": \"" + clip + "\"", System.StringComparison.Ordinal);
            if (at < 0) return null;
            int end = manifest.IndexOf("\"clip\": \"", at + 8, System.StringComparison.Ordinal);
            if (end < 0) end = manifest.Length;
            int f = manifest.IndexOf("\"" + field + "\":", at, System.StringComparison.Ordinal);
            if (f < 0 || f > end) return null;
            f += field.Length + 3;
            int stop = manifest.IndexOfAny(new[] { ',', '\n' }, f);
            int bracket = manifest.IndexOf(']', f);
            if (manifest.Substring(f).TrimStart().StartsWith("[", System.StringComparison.Ordinal) && bracket > 0 && bracket < end)
                return manifest.Substring(f, bracket - f + 1);
            if (stop < 0 || stop > end) stop = end;
            return manifest.Substring(f, stop - f).Trim();
        }

        private static float Number(string raw)
        {
            return float.Parse(raw.Trim().Trim(',', ' '), CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The manifest records a clip's travel direction in Blender axes (the rig authors facing -Y). The FBX axis
        /// conversion takes Blender (x, y) to Unity (-x, -y) in the ground plane, which is how N becomes forward and
        /// E becomes the character's right.
        /// </summary>
        private static Vector2 BlenderDirectionToBodyAxis(string rawArray)
        {
            string inner = rawArray.Trim().Trim('[', ']');
            string[] parts = inner.Split(',');
            Assert.GreaterOrEqual(parts.Length, 2, "a direction is a 2-vector, got '" + rawArray + "'");
            return new Vector2(-Number(parts[0]), -Number(parts[1]));
        }

        [Test]
        public void EM_Locomotion_FootSpeedsAndDirectionsMatchTheDeliveredArt()
        {
            if (!File.Exists(ManifestPath)) Assert.Ignore(ManifestPath + " is absent");
            string manifest = File.ReadAllText(ManifestPath);

            for (int i = 0; i < PlayerLocomotion.DirectionCount; i++)
            {
                string clip = PlayerLocomotion.WalkClips[i];
                string speed = FieldOf(manifest, clip, "speedMetresPerSecond");
                string direction = FieldOf(manifest, clip, "direction");
                Assert.IsNotNull(speed, clip + " is not in ASSET_MANIFEST.json (the 8-way walk set must ship)");
                Assert.IsNotNull(direction, clip + " has no authored direction");
                Assert.AreEqual(PlayerLocomotion.WalkFootSpeeds[i], Number(speed), 1e-3f,
                    clip + ": the blend tree scales playback against this foot speed; art and table must agree");
                Vector2 authored = BlenderDirectionToBodyAxis(direction);
                Assert.AreEqual(PlayerLocomotion.WalkAxes[i].x, authored.x, 1e-2f, clip + ": body-frame right component");
                Assert.AreEqual(PlayerLocomotion.WalkAxes[i].y, authored.y, 1e-2f, clip + ": body-frame forward component");
            }

            string run = FieldOf(manifest, PlayerLocomotion.RunClip, "speedMetresPerSecond");
            Assert.IsNotNull(run, PlayerLocomotion.RunClip + " is not in ASSET_MANIFEST.json");
            Assert.AreEqual(PlayerLocomotion.RunSpeed, Number(run), 1e-3f, "run_loop foot speed");
        }

        [Test]
        public void EM_Locomotion_TwelveDirectionalClipsAreDelivered()
        {
            if (!File.Exists(ClipsJsonPath)) Assert.Ignore(ClipsJsonPath + " is absent");
            string clips = File.ReadAllText(ClipsJsonPath);
            for (int i = 0; i < PlayerLocomotion.DirectionCount; i++)
                StringAssert.Contains("\"" + PlayerLocomotion.WalkClips[i] + "\"", clips, "walk clip missing from clips.json");
            string[] dodges = { PlayerLocomotion.DodgeForwardClip, PlayerLocomotion.DodgeBackClip, PlayerLocomotion.DodgeLeftClip, PlayerLocomotion.DodgeRightClip };
            for (int i = 0; i < dodges.Length; i++)
                StringAssert.Contains("\"" + dodges[i] + "\"", clips, "dodge clip missing from clips.json");
            StringAssert.Contains("\"" + PlayerLocomotion.RunClip + "\"", clips);
            StringAssert.Contains("\"" + PlayerLocomotion.IdleClip + "\"", clips);
        }

        [Test]
        public void EM_Locomotion_BlendSamplesAreTheAuthoredVelocityInBaseSpeedUnits()
        {
            for (int i = 0; i < PlayerLocomotion.DirectionCount; i++)
            {
                Vector2 sample = PlayerLocomotion.WalkSample(i, BaseMoveSpeed);
                Assert.AreEqual(PlayerLocomotion.WalkFootSpeeds[i] / BaseMoveSpeed, sample.magnitude, 1e-4f,
                    PlayerLocomotion.WalkClips[i] + " must sit at its own foot speed, not a shared walk figure");
                float dot = Vector2.Dot(sample.normalized, PlayerLocomotion.WalkAxes[i]);
                Assert.AreEqual(1f, dot, 1e-3f, PlayerLocomotion.WalkClips[i] + " must sit along its authored direction");
            }
            // Wave J: the run's sample is its EFFECTIVE foot speed - 2.3 m over the walk's 48-tick cycle, not over
            // its own 36 - because the blend tree normalises every child onto one cycle length (PlayerPrefabGenerator
            // .NormaliseCycleLengths). Its authored speed is still 3.833; what the tree produces is 2.875, and the
            // sample has to be the one the tree produces or the rate rule is correcting against a fiction.
            Assert.AreEqual(PlayerLocomotion.RunEffectiveSpeed / BaseMoveSpeed, PlayerLocomotion.RunSample(BaseMoveSpeed).y, 1e-4f);
            Assert.AreEqual(0f, PlayerLocomotion.RunSample(BaseMoveSpeed).x, 1e-6f, "the run clip goes straight ahead");
            Assert.AreEqual(PlayerLocomotion.RunSpeed * PlayerLocomotion.RunCycleTicks / PlayerLocomotion.WalkCycleTicks,
                PlayerLocomotion.RunEffectiveSpeed, 1e-4f, "the effective speed is derived from the two authored lengths, never typed");
            Assert.AreEqual(1f, PlayerLocomotion.CycleTimeScale(PlayerLocomotion.WalkCycleTicks), 1e-6f,
                "the walk cycle is the tree's cycle, so a walk child is never rescaled and the ring's nine radii never move");
        }

        [Test]
        public void EM_Locomotion_RateIsOneInsideTheWalkRing()
        {
            // Below the walk ring the tree blends the walk clip against the idle at the origin, which already shortens
            // the stride, so the rule asks for no extra scaling at all.
            Assert.AreEqual(1f, PlayerLocomotion.PlaybackRate(0f, 0.2f, BaseMoveSpeed), 1e-4f);
            Assert.AreEqual(1f, PlayerLocomotion.PlaybackRate(0.1f, 0f, BaseMoveSpeed), 1e-4f);
            Assert.AreEqual(1f, PlayerLocomotion.PlaybackRate(0f, 0f, BaseMoveSpeed), 1e-4f, "standing still never divides by zero");
            // Exactly on the ring the two branches must agree.
            float ring = PlayerLocomotion.WalkForwardSpeed / BaseMoveSpeed;
            Assert.AreEqual(1f, PlayerLocomotion.PlaybackRate(0f, ring, BaseMoveSpeed), 1e-3f);
        }

        [Test]
        public void EM_Locomotion_RateAtFullSpeedIsTheClipsJsonRule()
        {
            // clips.json: "scale playback rate by (motor speed / speedMetresPerSecond of the clip)".
            float forward = PlayerLocomotion.PlaybackRate(0f, 1f, BaseMoveSpeed);
            Assert.AreEqual(BaseMoveSpeed / PlayerLocomotion.RunEffectiveSpeed, forward, 1e-3f,
                "running straight ahead at base speed is the run clip's rule against the speed the TREE produces: 4.65 / 2.875");
            // and the run's cadence ON SCREEN is unchanged by Wave J, which is the check that the timeScale and the
            // rate are two halves of one correction rather than two opinions: 0.75 x 1.617 = 1.213 = 4.65 / 3.833.
            Assert.AreEqual(BaseMoveSpeed / PlayerLocomotion.RunSpeed,
                forward * PlayerLocomotion.CycleTimeScale(PlayerLocomotion.RunCycleTicks), 1e-3f,
                "normalising the run onto the walk cycle must not change the speed the run clip plays at");

            float lateral = PlayerLocomotion.PlaybackRate(1f, 0f, BaseMoveSpeed);
            Assert.AreEqual(BaseMoveSpeed / PlayerLocomotion.WalkLateralSpeed, lateral, 1e-3f,
                "a full-speed locked strafe is the lateral walk clip's rule: 4.65 / 1.375");
            // Recorded, not tuned (R-031/R-032 discipline): no lateral *run* was authored and the motor moves at one
            // speed in every direction, so the honest no-foot-slide figure for a full-speed strafe is over 3x.
            Assert.Greater(lateral, 3f, "the lateral cadence cost of a 4.65 m/s omnidirectional motor is real, not a bug in the rule");

            float back = PlayerLocomotion.PlaybackRate(0f, -1f, BaseMoveSpeed);
            Assert.AreEqual(BaseMoveSpeed / PlayerLocomotion.WalkForwardSpeed, back, 1e-3f,
                "backpedalling never reaches the run clip: walk_s only");
        }

        [Test]
        public void EM_Locomotion_RingFootSpeedIsExactAtEveryAuthoredSample()
        {
            for (int i = 0; i < PlayerLocomotion.DirectionCount; i++)
            {
                Vector2 axis = PlayerLocomotion.WalkAxes[i];
                Assert.AreEqual(PlayerLocomotion.WalkFootSpeeds[i], PlayerLocomotion.RingFootSpeed(axis.x, axis.y), 1e-3f,
                    "ring foot speed at " + PlayerLocomotion.WalkClips[i]);
            }
            // and between two samples it is between the two authored values, never outside them
            float between = PlayerLocomotion.RingFootSpeed(Mathf.Sin(22.5f * Mathf.Deg2Rad), Mathf.Cos(22.5f * Mathf.Deg2Rad));
            Assert.Greater(between, PlayerLocomotion.WalkDiagonalSpeed - 1e-3f);
            Assert.Less(between, PlayerLocomotion.WalkForwardSpeed + 1e-3f);
        }

        [Test]
        public void EM_Locomotion_DodgeClipFollowsTravelRelativeToFacing()
        {
            Assert.AreEqual(PlayerLocomotion.DodgeForwardClip, PlayerLocomotion.DodgeClip(0f));
            Assert.AreEqual(PlayerLocomotion.DodgeForwardClip, PlayerLocomotion.DodgeClip(44f));
            Assert.AreEqual(PlayerLocomotion.DodgeForwardClip, PlayerLocomotion.DodgeClip(-44f));
            Assert.AreEqual(PlayerLocomotion.DodgeRightClip, PlayerLocomotion.DodgeClip(90f));
            Assert.AreEqual(PlayerLocomotion.DodgeLeftClip, PlayerLocomotion.DodgeClip(-90f));
            Assert.AreEqual(PlayerLocomotion.DodgeBackClip, PlayerLocomotion.DodgeClip(180f));
            Assert.AreEqual(PlayerLocomotion.DodgeBackClip, PlayerLocomotion.DodgeClip(-179f));
            Assert.AreEqual(PlayerLocomotion.DodgeBackClip, PlayerLocomotion.DodgeClip(540f), "unwrapped angles wrap first");
            Assert.IsTrue(PlayerLocomotion.IsLateral(95f));
            Assert.IsFalse(PlayerLocomotion.IsLateral(10f));
            Assert.IsFalse(PlayerLocomotion.IsLateral(170f));
        }

        [Test]
        public void EM_Locomotion_ClipTableRoutesTheDodgeStateToTheDirectionalClips()
        {
            Assert.AreEqual(PlayerLocomotion.DodgeLeftClip, PlayerClipTable.ClipFor(PlayerState.Dodge, null, null, false, -90f));
            Assert.AreEqual(PlayerLocomotion.DodgeBackClip, PlayerClipTable.ClipFor(PlayerState.Dodge, null, null, false, 180f));
            Assert.AreEqual(PlayerLocomotion.DodgeForwardClip, PlayerClipTable.ClipFor(PlayerState.Dodge, null, null, false),
                "the old four-argument call still resolves, to the forward roll");
        }
    }
}
