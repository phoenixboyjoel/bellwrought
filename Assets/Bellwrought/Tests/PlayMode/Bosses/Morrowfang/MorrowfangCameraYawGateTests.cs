// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — Wave E lane E4. R-042, MEASURED: A PLAYER CANNOT SWITCH THE BOSS OFF
// BY TURNING THE CAMERA.
//
// The claim under test is a negative, so it is measured in two arms and neither of them is an assertion about the code
// path being "unused":
//
//   ARM 1 - the sweep. Twenty-four camera yaws, 15° apart, all the way around the arena. Each yaw runs the SAME
//   autonomous fight from the same seed against the same passive player, and the fixture counts how many attacks
//   Morrowfang commits (transitions into Telegraph, which is where §15.4 says the branch is chosen) and how much of the
//   fight the boss spent outside that yaw's safe frame. The attack count must be IDENTICAL at every yaw - not similar,
//   identical - while the off-frame fraction must vary from roughly nothing to most of the fight. If the sweep never
//   puts the boss off frame it has proved nothing, so that is asserted too.
//
//   ARM 2 - the counterfactual, run inside the same sweep. A flat line is only worth something if this harness could
//   have seen a bent one. So every yaw is run TWICE: once as the game ships, and once with a world query that reports
//   "blocked" exactly when the boss is outside that yaw's safe frame - which turns the still-live line-of-sight filter
//   into a working replica of the gate that was deleted. The replica's attack count must COLLAPSE at the yaws that hold
//   the boss off frame. Same rig, same seed, same counter, one difference.
//
//   ARM 3 - the control. The sight line blocked outright; the attack count must go to zero. This is the simplest
//   statement that the replacement gate gates at all.
//
// The camera itself: lane E1 is rewriting Bellwrought.Camera during this same wave, and - the point of D-024e - the boss
// no longer has any camera reference at all to hand a pose to. So the frame test here is an explicit model of the D-024a
// pose (4 m boom, 1.5 m eye, 55° vertical FOV at 16:9, the old gate's 0.06 safe-frame margin) evaluated per tick from the
// two bodies' real positions. It is honest about what it is: a measurement of WHERE THE BOSS WOULD BE ON SCREEN, used to
// prove the sweep is not vacuous. The invariance itself does not depend on the model being exact.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangCameraYawGateTests
    {
        private const int YawSamples = 24;              // 15° apart, the full circle
        private const float WindowSeconds = 15f;        // long enough for several cooldown cycles at this stand
        /// <summary>
        /// Two stands, and a measured reason for each.
        ///
        /// The first version of this sweep let the fight drift and produced an answer that was true and useless: the boss
        /// closes, and with a 4 m boom a boss INSIDE the sphere the camera orbits is on screen at every yaw. Measured:
        /// 0.0-5.3% of ticks off frame at the 4 m stand, 0.0-6.1% at 9 m (the ~0.9 s it spends closing), and the emulated
        /// old gate suppressed nothing at either. The geometry says why - at separation d and boom b the largest angle
        /// the boss can reach from the camera axis is asin(d/b) while d &lt; b, so under D-024a's 4 m boom and a 39.2 deg
        /// half-frame a boss inside ~2.6 m cannot be pushed off screen AT ALL, however the player turns.
        ///
        /// That is a real finding about the pose - the retired gate barely fired in melee - and it also says what the
        /// exploit actually was: hold distance, look away. So the sweep holds the separation (see KeepSeparation) instead
        /// of letting the boss close, which is the player who would have used the exploit rather than a staged advantage.
        /// 9 m sits in the band the deleted CameraOrbitGovernor measured the old gate breaking in (its header: first
        /// break in the 6.0-7.5 m bucket, 41 of 356 pairs at 7.5-9.0 m).
        /// </summary>
        private static readonly float[] Stands = { 4.0f, 9.0f };
        private const uint Seed = 11u;

        // ---- the modelled D-024a camera (see the header: a measuring instrument, not the shipping rig)
        private const float BoomMetres = 4.0f;
        private const float EyeHeightMetres = 1.5f;
        private const float VerticalFovDegrees = 55f;
        private const float Aspect = 16f / 9f;
        private const float SafeFrameMargin = 0.06f;    // the margin the retired gate used

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator AttackRate_IsFlatAcrossEveryCameraYaw()
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE R-042 - Morrowfang's attack rate against camera yaw (" + YawSamples + " yaws x "
                + WindowSeconds + " s, seed " + Seed + ", passive player, two stands)");

            bool anyStandWentOffFrame = false;
            bool anyStandWasSuppressedByTheOldGate = false;

            for (int st = 0; st < Stands.Length; st++)
            {
            float standMetres = Stands[st];
            sb.AppendLine();
            sb.AppendLine("stand " + standMetres.ToString("0.0") + " m");
            sb.AppendLine("| camera yaw | attacks (shipped gate) | attacks/min | attacks (deleted gate, emulated) | ticks boss off-frame | off-frame % |");
            sb.AppendLine("|---|---|---|---|---|---|");

            List<int> attacks = new List<int>(YawSamples);
            List<int> withOldGate = new List<int>(YawSamples);
            float maxOffFrame = 0f;
            float minOffFrame = 1f;

            for (int i = 0; i < YawSamples; i++)
            {
                float yaw = i * (360f / YawSamples);
                Run run = Measure(yaw, standMetres);
                Run counterfactual = Measure(yaw, standMetres, true);
                attacks.Add(run.Attacks);
                withOldGate.Add(counterfactual.Attacks);
                float fraction = run.Ticks > 0 ? run.OffFrameTicks / (float)run.Ticks : 0f;
                if (fraction > maxOffFrame) maxOffFrame = fraction;
                if (fraction < minOffFrame) minOffFrame = fraction;
                sb.Append("| ").Append(yaw.ToString("0"))
                  .Append("° | ").Append(run.Attacks)
                  .Append(" | ").Append((run.Attacks * 60f / WindowSeconds).ToString("0.0"))
                  .Append(" | ").Append(counterfactual.Attacks)
                  .Append(" | ").Append(run.OffFrameTicks)
                  .Append(" | ").Append((fraction * 100f).ToString("0.0"))
                  .AppendLine(" |");
                yield return null;
            }

            int min = int.MaxValue, max = int.MinValue;
            for (int i = 0; i < attacks.Count; i++) { if (attacks[i] < min) min = attacks[i]; if (attacks[i] > max) max = attacks[i]; }
            int oldMin = int.MaxValue, oldMax = int.MinValue;
            for (int i = 0; i < withOldGate.Count; i++) { if (withOldGate[i] < oldMin) oldMin = withOldGate[i]; if (withOldGate[i] > oldMax) oldMax = withOldGate[i]; }
            sb.AppendLine();
            sb.AppendLine("stand " + standMetres.ToString("0.0") + " m - shipped gate: min " + min + ", max " + max + " attacks over "
                + YawSamples + " yaws. Emulated camera gate: min " + oldMin + ", max " + oldMax + ". Off-frame fraction ranged "
                + (minOffFrame * 100f).ToString("0.0") + "% to " + (maxOffFrame * 100f).ToString("0.0") + "%.");

            // The evidence is written BEFORE anything is asserted. An earlier version printed after the loop and a failed
            // assertion threw the whole table away, which is the opposite of what a measurement fixture is for.
            TestContext.Out.WriteLine(sb.ToString());
            sb.Length = 0;

            // THE MEASUREMENT R-042 ASKS FOR, and it holds at every stand: the shipped boss commits the same number of
            // attacks no matter where the camera points.
            Assert.Greater(min, 0, "at stand " + standMetres + " m the boss committed no attack at some yaw: that is the suppression R-042 exists to prevent");
            Assert.AreEqual(min, max, "at stand " + standMetres + " m the boss's attack count changed with camera yaw (" + min + " to " + max
                + "): something on the selection path can still see the camera");

            // The sweep has to VARY what the camera can see, or a flat attack count says nothing. The threshold is a
            // sensitivity check on this fixture, not a rule about the game, and it was set against the measured spread
            // (0.0-16.2% at the worst-behaved stand before the separation was held, far wider after): a sweep whose best
            // and worst yaw differ by less than a quarter of the fight is not sweeping.
            Assert.Greater(maxOffFrame - minOffFrame, 0.25f, "at stand " + standMetres + " m every camera yaw saw the boss about equally often ("
                + (minOffFrame * 100f).ToString("0.0") + "% to " + (maxOffFrame * 100f).ToString("0.0")
                + "% off frame), so the flat attack count is not evidence about the camera");

            if (maxOffFrame > 0.5f) anyStandWentOffFrame = true;
            if (oldMin < min) anyStandWasSuppressedByTheOldGate = true;
            yield return null;
            }

            // Non-vacuity, asserted across the sweep rather than per stand, because the 4 m result is a finding in its own
            // right: with a 4 m boom a melee boss sits INSIDE the camera's orbit and cannot be pushed off screen at all.
            Assert.IsTrue(anyStandWentOffFrame, "no stand in this sweep ever put the boss outside the frame for most of a fight, so the flat "
                + "attack counts above prove nothing - check the frame model before trusting them");
            Assert.IsTrue(anyStandWasSuppressedByTheOldGate, "emulating the deleted camera gate suppressed nothing at any stand or yaw: this fixture "
                + "cannot demonstrate that it would notice camera-driven suppression, so the flat line above is unproven");
        }

        /// <summary>
        /// The control the flat line needs: this counter CAN see the boss stop attacking, when the thing that stops it is
        /// the rule that replaced the camera gate. Same rig, same seed, same counter - with the sight line blocked.
        ///
        /// The occluder covers the whole play area rather than standing between the two bodies, and that is deliberate:
        /// BossMotor has no static-geometry collision (it clamps to the arena circle and nothing else), so a partial wall
        /// would be walked through inside a second and the control would measure the walk, not the gate. What this arm
        /// establishes is narrow and exactly what arm 1 needs: when the replacement gate says "no line of sight", the
        /// attack count this fixture reads goes to zero. The boss's missing wall collision is reported as a risk, not
        /// hidden by choosing a wall it cannot cross.
        /// </summary>
        [UnityTest]
        [Timeout(600000)]
        public IEnumerator TheSameCounter_SeesAttacksStopWhenTheSightLineIsBlocked()
        {
            using (MorrowfangMeasurementRig rig = new MorrowfangMeasurementRig(false, Seed))
            {
                Vector3 playerAt = MorrowfangMeasurementRig.BossStand + new Vector3(0f, 0f, Stands[0]);
                rig.Encounter.Motor.Teleport(MorrowfangMeasurementRig.BossStand, 0f);
                rig.Lab.ResetForAttempt(playerAt, 180f);
                Assert.IsTrue(rig.Encounter.Perception.HasWorldQuery,
                    "the encounter has no static-geometry query, so its line-of-sight gate is the fail-open default and this control means nothing");

                int openGround = 0;
                yield return StepAndCount(rig, playerAt, Sim.TicksFromSeconds(WindowSeconds), r => openGround = r);

                rig.Lab.Query.AddWall(-40f, 40f, -40f, 40f, PlanarFakeWorldQuery.SolidMask);
                Assert.IsFalse(rig.Encounter.Perception.HasLineOfSight(rig.Encounter.Motor.Position, rig.Lab.Motor.Position),
                    "the occluder did not actually block the cast, so the control arm would prove nothing");
                rig.Lab.ResetForAttempt(playerAt, 180f);

                int blocked = 0;
                yield return StepAndCount(rig, playerAt, Sim.TicksFromSeconds(WindowSeconds), r => blocked = r);

                TestContext.Out.WriteLine("EVIDENCE R-042 control: " + openGround + " attacks in " + WindowSeconds
                    + " s with a clear sight line, " + blocked + " with the sight line blocked.");
                Assert.Greater(openGround, 0, "the boss did not attack with a clear line, so the control has no baseline");
                Assert.AreEqual(0, blocked, "the boss committed attacks with no line of sight: the replacement gate is not actually gating");
            }
        }

        // ---------------------------------------------------------------- measurement

        private struct Run
        {
            public int Attacks;
            public int OffFrameTicks;
            public int Ticks;
        }

        /// <summary>
        /// An <see cref="IWorldQuery"/> that answers "blocked" exactly when the boss is outside the modelled safe frame
        /// at a fixed camera yaw. Handed to <see cref="BossPerception.SetWorld"/>, it drives the branch's still-live
        /// RequiresLineOfSight filter with a camera signal - i.e. it rebuilds the deleted gate out of live parts, so the
        /// sweep can show what that gate DID rather than argue about what it would have done.
        /// </summary>
        private sealed class CameraFrameAsOccluder : IWorldQuery
        {
            private readonly float _yaw;
            public CameraFrameAsOccluder(float yawDegrees) { _yaw = yawDegrees; }

            public bool Linecast(Vector3 from, Vector3 to, int mask)
            {
                // from = boss chest, to = player chest (BossPerception's cast). "Blocked" = the boss is off frame.
                return !InSafeFrame(_yaw, new Vector3(to.x, 0f, to.z), new Vector3(from.x, 0f, from.z));
            }

            public bool CapsuleSweep(Vector3 p0, Vector3 p1, float radius, Vector3 delta, int mask, out Vector3 hitPoint, out Vector3 hitNormal, out float hitFraction)
            {
                hitPoint = p0 + delta; hitNormal = Vector3.zero; hitFraction = 1f; return false;
            }

            public int OverlapCapsule(Vector3 p0, Vector3 p1, float radius, int mask, System.Span<int> results) => 0;
        }

        private static Run Measure(float cameraYawDegrees, float standMetres, bool emulateTheDeletedCameraGate = false)
        {
            Run run = new Run();
            using (MorrowfangMeasurementRig rig = new MorrowfangMeasurementRig(false, Seed))
            {
                Vector3 playerAt = MorrowfangMeasurementRig.BossStand + new Vector3(0f, 0f, standMetres);
                rig.Encounter.Motor.Teleport(MorrowfangMeasurementRig.BossStand, 0f);
                rig.Lab.ResetForAttempt(playerAt, 180f);
                if (emulateTheDeletedCameraGate)
                    rig.Encounter.Perception.SetWorld(new CameraFrameAsOccluder(cameraYawDegrees), PlanarFakeWorldQuery.SolidMask);

                int ticks = Sim.TicksFromSeconds(WindowSeconds);
                BossState previous = rig.Encounter.Machine.State;
                for (int t = 0; t < ticks; t++)
                {
                    rig.Lab.Step(1);
                    KeepSeparation(rig, standMetres);
                    BossState now = rig.Encounter.Machine.State;
                    if (now == BossState.Telegraph && previous != BossState.Telegraph) run.Attacks++;
                    previous = now;
                    if (!InSafeFrame(cameraYawDegrees, rig.Lab.Motor.Position, rig.Encounter.Motor.Position)) run.OffFrameTicks++;
                    run.Ticks++;
                    if (rig.Lab.Core.Combatant.IsDead)
                    {
                        rig.Lab.ResetForAttempt(playerAt, 180f);
                        previous = rig.Encounter.Machine.State;
                    }
                }
            }
            return run;
        }

        /// <summary>
        /// Keeps the player at the stand distance from the boss, facing it - a player who backs off as the hound closes.
        /// This is the ONLY staged thing in the sweep and it is staged on purpose: the exploit R-042 is about needs the
        /// player to hold distance (a boss inside the camera boom cannot be pushed off screen at all), so a fixture in
        /// which the boss closes to melee in the first second measures the closing, not the camera. The player remains
        /// passive - it never guards, dodges or attacks - and the boss's own behaviour is untouched.
        /// </summary>
        private static void KeepSeparation(MorrowfangMeasurementRig rig, float standMetres)
        {
            Vector3 boss = rig.Encounter.Motor.Position;
            Vector3 away = rig.Lab.Motor.Position - boss;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
            Vector3 want = boss + away.normalized * standMetres;

            // WAVE H, root. THE SEPARATION MUST BE HELD INSIDE THE ARENA, and before this it was not.
            //
            // This teleport had no bound, while BossMotor clamps the boss to MorrowfangTuning.ArenaRadius (12.5 m). So
            // at the 9 m stand the pair marched outward together until the boss pinned against its own clamp at ~11.4 m
            // and the player sat at ~20.4 m — OUTSIDE THE ARENA, in a configuration real play cannot produce, with the
            // boss facing outward and its forward runway at zero. Both branches legal at 9 m (Chain Pounce, 6.0 m
            // runway; Shoulder Rush, 8.0 m) require runway, so both rejected forever and the boss did nothing.
            //
            // That is why this stand read 1 attack in 15 s before Wave H and 0 after: it was never measuring the game,
            // it was measuring a chase off the edge of the world, and it happened to clear `min > 0` by one attack.
            // Wave H's rest beat spends a beat the old kit spent attacking, which was enough to take that 1 to 0.
            //
            // Keeping the separation but choosing the IN-BOUNDS side preserves what the fixture is for — the player
            // holds distance so the boss cannot close to melee and the camera question stays answerable — without
            // staging the boss, whose behaviour remains untouched.
            float limit = MorrowfangMeasurementRig.ArenaHalfExtentMetres - 0.5f;
            if (new Vector2(want.x, want.z).magnitude > limit)
            {
                Vector3 inward = boss - away.normalized * standMetres;
                if (new Vector2(inward.x, inward.z).magnitude <= limit) want = inward;
                else want = Vector3.ClampMagnitude(new Vector3(want.x, 0f, want.z), limit);
            }

            want.y = rig.Lab.Motor.Position.y;
            rig.Lab.Motor.Teleport(want, CapsuleMath.ForwardToYaw(boss - want));
        }

        private static IEnumerator StepAndCount(MorrowfangMeasurementRig rig, Vector3 playerAt, int ticks, System.Action<int> result)
        {
            int attacks = 0;
            BossState previous = rig.Encounter.Machine.State;
            for (int t = 0; t < ticks; t++)
            {
                rig.Lab.Step(1);
                BossState now = rig.Encounter.Machine.State;
                if (now == BossState.Telegraph && previous != BossState.Telegraph) attacks++;
                previous = now;
                if (rig.Lab.Core.Combatant.IsDead)
                {
                    rig.Lab.ResetForAttempt(playerAt, 180f);
                    previous = rig.Encounter.Machine.State;
                }
                if ((t & 255) == 255) yield return null;
            }
            result(attacks);
        }

        /// <summary>
        /// The modelled D-024a frame: camera on a 4 m boom behind the player at the given orbit yaw, 1.5 m up, looking at
        /// the player's head; the boss's chest is "in frame" while it sits inside the 16:9 horizontal field of view
        /// shrunk by the retired gate's own 0.06 margin. Planar, because yaw is the axis under test.
        /// </summary>
        private static bool InSafeFrame(float cameraYawDegrees, Vector3 playerPosition, Vector3 bossPosition)
        {
            float yawRad = cameraYawDegrees * Mathf.Deg2Rad;
            Vector3 back = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            Vector3 cameraAt = playerPosition - back * BoomMetres + Vector3.up * EyeHeightMetres;
            Vector3 forward = (playerPosition + Vector3.up * EyeHeightMetres) - cameraAt;
            forward.y = 0f;
            Vector3 toBoss = (bossPosition + Vector3.up) - cameraAt;
            toBoss.y = 0f;
            // A boss standing where the camera is is not on screen. The first version returned "in frame" for that
            // case, which silently hid the very yaws where the boss is worst framed - the camera swings onto the boss's
            // own position whenever the boom length equals the separation.
            if (forward.sqrMagnitude < 1e-6f) return true;
            if (toBoss.sqrMagnitude < 0.25f) return false;
            float angle = Vector3.Angle(forward, toBoss);
            return angle <= HalfSafeHorizontalFovDegrees();
        }

        private static float HalfSafeHorizontalFovDegrees()
        {
            float halfV = VerticalFovDegrees * 0.5f * Mathf.Deg2Rad;
            float halfH = Mathf.Atan(Mathf.Tan(halfV) * Aspect);
            float safe = Mathf.Atan(Mathf.Tan(halfH) * (1f - 2f * SafeFrameMargin));
            return safe * Mathf.Rad2Deg;
        }
    }
}
