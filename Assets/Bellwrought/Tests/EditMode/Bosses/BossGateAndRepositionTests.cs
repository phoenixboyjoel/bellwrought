// Bellwrought.Tests.EditMode.Bosses — Wave E lane E4. THE ATTACK GATE AFTER THE CAMERA CAME OFF IT, AND R-040.
//
// Two subjects, both structural rather than tuned:
//
// 1. D-024e / R-042. The old gate rejected any branch whose target had left the camera's safe frame. Under a free-orbit
//    camera that is an off switch the player holds. The replacement has to be something the player cannot rotate, so the
//    proof here is not "the boss still attacks when the camera looks away" - it is stronger: the brain's ONLY input, the
//    SelectionSnapshot, no longer has a field a camera could write, and RejectReason no longer has a verdict a camera
//    could produce. A fairness rule that survives only as long as nobody re-adds a field is not a rule, so these tests
//    fail on the re-appearance rather than on the behaviour.
//
// 2. R-040. Phase Two could freeze at exactly 3.50 m: the arcs park the hound there, every other branch rejects on
//    Distance (broken_toll by float epsilon on its own 3.5 lower bound), both arcs reject on NoConsecutive, and the
//    motor's preferred band 2.5-4.0 m contains 3.50 so Reposition never moved it. The fix had to be the selection logic
//    (the brain holds the bands, so only the brain knows which distances are usable) plus a liveness rule in the motor,
//    with no authored band widened. Both halves are measured below, including a randomised sweep that would catch the
//    same SHAPE of defect at any other distance rather than only at 3.50 m.
using System.Collections.Generic;
using System.Reflection;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F2")]
    public sealed class BossGateAndRepositionTests
    {
        // ---------------------------------------------------------------- 1. the gate

        /// <summary>
        /// The structural half of R-042: there is no camera-shaped value anywhere in the brain's input. This is what
        /// makes "a player cannot suppress the boss by turning the camera" a property of the code rather than a promise
        /// about the current call graph - the wire is gone, so nothing can re-connect it by accident.
        /// </summary>
        [Test]
        public void TheBrainsOnlyInput_CannotExpressWhereTheCameraPoints()
        {
            List<string> offenders = new List<string>();
            FieldInfo[] fields = typeof(SelectionSnapshot).GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                string n = fields[i].Name;
                if (n.IndexOf("Camera", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("SafeFrame", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Frustum", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Screen", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Visible", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    offenders.Add(n);
            }
            Assert.IsEmpty(offenders, "SelectionSnapshot carries a camera-derived field again (" + string.Join(", ", offenders)
                + "). D-024e: a boss filter the player can flip by turning the camera is an off switch, not a gate (R-042).");

            string[] reasons = System.Enum.GetNames(typeof(RejectReason));
            for (int i = 0; i < reasons.Length; i++)
                Assert.That(reasons[i], Does.Not.Contain("Camera"), "RejectReason." + reasons[i] + " brings the camera back into the attack gate");
        }

        /// <summary>The same statement about the perception layer: nothing on it accepts a camera any more.</summary>
        [Test]
        public void Perception_HasNoCameraSurfaceLeft()
        {
            MethodInfo[] methods = typeof(BossPerception).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            for (int i = 0; i < methods.Length; i++)
            {
                Assert.That(methods[i].Name, Does.Not.Contain("Camera"), "BossPerception." + methods[i].Name + " re-introduces a camera input to the brain");
                ParameterInfo[] ps = methods[i].GetParameters();
                for (int k = 0; k < ps.Length; k++)
                    Assert.That(ps[k].ParameterType.Name, Does.Not.Contain("CameraFrame"),
                        "BossPerception." + methods[i].Name + " takes " + ps[k].ParameterType.Name + ": the gate must not be able to see the camera again");
            }
        }

        /// <summary>
        /// What DOES gate the attack now, and it bites: an obstructed sight line stops the branch, at the same distance
        /// and angle that otherwise attacks. This is §15.4's own listed input ("line of sight") and no camera can change it.
        /// </summary>
        [Test]
        public void LineOfSight_IsTheGateNow_AndItRejects()
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            for (int i = 0; i < branches.Length; i++) branches[i].RequiresLineOfSight = true;
            PhaseRuntime phase = BossTestData.Phase1(branches);
            BranchPool pool = new BranchPool(branches.Length);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] weights = new float[branches.Length];
            RejectReason[] rejects = new RejectReason[branches.Length];

            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(1000);
            b.Distance = 2.0f;
            SelectionSnapshot clear = b.ToSnapshot();
            SelectionResult withSight = BossBrain.Select(in clear, phase, branches, pool, in t, new XorShift128(5u), weights, rejects);
            Assert.IsTrue(withSight.HasBranch, "the boss must attack at 2 m with a clear line");

            b.LineOfSight = false;
            SelectionSnapshot blocked = b.ToSnapshot();
            SelectionResult behindAWall = BossBrain.Select(in blocked, phase, branches, pool, in t, new XorShift128(5u), weights, rejects);
            Assert.IsFalse(behindAWall.HasBranch, "a wall between boss and player must stop the branch: that is the fairness §15.4 actually asks for");
            Assert.AreEqual(RejectReason.LineOfSight, rejects[BossTestData.Snap]);
        }

        /// <summary>
        /// A branch defaults to requiring a sight line. The old default was the other way round (requiresLineOfSight
        /// false, requiresBossInSafeFrame true), which is how a boss ended up gated on the picture instead of the world.
        /// </summary>
        [Test]
        public void ABranchRequiresASightLineByDefault()
        {
            BranchDefinition d = ScriptableObject.CreateInstance<BranchDefinition>();
            try
            {
                Assert.IsTrue(d.requiresLineOfSight, "a new branch must require a sight line by default (D-024e)");
            }
            finally
            {
                Object.DestroyImmediate(d);
            }
        }

        // ---------------------------------------------------------------- 2. R-040

        /// <summary>
        /// The exact R-040 configuration, from the brain's own verdicts: 3.50 m, the previous branch an arc, so the two
        /// 2.5-7.0 m branches reject on NoConsecutive and the 3.5-12.0 m branch rejects by float epsilon on its own
        /// lower bound. Before the fix this returned the phase default and the motor - whose preferred band contains
        /// 3.50 - did nothing with it.
        /// </summary>
        [Test]
        public void Reposition_AtTheFreezeDistance_AsksForADistanceItIsNotAlreadyAt()
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            PhaseRuntime phase = BossTestData.Phase2(branches);
            BranchPool pool = new BranchPool(branches.Length);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] weights = new float[branches.Length];
            RejectReason[] rejects = new RejectReason[branches.Length];

            const float ArcRadius = 3.5f;
            float parked = ArcRadius - 2e-7f;      // the epsilon that made collar_toll/broken_toll reject on its own bound
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(9000);
            b.Distance = parked;
            b.LastBranchIndex = BossTestData.Circle;
            b.LastGroupHash = branches[BossTestData.Circle].GroupHash;
            b.PrevBranchIndex = BossTestData.Circle;
            SelectionSnapshot s = b.ToSnapshot();

            SelectionResult r = BossBrain.Select(in s, phase, branches, pool, in t, new XorShift128(17u), weights, rejects);
            Assert.IsFalse(r.HasBranch, "this fixture is meant to reproduce the freeze: if a branch is selectable the rest of the test proves nothing");
            Assert.AreEqual(RejectReason.NoConsecutive, rejects[BossTestData.Circle], "the arc must be the reason, as it was in the D-7 verdicts");
            Assert.AreEqual(RejectReason.Distance, rejects[BossTestData.Toll], "the 3.5 m lower bound must reject at 3.4999998, or the fixture is not R-040");

            Assert.AreEqual(SelectionReason.Reposition, r.Reason);
            Assert.Greater(r.RepositionDistanceMetres, 0f, "the brain must name a distance to walk to, not hand over the phase default");
            Assert.AreNotEqual(RepositionGoal.None, r.Reposition);
            Assert.Greater(Mathf.Abs(r.RepositionDistanceMetres - s.Distance), 0.1f,
                "a reposition target within float noise of where the boss already stands is the freeze again");
            Assert.AreEqual(3.5f + BossBrain.RepositionBandInsetMetres, r.RepositionDistanceMetres, 1e-4f,
                "the nearest usable distance is the toll band's lower bound plus the inset that keeps the boss off the boundary");
            Assert.AreEqual(RepositionGoal.Retreat, r.Reposition, "3.75 m is further out than 3.50 m");
        }

        /// <summary>
        /// And the motor delivers it: from the frozen distance the boss actually arrives, inside a second, at a distance
        /// where a branch is selectable again. The preferred band is unchanged (2.5-4.0) and contains both endpoints -
        /// the point being that the band is no longer what decides.
        /// </summary>
        [Test]
        public void Reposition_ActuallyMovesTheBossOutOfTheFreeze()
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            PhaseRuntime phase = BossTestData.Phase2(branches);
            BranchPool pool = new BranchPool(branches.Length);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] weights = new float[branches.Length];
            RejectReason[] rejects = new RejectReason[branches.Length];
            BossRuntime rt = BossTestData.Morrowfang();

            Vector3 player = new Vector3(0f, 0f, 3.5f - 2e-7f);
            BossMotor motor = new BossMotor(rt, Vector3.zero, 0f);
            Assert.AreEqual(2.5f, motor.PreferredBandMin, 1e-4f);
            Assert.AreEqual(4.0f, motor.PreferredBandMax, 1e-4f);

            int ticksToEscape = -1;
            float startDistance = (player - motor.Position).magnitude;
            for (int tick = 0; tick < 120 && ticksToEscape < 0; tick++)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(9000 + tick);
                b.Distance = (player - motor.Position).magnitude;
                b.PlayerPosition = player;
                b.LastBranchIndex = BossTestData.Circle;
                b.LastGroupHash = branches[BossTestData.Circle].GroupHash;
                b.PrevBranchIndex = BossTestData.Circle;
                SelectionSnapshot s = b.ToSnapshot();
                SelectionResult r = BossBrain.Select(in s, phase, branches, pool, in t, new XorShift128(17u), weights, rejects);
                if (r.HasBranch) { ticksToEscape = tick; break; }
                motor.SetGoal(r.Reposition, Vector3.zero, r.RepositionDistanceMetres);
                motor.TickReposition(player, true);
            }

            float endDistance = (player - motor.Position).magnitude;
            Assert.GreaterOrEqual(ticksToEscape, 0, "the boss never became able to attack: it is still frozen (start " + startDistance
                + " m, end " + endDistance + " m after 2 s)");
            Assert.Less(ticksToEscape, 60, "escaping took longer than a second of game time: " + ticksToEscape + " ticks");
            // One tick of the 4.2 m/s motor is 0.07 m, and the freeze produced exactly 0.000 for as long as the player
            // stood still - so "it moved" is the whole claim here, not "it moved far".
            Assert.Greater(Mathf.Abs(endDistance - startDistance), 0.05f,
                "the boss attacked without having moved, so this is not the escape it looks like");
        }

        /// <summary>
        /// The general statement, not the one distance D-7 happened to film: over a sweep of starting distances across
        /// the whole arena, with an arc as the previous branch, the boss always regains the ability to attack within two
        /// seconds. A fix that only works at 3.50 m would be a number, and R-040 explicitly asks for logic.
        /// </summary>
        [Test]
        public void Reposition_EscapesFromEveryDistanceInTheArena_NotJustTheOneThatWasFilmed()
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            PhaseRuntime phase = BossTestData.Phase2(branches);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] weights = new float[branches.Length];
            RejectReason[] rejects = new RejectReason[branches.Length];
            BossRuntime rt = BossTestData.Morrowfang();
            List<string> stuck = new List<string>();
            int frozenStarts = 0;

            // 2 cm steps, because the holes this is looking for are narrow: the gap between foreclaw_rake's 3.4 m and
            // collar_toll's 3.5 m is 10 cm wide, and a coarser sweep walks straight over the defect it exists to find.
            for (int step = 0; step <= 600; step++)
            {
                float start = 0.5f + step * 0.02f;       // 0.5 m to 12.5 m in 2 cm steps
                Vector3 player = new Vector3(0f, 0f, start);
                BossMotor motor = new BossMotor(rt, Vector3.zero, 0f);
                bool selectable = false;
                bool everFrozen = false;
                for (int tick = 0; tick < 120 && !selectable; tick++)
                {
                    SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(9000 + tick);
                    b.Distance = (player - motor.Position).magnitude;
                    b.PlayerPosition = player;
                    b.LastBranchIndex = BossTestData.Circle;
                    b.LastGroupHash = branches[BossTestData.Circle].GroupHash;
                    b.PrevBranchIndex = BossTestData.Circle;
                    SelectionSnapshot s = b.ToSnapshot();
                    SelectionResult r = BossBrain.Select(in s, phase, branches, new BranchPool(branches.Length), in t, new XorShift128(17u), weights, rejects);
                    if (r.HasBranch) { selectable = true; break; }
                    everFrozen = true;
                    motor.SetGoal(r.Reposition, Vector3.zero, r.RepositionDistanceMetres);
                    motor.TickReposition(player, true);
                }
                if (everFrozen) frozenStarts++;
                if (!selectable) stuck.Add(start.ToString("0.000") + " m");
            }

            Assert.Greater(frozenStarts, 0, "no starting distance was ever unable to select, so this sweep proved nothing");
            Assert.IsEmpty(stuck, "the boss could not recover an attack within 2 s from: " + string.Join(", ", stuck));
        }

        /// <summary>
        /// The motor's own half of the rule, stated on its own: a reposition always displaces. Here the goal is one the
        /// motor considers satisfied (Approach while already inside the preferred band, with no distance asked for),
        /// which is precisely the case that used to stand still.
        /// </summary>
        [Test]
        public void Motor_NeverStandsStillWhileRepositioning()
        {
            BossRuntime rt = BossTestData.Morrowfang();
            Vector3 player = new Vector3(0f, 0f, 3.5f);
            BossMotor motor = new BossMotor(rt, Vector3.zero, 0f);
            motor.SetGoal(RepositionGoal.Approach, Vector3.zero);   // no distance: the pre-D-024 call, satisfied at 3.5 m

            Vector3 before = motor.Position;
            motor.TickReposition(player, true);
            Assert.Greater((motor.Position - before).magnitude, 1e-4f, "Reposition produced no movement at all: R-040's freeze");

            // and it stays a reposition rather than a charge: the strafe holds the distance it was already at
            for (int i = 0; i < 30; i++) motor.TickReposition(player, true);
            float distance = (player - motor.Position).magnitude;
            Assert.AreEqual(3.5f, distance, 0.35f, "the liveness fallback should orbit, not close or flee");
        }

        /// <summary>A goal with an explicit distance is honoured exactly, and stops on arrival rather than oscillating.</summary>
        [Test]
        public void Motor_WalksToTheDistanceTheBrainAskedFor()
        {
            BossRuntime rt = BossTestData.Morrowfang();
            Vector3 player = new Vector3(0f, 0f, 9f);
            BossMotor motor = new BossMotor(rt, Vector3.zero, 0f);
            motor.SetGoal(RepositionGoal.Approach, Vector3.zero, 6.25f);
            // The tolerance is the liveness strafe, not slop: once the boss ARRIVES, the goal is satisfied and the motor
            // orbits rather than standing still, which walks the radius out by step²/2r ≈ 0.4 mm per tick.
            for (int i = 0; i < 120; i++) motor.TickReposition(player, true);
            Assert.AreEqual(6.25f, (player - motor.Position).magnitude, 0.1f, "the boss did not arrive at the distance the brain named");

            motor.SetGoal(RepositionGoal.Retreat, Vector3.zero, 8.0f);
            for (int i = 0; i < 120; i++) motor.TickReposition(player, true);
            Assert.AreEqual(8.0f, (player - motor.Position).magnitude, 0.1f, "Retreat must honour the named distance too");
        }

        /// <summary>
        /// WAVE G / G2. RepositionGoal.Circle existed in the enum and no boss ever asked for it, so nothing ever
        /// checked that it circles. The rest beat asks for it, and it has two jobs: hold a radius rather than spiral
        /// out, and — when nobody names a distance — put the boss back in the band the motor documents as where it
        /// RESTS. Measured before this existed: 76% of all branches froze inside 2.0 m, against a resting band of
        /// 2.5–4.0 m, because every authored melee lunge walks the hound forward and no goal ever walked it back.
        /// </summary>
        [Test]
        public void Circle_HoldsARadiusAndReturnsToTheRestingBand()
        {
            BossRuntime rt = BossTestData.Morrowfang();
            Vector3 player = new Vector3(0f, 0f, 0f);

            // a. a named distance is held, not drifted away from
            BossMotor held = new BossMotor(rt, new Vector3(0f, 0f, -3.5f), 0f);
            held.SetGoal(RepositionGoal.Circle, Vector3.zero, 3.5f);
            float startBearing = Mathf.Atan2(held.Position.x - player.x, held.Position.z - player.z);
            for (int i = 0; i < 120; i++) held.TickReposition(player, true);
            Assert.AreEqual(3.5f, (player - held.Position).magnitude, 0.10f,
                "Circle spiralled off its named radius; a pure tangent walks the radius out every tick");
            float endBearing = Mathf.Atan2(held.Position.x - player.x, held.Position.z - player.z);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(startBearing * Mathf.Rad2Deg, endBearing * Mathf.Rad2Deg)), 30f,
                "Circle did not actually change the bearing, so the next attack still comes from the same side");

            // b. with no distance named, it returns to the motor's own resting band from inside it
            BossMotor crept = new BossMotor(rt, new Vector3(0f, 0f, -0.9f), 0f);
            crept.SetGoal(RepositionGoal.Circle, Vector3.zero);
            for (int i = 0; i < 120; i++) crept.TickReposition(player, true);
            float d = (player - crept.Position).magnitude;
            Assert.GreaterOrEqual(d, crept.PreferredBandMin - 0.10f, "the hound stayed nose-to-nose through its own rest beat");
            Assert.LessOrEqual(d, crept.PreferredBandMax + 0.10f, "the rest beat is a circle, not a retreat");

            // c. and from outside it, it comes back in rather than orbiting at range
            BossMotor far = new BossMotor(rt, new Vector3(0f, 0f, -9f), 0f);
            far.SetGoal(RepositionGoal.Circle, Vector3.zero);
            for (int i = 0; i < 180; i++) far.TickReposition(player, true);
            float df = (player - far.Position).magnitude;
            Assert.LessOrEqual(df, far.PreferredBandMax + 0.10f, "the rest beat left the hound parked out of every band");
        }

        /// <summary>
        /// The sweep alternates, so two rests in a row do not read as one long circle in one direction — but only on
        /// ENTRY to Circle, because Reposition re-issues its goal on every tick and a per-tick flip would be a vibration
        /// rather than a pace.
        /// </summary>
        [Test]
        public void Circle_AlternatesItsDirectionBetweenRestsAndNotWithinOne()
        {
            BossRuntime rt = BossTestData.Morrowfang();
            Vector3 player = Vector3.zero;
            BossMotor motor = new BossMotor(rt, new Vector3(0f, 0f, -3.0f), 0f);

            float first = SweptDegrees(motor, player, RepositionGoal.Circle);
            float again = SweptDegrees(motor, player, RepositionGoal.Circle);          // re-issued, same goal: same way
            motor.SetGoal(RepositionGoal.Approach, Vector3.zero, 3.0f);                 // leave Circle
            float third = SweptDegrees(motor, player, RepositionGoal.Circle);           // re-entered: the other way

            Assert.Greater(Mathf.Abs(first), 5f, "the first rest barely moved");
            Assert.Greater(first * again, 0f, "re-issuing the same Circle goal reversed the sweep mid-rest");
            Assert.Less(first * third, 0f, "two separate rests swept the same way; the pace never alternates");
        }

        private static float SweptDegrees(BossMotor motor, Vector3 player, RepositionGoal goal)
        {
            motor.SetGoal(goal, Vector3.zero, 3.0f);
            Vector3 a = motor.Position - player;
            for (int i = 0; i < 40; i++) motor.TickReposition(player, true);
            Vector3 b = motor.Position - player;
            return Mathf.DeltaAngle(Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg);
        }

        /// <summary>
        /// The brain still draws exactly one RNG value on the reposition path (A4 §4: one draw per decision, so any
        /// decision replays offline). The new distance search must not touch the stream.
        /// </summary>
        [Test]
        public void RepositionPath_StillDrawsExactlyOneRandomValue()
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            PhaseRuntime phase = BossTestData.Phase2(branches);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] weights = new float[branches.Length];
            RejectReason[] rejects = new RejectReason[branches.Length];

            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(9000);
            b.Distance = 3.5f - 2e-7f;
            b.LastBranchIndex = BossTestData.Circle;
            b.LastGroupHash = branches[BossTestData.Circle].GroupHash;
            SelectionSnapshot s = b.ToSnapshot();

            // XorShift128 is a struct: it must be boxed ONCE and read through the same reference the brain mutated,
            // or this test measures a copy that never moved.
            ICombatRng rng = new XorShift128(31u);
            XorShift128 reference = new XorShift128(31u);
            SelectionResult r = BossBrain.Select(in s, phase, branches, new BranchPool(branches.Length), in t, rng, weights, rejects);
            Assert.IsFalse(r.HasBranch);
            reference.NextFloat01();
            Assert.AreEqual(reference.State, rng.State, "the reposition path consumed a different number of RNG draws: replays would desync");
            Assert.AreEqual(r.RngStateBefore, new XorShift128(31u).State, "the audited pre-draw state is not the state the draw was taken from");
        }
    }
}
