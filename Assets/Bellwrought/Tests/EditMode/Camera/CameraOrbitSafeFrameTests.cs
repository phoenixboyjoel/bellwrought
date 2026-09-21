// Bellwrought.Tests.EditMode.Camera — R-033, re-measured rather than assumed.
//
// Morrowfang's brain rejects any branch with RequiresBossInSafeFrame while ICameraFrameQuery.IsInSafeFrame(bossRoot, 0.06)
// is false (BossPerception.Build → SelectionSnapshot.BossInSafeFrame → BossBrain.FrameAndSpaceFilter →
// RejectReason.CameraVisibility), and MorrowfangDataBuilder sets that flag: "§15.4 never attack from outside the readable
// frame". A camera the player can swing is a camera the player can use to switch the boss off, unless the swing is bounded.
//
// These tests run the SHIPPED path — CameraFramingSolver for composition and dolly, CameraOrbitGovernor for the bound,
// CameraFrameMath.IsInSafeFrame for the gate — over every separation and bearing the 12.5 m court permits. The rule
// asserted is the honest one: orbit may not TAKE AWAY a boss the authored framing was holding. The margin is never
// relaxed to make that true; the FEATURE is what gets constrained.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraOrbitSafeFrameTests
    {
        /// <summary>BossPerception.SafeFrameMargin — the margin the brain's gate actually uses.</summary>
        private const float BrainMargin = 0.06f;
        /// <summary>MorrowfangTuning.ArenaRadius / BodyRadius: the widest the two actors can be apart and both be in the court.</summary>
        private const float ArenaRadius = 12.5f;
        private const float BodyRadius = 1.1f;
        /// <summary>MorrowfangTuning.ChestHeight — the registered lock point.</summary>
        private const float ChestHeight = 1.45f;
        /// <summary>MorrowfangArenaSceneGenerator.CameraZoomMin / CameraZoomMax (§16.3).</summary>
        private const float MorrowfangZoomMin = 15.5f, MorrowfangZoomMax = 18.5f;
        /// <summary>
        /// Measured boundary: below this separation a raw ±12° orbit never gates a single pair in the whole sweep; the
        /// first one breaks in the 6.0–7.5 m bucket.
        /// </summary>
        private const float MeleeSeparation = 6f;
        /// <summary>
        /// The widest distanceMax on any authored Morrowfang branch (Data/Bosses, gap-closers). Attacks really are selected
        /// out to here, so "a raw orbit only misbehaves at silly separations" would be false.
        /// </summary>
        private const float GapCloserSeparation = 14f;

        private static readonly CameraMode[] CombatModes =
        {
            CameraMode.FreeCombat, CameraMode.SoftLockCombat, CameraMode.HardLockCombat, CameraMode.PracticeReplay
        };

        private static CameraModeProfile MorrowfangProfile(CameraMode mode)
        {
            CameraModeProfile p = CameraModeProfile.Default(mode);
            p.zoomMin = MorrowfangZoomMin;
            p.zoomMax = MorrowfangZoomMax;
            p.distance = Mathf.Clamp(p.distance, MorrowfangZoomMin, MorrowfangZoomMax);
            return p;
        }

        /// <summary>Exactly what CameraModeService.TryBuildFramingRequest builds for a combat pair. Rotation-independent.</summary>
        private static FramingRequest Request(CameraModeProfile p, Vector3 playerFeet, Vector3 bossFeet)
        {
            Vector3 lockPoint = bossFeet + Vector3.up * ChestHeight;
            FramingRequest r = default;
            r.FieldOfView = p.fieldOfView;
            r.Aspect = CameraFrameMath.SafeAspect;
            // CinemachineTargetGroup in GroupAverage mode, which is what CameraModeService.RebuildGroup configures.
            float sum = p.playerWeight + p.targetWeight;
            r.TrackingPoint = (playerFeet * p.playerWeight + lockPoint * p.targetWeight) / sum;
            r.PreferredScreenPosition = p.screenPosition;
            r.PreferPairCentre = p.preferPairCentre;
            r.MinDistance = Mathf.Min(p.zoomMin, p.distance);
            r.MaxDistance = Mathf.Max(p.zoomMax, p.distance);
            r.Distance = p.distance; // a fight pins the dolly bias to 0 (O-D1)
            r.AllowDolly = p.allowDolly;
            r.Player = new FramingSubject(playerFeet, CameraModeService.PlayerGroupRadius,
                CameraModeService.PlayerFramingAbove, CameraModeService.PlayerFramingBelow);
            r.Target = new FramingSubject(lockPoint, CameraModeService.TargetGroupRadius,
                CameraModeService.TargetFramingAbove, CameraModeService.TargetFramingBelow);
            r.HasTarget = p.targetWeight > 0f;
            r.Limits = FramingLimits.Default;
            return r;
        }

        /// <summary>
        /// The GATE, exactly as BossPerception builds it: IsInSafeFrame on the boss ROOT at the brain's margin. Nothing
        /// else — the lock point is the camera's business, not the brain's.
        /// </summary>
        private static bool GateHolds(CameraModeProfile p, Vector3 player, Vector3 boss, float yawOffset)
        {
            FramingRequest r = Request(p, player, boss);
            r.Rotation = Quaternion.Euler(CameraModeService.DefaultArenaPitchDegrees,
                                          CameraModeService.DefaultArenaYawDegrees + yawOffset, 0f);
            CameraPose pose = CameraFramingSolver.Solve(in r).Pose;
            return CameraFrameMath.IsInSafeFrame(in pose, boss, BrainMargin);
        }

        /// <summary>The governor's own, stricter test: both the boss root and its lock point, at its own margin.</summary>
        private static bool Holds(CameraModeProfile p, Vector3 player, Vector3 boss, float yawOffset, float margin)
        {
            return CameraOrbitGovernor.Holds(Request(p, player, boss),
                CameraModeService.DefaultArenaPitchDegrees, CameraModeService.DefaultArenaYawDegrees, yawOffset,
                boss + Vector3.up * ChestHeight, boss, margin);
        }

        /// <summary>What CameraModeService.ResolveAppliedOrbit will actually hand the vcam.</summary>
        private static float Governed(CameraModeProfile p, Vector3 player, Vector3 boss, float requested)
        {
            float margin = Mathf.Min(0.45f, p.safeFrameMargin + CameraModeService.OrbitSafetyMarginBonus);
            return CameraOrbitGovernor.Resolve(Request(p, player, boss),
                CameraModeService.DefaultArenaPitchDegrees, CameraModeService.DefaultArenaYawDegrees, requested,
                boss + Vector3.up * ChestHeight, boss, margin, CameraModeService.GateSafeFrameMargin,
                CameraModeService.OrbitSafetySteps);
        }

        /// <summary>Every pair the court permits: the player anywhere on it, the boss at every bearing and separation.</summary>
        private static void ForEachPair(System.Action<Vector3, Vector3> body)
        {
            float maxR = ArenaRadius - BodyRadius;
            for (float playerR = 0f; playerR <= maxR + 1e-3f; playerR += maxR * 0.25f)
            {
                for (float playerBearing = 0f; playerBearing < 360f; playerBearing += 45f)
                {
                    Vector3 player = new Vector3(Mathf.Sin(playerBearing * Mathf.Deg2Rad) * playerR, 0f,
                                                 Mathf.Cos(playerBearing * Mathf.Deg2Rad) * playerR);
                    for (float separation = 1.5f; separation <= 2f * maxR; separation += 1.5f)
                    {
                        for (float bearing = 0f; bearing < 360f; bearing += 15f)
                        {
                            Vector3 boss = player + new Vector3(Mathf.Sin(bearing * Mathf.Deg2Rad) * separation, 0f,
                                                                Mathf.Cos(bearing * Mathf.Deg2Rad) * separation);
                            if (new Vector2(boss.x, boss.z).magnitude > maxR) continue; // outside the court
                            body(player, boss);
                        }
                    }
                    if (playerR <= 1e-4f) break; // the centre is one position, not eight
                }
            }
        }

        // ------------------------------------------------------------------ the finding that shaped the feature

        [Test]
        public void NoFixedOrbitAllowanceIsSafe_WhichIsWhyTheGovernorExists()
        {
            StringBuilder log = new StringBuilder("largest FIXED yaw offset that never gates a boss the authored framing was holding:");
            float worstAcrossModes = 180f;
            for (int m = 0; m < CombatModes.Length; m++)
            {
                CameraModeProfile p = MorrowfangProfile(CombatModes[m]);
                float largestSafe = 180f;
                float worstSeparation = 0f;
                ForEachPair((player, boss) =>
                {
                    if (!GateHolds(p, player, boss, 0f)) return; // already gated without orbit: not orbit's doing
                    for (float off = 1f; off <= 20f; off += 1f)
                    {
                        if (GateHolds(p, player, boss, off) && GateHolds(p, player, boss, -off)) continue;
                        if (off - 1f < largestSafe) { largestSafe = off - 1f; worstSeparation = Vector3.Distance(player, boss); }
                        return;
                    }
                });
                log.Append("\n  ").Append(CombatModes[m].ToString().PadRight(18)).Append(largestSafe.ToString("F0")).Append("°")
                   .Append("   (first pair that breaks is ").Append(worstSeparation.ToString("F1")).Append(" m apart)");
                worstAcrossModes = Mathf.Min(worstAcrossModes, largestSafe);
            }
            TestContext.WriteLine(log.ToString());
            Assert.Less(worstAcrossModes, 4f,
                "the measurement that forced CameraOrbitGovernor: the largest fixed offset safe for EVERY pair is "
                + worstAcrossModes.ToString("F0") + "°, which is not a camera. A fixed allowance cannot both be safe and be felt.");
        }

        [Test]
        public void ARawOrbitWouldGateAttacks_FromAboutSixMetresOut()
        {
            CameraModeProfile p = MorrowfangProfile(CameraMode.FreeCombat);
            float limit = CameraModeProfile.CombatOrbitAllowanceDegrees;
            int[] broken = new int[16], total = new int[16];
            ForEachPair((player, boss) =>
            {
                if (!GateHolds(p, player, boss, 0f)) return;
                int b = Mathf.Clamp(Mathf.FloorToInt(Vector3.Distance(player, boss) / 1.5f), 0, 15);
                total[b]++;
                for (float off = -limit; off <= limit + 1e-3f; off += limit / 6f)
                    if (!GateHolds(p, player, boss, off)) { broken[b]++; return; }
            });

            StringBuilder log = new StringBuilder("pairs a raw ±" + limit + "° orbit would gate, by separation:");
            int meleeBroken = 0, meleeTotal = 0, farBroken = 0, insideGapCloserBroken = 0;
            for (int i = 0; i < 16; i++)
            {
                if (total[i] == 0) continue;
                log.Append("\n  ").Append((i * 1.5f).ToString("F1")).Append("–").Append(((i + 1) * 1.5f).ToString("F1"))
                   .Append(" m : ").Append(broken[i]).Append(" / ").Append(total[i]);
                if ((i + 1) * 1.5f <= MeleeSeparation) { meleeBroken += broken[i]; meleeTotal += total[i]; }
                else
                {
                    farBroken += broken[i];
                    if (i * 1.5f < GapCloserSeparation) insideGapCloserBroken += broken[i];
                }
            }
            TestContext.WriteLine(log.ToString());
            Assert.Greater(meleeTotal, 2000, "the melee buckets must carry a real share of the sweep");
            Assert.AreEqual(0, meleeBroken,
                "at melee range (under " + MeleeSeparation + " m) a raw orbit is harmless — which is why this defect survives a quick test");
            Assert.Greater(farBroken, 50,
                "and beyond it a raw orbit really does gate attacks, which is the whole reason CameraOrbitGovernor exists");
            Assert.Greater(insideGapCloserBroken, 50,
                "and it does so INSIDE the band Morrowfang's own gap-closers are selected in (distanceMax up to "
                + GapCloserSeparation + " m), so this is a fight bug, not an edge case");
        }

        // ------------------------------------------------------------------ the guarantee

        [Test]
        public void TheGovernedOrbit_NeverTakesTheBossOutOfTheBrainsSafeFrame()
        {
            float limit = CameraModeProfile.CombatOrbitAllowanceDegrees;
            int held = 0;
            string failure = null;

            for (int m = 0; m < CombatModes.Length && failure == null; m++)
            {
                CameraModeProfile p = MorrowfangProfile(CombatModes[m]);
                CameraMode mode = CombatModes[m];
                ForEachPair((player, boss) =>
                {
                    if (failure != null) return;
                    if (!GateHolds(p, player, boss, 0f)) return; // pre-existing gate, not orbit's doing
                    held++;
                    for (float requested = -limit; requested <= limit + 1e-3f; requested += limit / 6f)
                    {
                        float applied = Governed(p, player, boss, requested);
                        if (Mathf.Abs(applied) > Mathf.Abs(requested) + 1e-3f)
                        {
                            failure = mode + ": the governor returned MORE than was asked for (" + applied + " vs " + requested + ")";
                            return;
                        }
                        if (GateHolds(p, player, boss, applied)) continue;
                        failure = mode + ": player " + player.ToString("F1") + " boss " + boss.ToString("F1")
                                + " separation " + Vector3.Distance(player, boss).ToString("F1")
                                + " m — requested " + requested.ToString("F1") + "°, governor allowed " + applied.ToString("F1")
                                + "°, and that frame gated the boss";
                        return;
                    }
                });
            }

            TestContext.WriteLine("R-033: " + held + " (player, boss) pairs across " + CombatModes.Length
                + " combat profiles were in the brain's safe frame at offset 0; every one of them stayed there under the "
                + "governed orbit at every request in ±" + limit + "°");
            Assert.Greater(held, 4000, "the sweep must actually exercise the framing, not skip it");
            Assert.IsNull(failure, failure);
        }

        [Test]
        public void TheGovernorGivesThePlayerTheWholeSwing_AtMeleeRange()
        {
            float limit = CameraModeProfile.CombatOrbitAllowanceDegrees;
            CameraModeProfile p = MorrowfangProfile(CameraMode.FreeCombat);
            int close = 0, closeFull = 0;
            List<float> reductions = new List<float>();
            ForEachPair((player, boss) =>
            {
                if (Vector3.Distance(player, boss) > MeleeSeparation) return;
                if (!GateHolds(p, player, boss, 0f)) return;
                close++;
                float applied = Governed(p, player, boss, limit);
                if (Mathf.Abs(applied - limit) < 1e-3f) closeFull++;
                else reductions.Add(applied);
            });
            TestContext.WriteLine("inside " + MeleeSeparation + " m: " + closeFull + " / " + close
                + " pairs keep the full ±" + limit + "°");
            Assert.Greater(close, 2000);
            float kept = closeFull / (float)close;
            Assert.Greater(kept, 0.99f,
                "a feature the governor eats during normal play is not a feature; it kept the full swing on only "
                + (kept * 100f).ToString("F1") + "% of close-range pairs (" + reductions.Count + " reduced)");
        }

        [Test]
        public void TheGovernorUsesAStricterMarginThanTheGateItProtects()
        {
            CameraModeProfile p = MorrowfangProfile(CameraMode.FreeCombat);
            float governorMargin = p.safeFrameMargin + CameraModeService.OrbitSafetyMarginBonus;
            Assert.Greater(governorMargin, BrainMargin,
                "the governor must never be more permissive than the gate: a stricter margin is headroom for the composer's damping lag");
            Assert.Greater(p.safeFrameMargin, BrainMargin, "and the profile margin is already stricter than the brain's");

            // the headroom is real: anything the governor allows is inside the gate by a visible margin, not on its edge.
            float limit = CameraModeProfile.CombatOrbitAllowanceDegrees;
            string failure = null;
            ForEachPair((player, boss) =>
            {
                if (failure != null) return;
                if (!GateHolds(p, player, boss, 0f)) return;
                if (!Holds(p, player, boss, 0f, governorMargin)) return; // the authored frame had no headroom to preserve
                float applied = Governed(p, player, boss, limit);
                if (Mathf.Abs(applied) < 1e-4f) return;
                if (Holds(p, player, boss, applied, governorMargin)) return;
                failure = "the governor allowed " + applied.ToString("F1") + "° at " + Vector3.Distance(player, boss).ToString("F1")
                        + " m without its own margin holding";
            });
            Assert.IsNull(failure, failure);
        }

        [Test]
        public void TheArenaCameraClearsItsOwnPerimeter_SoItsDeoccluderIsInertButHarmless()
        {
            // MorrowfangArenaSceneGenerator.WallHeight is 1.05 m of "low BROKEN cloister wall", and the 2.4 m ArenaBarrier
            // ring is collider-only with no renderer. Nothing in the arena is on the CameraCollision layer, so CM_Arena's
            // deoccluder collides with nothing — a fact worth knowing before anyone relies on it. The measurement below
            // says it does not currently matter: the camera→player ray never drops to the visible wall anywhere in the
            // court, at any dolly distance in Morrowfang's band.
            const float wallTop = 1.05f;
            const float perimeterRadius = ArenaRadius + 0.55f * 0.5f;
            float lowest = float.MaxValue;
            string where = "";
            for (float playerR = 0f; playerR <= ArenaRadius - BodyRadius + 1e-3f; playerR += 0.5f)
            {
                for (float bearing = 0f; bearing < 360f; bearing += 10f)
                {
                    Vector3 player = new Vector3(Mathf.Sin(bearing * Mathf.Deg2Rad) * playerR, 0f,
                                                 Mathf.Cos(bearing * Mathf.Deg2Rad) * playerR);
                    foreach (float dolly in new[] { MorrowfangZoomMin, 17f, MorrowfangZoomMax })
                    {
                        CameraModeProfile p = MorrowfangProfile(CameraMode.FreeCombat);
                        p.distance = dolly;
                        FramingRequest r = Request(p, player, player); // single subject: the camera's own axis
                        r.HasTarget = false;
                        r.TrackingPoint = player;
                        r.Rotation = Quaternion.Euler(CameraModeService.DefaultArenaPitchDegrees, CameraModeService.DefaultArenaYawDegrees, 0f);
                        CameraPose pose = CameraFramingSolver.Solve(in r).Pose;
                        Vector3 toPlayer = player - pose.Position;
                        for (int i = 0; i <= 2000; i++)
                        {
                            Vector3 q = pose.Position + toPlayer * (i / 2000f);
                            if (new Vector2(q.x, q.z).magnitude > perimeterRadius) continue;
                            if (q.y < lowest) { lowest = q.y; where = "playerR " + playerR.ToString("F1") + " bearing " + bearing + " dolly " + dolly; }
                            break;
                        }
                    }
                }
            }
            TestContext.WriteLine("lowest camera→player crossing of the arena perimeter: " + lowest.ToString("F2")
                + " m (" + where + "); visible wall top " + wallTop + " m");
            Assert.Greater(lowest, wallTop,
                "if this ever fails, the arena needs CameraCollision proxies the way the hub got them");
        }

        [Test]
        public void TheHubOrbitIsUngoverned_BecauseThereIsNothingToGate()
        {
            CameraModeProfile hub = CameraModeProfile.Default(CameraMode.Hub);
            Assert.IsTrue(hub.freeOrbit);
            Assert.AreEqual(0f, hub.targetWeight, 1e-6f,
                "the hub camera frames the player alone, so no safe-frame gate reads its pose and the orbit is free");
        }
    }
}
