// Bellwrought.Tests.EditMode.Bosses.Morrowfang — Wave D, D-6. Every authored Morrowfang step must resolve to a Combat
// AttackDefinition (SHARED_CONTRACTS §8), the definition must carry the authored numbers, and its single active window
// must be exactly the window the BossStateMachine opens. A definition whose window disagreed with the machine's would
// give the fight two schedules for one swing, which is the class of bug this whole lane exists to remove.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangAttackDefinitionTests
    {
        private BossDefinition _boss;
        private List<BranchDefinition> _branches;
        private PhaseDefinition _phaseOne;
        private PhaseDefinition _phaseTwo;
        private BossRuntime _runtime;
        private BossAttackBundle _bundle;
        private AttackDefinition[] _attacks;

        [SetUp]
        public void SetUp()
        {
            _boss = MorrowfangDataBuilder.BuildInMemory(out _branches, out _phaseOne, out _phaseTwo);
            List<string> problems = new List<string>();
            _runtime = _boss.ToRuntime(problems);
            Assert.IsNotNull(_runtime, "the Morrowfang data did not validate:\n" + string.Join("\n", problems));
            _bundle = MorrowfangAttackDefinitions.Build(_runtime);
            _attacks = _bundle.Steps;
        }

        [TearDown]
        public void TearDown()
        {
            BossAttackFactory.Destroy(_bundle);
            for (int i = 0; i < _branches.Count; i++) Object.DestroyImmediate(_branches[i]);
            Object.DestroyImmediate(_phaseOne);
            Object.DestroyImmediate(_phaseTwo);
            Object.DestroyImmediate(_boss);
        }

        [Test]
        public void EveryAuthoredStep_HasADefinitionWithItsAuthoredNumbers()
        {
            List<string> missing = new List<string>();
            int steps = 0;
            for (int b = 0; b < _runtime.Branches.Length; b++)
            {
                BranchRuntime branch = _runtime.Branches[b];
                MorrowfangBranch row = MorrowfangAttackTable.Find(branch.Id);
                Assert.IsNotNull(row, branch.Id + " has no authored row");
                for (int i = 0; i < branch.Steps.Length; i++)
                {
                    StepRuntime step = branch.Steps[i];
                    steps++;
                    AttackDefinition def = Find(step.AttackIdHash);
                    if (def == null) { missing.Add(step.AttackId + ": no AttackDefinition, so this step can never hit"); continue; }
                    MorrowfangStep authored = row.Steps[i];
                    if (!Mathf.Approximately(def.HealthDamage, authored.Damage)) missing.Add(step.AttackId + ": damage " + def.HealthDamage + " != authored " + authored.Damage);
                    if (authored.Guardable && !Mathf.Approximately(def.GuardPressure, authored.GuardPressure))
                        missing.Add(step.AttackId + ": guard pressure " + def.GuardPressure + " != authored " + authored.GuardPressure);
                    if (def.Guardable != authored.Guardable) missing.Add(step.AttackId + ": guardable " + def.Guardable + " != authored " + authored.Guardable);
                    if (def.Deflectable != authored.Deflectable) missing.Add(step.AttackId + ": deflectable " + def.Deflectable + " != authored " + authored.Deflectable);
                    if (def.InterruptClass != authored.InterruptClass) missing.Add(step.AttackId + ": interrupt " + def.InterruptClass + " != authored " + authored.InterruptClass);
                    if (def.BreakDamage != 0f) missing.Add(step.AttackId + ": bosses deal no Break to the player (D-009)");
                }
            }
            Assert.IsEmpty(missing, string.Join("\n", missing));
            Assert.AreEqual(steps, _attacks.Length, "one definition per authored step, no more");
        }

        [Test]
        public void EveryWindow_IsExactlyTheWindowTheStateMachineOpens()
        {
            List<string> wrong = new List<string>();
            for (int b = 0; b < _runtime.Branches.Length; b++)
            {
                BranchRuntime branch = _runtime.Branches[b];
                for (int i = 0; i < branch.Steps.Length; i++)
                {
                    StepRuntime step = branch.Steps[i];
                    AttackDefinition def = Find(step.AttackIdHash);
                    if (def == null) continue;
                    int machineTicks = step.ActiveEndTicks - step.ActiveStartTicks;
                    if (def.ActiveWindowCount != 1) { wrong.Add(step.AttackId + ": " + def.ActiveWindowCount + " windows, expected 1"); continue; }
                    if (def.ActiveStartTick(0) != 0) wrong.Add(step.AttackId + ": window starts at local tick " + def.ActiveStartTick(0) + ", not 0");
                    if (def.ActiveEndTick(0) != machineTicks)
                        wrong.Add(step.AttackId + ": window is " + def.ActiveEndTick(0) + " ticks, the machine holds it open for " + machineTicks);
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void EveryTrack_IsSynthesizedPlaceholderGeometryAndSaysSo()
        {
            for (int i = 0; i < _attacks.Length; i++)
            {
                AttackDefinition def = _attacks[i];
                HitShapeTrack track = def.HitShapes;
                Assert.IsNotNull(track, def.Id + " has no hit shapes");
                if (track.IsEmpty)
                {
                    // Allowed for exactly one shape of step: one whose damage volume is the thing it SPAWNS (D-7). The
                    // hazard is asserted separately, so "empty" here still cannot mean "cannot hit" and go unnoticed.
                    Assert.IsNotNull(_bundle.Hazards[i], def.Id + " has an empty track and spawns nothing, so it can never hit");
                    continue;
                }
                Assert.AreEqual(HitShapeSource.Synthesized, track.Source,
                    def.Id + " claims baked geometry; Morrowfang has no clips and the shipping validator must be able to refuse this");
                Assert.IsTrue(def.HasTag("placeholder-hit-geometry"), def.Id + " does not declare that its geometry is a placeholder");
                string problem;
                Assert.IsTrue(track.Validate(def.ActiveStartTick(0), def.ActiveEndTick(0), out problem), def.Id + ": " + problem);
                Assert.Greater(track.BoundingRadius, MorrowfangTuning.BodyRadius,
                    def.Id + " cannot reach past the boss's own body, so it could never touch anything");
            }
        }

        // ---------------------------------------------------------------- D-7: the shapes, and what they leave behind

        /// <summary>
        /// D-7. D-6 gave every step of every boss ONE shape - a frontal capsule reaching bodyRadius + 1 m from the chest -
        /// and the measurement that followed found four of eleven branches unable to produce a HitRequest anywhere inside
        /// their own engagement band. This asserts the shapes are per-step again: a bite is not a ring, a rake is not a
        /// landing, and nothing is left carrying the framework default.
        /// </summary>
        [Test]
        public void EveryStep_CarriesAShapeChosenForThatStep_NotOneShapeForAll()
        {
            float defaultReach = MorrowfangTuning.BodyRadius + BossHitVolume.DefaultReachBeyondBodyMetres + BossHitVolume.DefaultCapsuleRadiusMetres;
            List<string> wrong = new List<string>();
            HashSet<string> distinct = new HashSet<string>();
            for (int i = 0; i < _attacks.Length; i++)
            {
                AttackDefinition def = _attacks[i];
                HitShapeTrack track = def.HitShapes;
                distinct.Add(track.ChainLength + ":" + track.BoundingRadius.ToString("0.000"));
                if (track.ChainLength == 1 && Mathf.Abs(track.BoundingRadius - defaultReach) < 1e-3f)
                    wrong.Add(def.Id + " still carries the framework one-shape placeholder (bounding radius " + track.BoundingRadius + ")");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
            Assert.GreaterOrEqual(distinct.Count, 5,
                _attacks.Length + " steps share " + distinct.Count + " shapes; a bite, a rake, a landing, a charge, a chain and a volley are not one shape");
        }

        /// <summary>
        /// The tolls and the shard volley leave a volume behind that outlives their own 0.06-0.08 s window. Without it
        /// they measured ZERO HitRequests at every point of their 3.5-12 m band, because the thing that has to reach the
        /// player is not attached to the boss any more. The spawned volume carries the step's own numbers and its own life.
        /// </summary>
        [Test]
        public void TheTollsAndTheShards_LeaveAVolumeBehindThatOutlivesTheirWindow()
        {
            string[] expected =
            {
                MorrowfangIds.CollarTollRingOne, MorrowfangIds.CollarTollRingTwo,
                MorrowfangIds.BrokenTollRingOne, MorrowfangIds.BrokenTollShards, MorrowfangIds.BrokenTollRingTwo,
            };
            List<string> problems = new List<string>();
            int withHazard = 0;
            for (int i = 0; i < _bundle.Count; i++)
            {
                AttackDefinition step = _bundle.Steps[i];
                AttackDefinition hazard = _bundle.Hazards[i];
                bool shouldHave = System.Array.IndexOf(expected, step.Id) >= 0;
                if (shouldHave && hazard == null) { problems.Add(step.Id + " spawns nothing, so its reach stops at the boss"); continue; }
                if (!shouldHave && hazard != null) { problems.Add(step.Id + " spawns a volume nobody authored"); continue; }
                if (hazard == null) continue;
                withHazard++;
                if (hazard.IdHash != step.IdHash) problems.Add(step.Id + ": the spawned volume must answer to the step that threw it");
                if (!Mathf.Approximately(hazard.HealthDamage, step.HealthDamage)) problems.Add(step.Id + ": the spawned volume carries different damage");
                if (hazard.Deflectable != step.Deflectable) problems.Add(step.Id + ": the spawned volume carries different deflect rules");
                if (!hazard.HasTag("placeholder-hit-geometry")) problems.Add(step.Id + ": the spawned volume does not declare placeholder geometry");
                if (hazard.HitShapes.Source != HitShapeSource.Synthesized) problems.Add(step.Id + ": the spawned volume claims baked geometry");
                if (_bundle.HazardTicks[i] <= step.ActiveEndTick(0))
                    problems.Add(step.Id + ": the spawned volume lives " + _bundle.HazardTicks[i] + " ticks, no longer than the window that threw it");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.AreEqual(expected.Length, withHazard, "exactly the two tolls rings and the shard volley leave something behind");
        }

        /// <summary>
        /// The ring is the reach: it must cross its authored maximum radius (A4 section 5.1, "9 m/s to 8.5 m") inside its
        /// own life, and its collision must stay under the art (SHARED_CONTRACTS section 4, spec 15.9).
        /// </summary>
        [Test]
        public void TheRing_CrossesItsAuthoredRadiusWithinItsLife_AndStaysUnderTheArt()
        {
            int index = -1;
            for (int i = 0; i < _bundle.Count; i++) if (_bundle.Steps[i].Id == MorrowfangIds.CollarTollRingOne) index = i;
            Assert.GreaterOrEqual(index, 0, "collar toll ring one has no definition");
            AttackDefinition ring = _bundle.Hazards[index];
            Assert.IsNotNull(ring);
            float reached = MorrowfangAttackDefinitions.RingStartRadiusMetres
                + MorrowfangAttackTable.RingSpeedMetresPerSecond * ((_bundle.HazardTicks[index] - 1) * Sim.FixedDelta);
            Assert.GreaterOrEqual(reached + 0.2f, MorrowfangAttackTable.RingMaxRadiusMetres,
                "the ring life ends " + (MorrowfangAttackTable.RingMaxRadiusMetres - reached) + " m short of its authored 8.5 m");
            Assert.GreaterOrEqual(ring.HitShapes.BoundingRadius, MorrowfangAttackTable.RingMaxRadiusMetres - 0.3f,
                "the ring geometry never reaches its authored radius");
            Assert.LessOrEqual(MorrowfangAttackTable.RingCollisionThicknessMetres, 0.8f * MorrowfangAttackTable.RingArtThicknessMetres,
                "ring collision must stay under 0.8x the art (SHARED_CONTRACTS section 4)");
            Assert.LessOrEqual(MorrowfangAttackDefinitions.ShardCollisionRadiusMetres, 0.8f * MorrowfangAttackDefinitions.ShardArtRadiusMetres,
                "shard collision must stay under 0.8x the art (SHARED_CONTRACTS section 4)");
        }

        /// <summary>Spec 15.9 caps an ordinary boss at 90 hostile projectiles; the whole Phase Two volley is twelve.</summary>
        [Test]
        public void TheShardVolley_FitsTheProjectileCap()
        {
            int total = 0;
            for (int i = 0; i < _bundle.Count; i++) total += _bundle.HazardProjectiles[i];
            Assert.AreEqual(MorrowfangAttackDefinitions.ShardLanes * MorrowfangAttackDefinitions.ShardsPerLane, total,
                "3 lanes x 4 shards is the only projectile Morrowfang authors");
            Assert.LessOrEqual(total, 90, "spec 15.9 caps an ordinary boss at 90 hostile projectiles");
        }

        private AttackDefinition Find(int idHash)
        {
            for (int i = 0; i < _attacks.Length; i++) if (_attacks[i].IdHash == idHash) return _attacks[i];
            return null;
        }
    }
}
