// QA_MATRIX E01 (AttackTimelineTests) + A3 §10.2 EM_AttackTimeline_*: every definition compiled from attacks.json passes
// V-4..V-20, renamed/shortened clips fail V-1/V-2, and the 34 rows (32 weapon moves + dodge + phial) pin the spec numbers.
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class AttackTimelineTests
    {
        private struct Row
        {
            public string Id; public float Dmg, DmgMax, Brk, BrkMax, Sta, WindUp, ActiveStart, ActiveEnd, Recovery, ComboStart, ComboEnd;
            public Row(string id, float dmg, float dmgMax, float brk, float brkMax, float sta, float windUp, float aStart, float aEnd, float recovery, float cStart, float cEnd)
            { Id = id; Dmg = dmg; DmgMax = dmgMax; Brk = brk; BrkMax = brkMax; Sta = sta; WindUp = windUp; ActiveStart = aStart; ActiveEnd = aEnd; Recovery = recovery; ComboStart = cStart; ComboEnd = cEnd; }
        }

        /// <summary>Spec columns only (ATTACK_CATALOG / BALANCE §6.2–6.4; charged rows list min/max and the release-relative active window from A3 §4.4).</summary>
        private static readonly Row[] Spec =
        {
            new Row("vigil.light1", 22, 0, 18, 0, 14, 0.16f, 0.21f, 0.32f, 0.58f, 0.34f, 0.52f),
            new Row("vigil.light2", 25, 0, 21, 0, 15, 0.18f, 0.24f, 0.36f, 0.64f, 0.38f, 0.57f),
            new Row("vigil.light3", 33, 0, 34, 0, 19, 0.24f, 0.31f, 0.45f, 0.88f, 0, 0),
            new Row("vigil.heavy", 50, 0, 60, 0, 27, 0.48f, 0.53f, 0.67f, 1.16f, 0, 0),
            new Row("vigil.charged", 72, 88, 86, 112, 35, 0.16f, 0.16f, 0.30f, 1.25f, 0, 0),
            new Row("vigil.dodgeattack", 29, 0, 25, 0, 17, 0.12f, 0.16f, 0.27f, 0.56f, 0, 0),
            new Row("vigil.counter", 42, 0, 58, 0, 20, 0.20f, 0.25f, 0.38f, 0.74f, 0, 0),
            new Row("vigil.utility", 6, 0, 46, 0, 15, 0.10f, 0.13f, 0.20f, 0.50f, 0, 0),
            new Row("vigil.art.stance", 0, 0, 0, 0, 0, 0, 0, 0, 1.00f, 0, 0),
            new Row("vigil.art.deflectcut", 78, 0, 115, 0, 0, 0.10f, 0.14f, 0.30f, 0.85f, 0, 0),
            new Row("vigil.art.timeoutcut", 42, 0, 35, 0, 0, 0.14f, 0.18f, 0.32f, 0.80f, 0, 0),
            new Row("maul.light1", 31, 0, 35, 0, 20, 0.24f, 0.31f, 0.45f, 0.78f, 0.47f, 0.66f),
            new Row("maul.light2", 36, 0, 42, 0, 22, 0.28f, 0.36f, 0.53f, 0.88f, 0.56f, 0.74f),
            new Row("maul.light3", 49, 0, 68, 0, 27, 0.36f, 0.45f, 0.60f, 1.14f, 0, 0),
            new Row("maul.heavy", 70, 0, 96, 0, 34, 0.68f, 0.73f, 0.91f, 1.48f, 0, 0),
            new Row("maul.charged", 96, 118, 135, 170, 44, 0.18f, 0.18f, 0.32f, 1.55f, 0, 0),
            new Row("maul.dodgeattack", 42, 0, 48, 0, 22, 0.16f, 0.20f, 0.33f, 0.66f, 0, 0),
            new Row("maul.counter", 61, 0, 92, 0, 27, 0.26f, 0.31f, 0.46f, 0.92f, 0, 0),
            new Row("maul.utility", 9, 0, 58, 0, 18, 0.09f, 0.12f, 0.19f, 0.48f, 0, 0),
            new Row("maul.art.leap", 0, 0, 0, 0, 0, 0, 0, 0, 0.65f, 0, 0),
            new Row("maul.art.land", 104, 0, 180, 0, 0, 0, 0, 0.05f, 1.60f, 0, 0),
            new Row("glaive.light1", 20, 0, 15, 0, 13, 0.14f, 0.20f, 0.30f, 0.52f, 0.31f, 0.46f),
            new Row("glaive.light2", 24, 0, 19, 0, 14, 0.17f, 0.23f, 0.36f, 0.60f, 0.37f, 0.54f),
            new Row("glaive.light3", 31, 0, 29, 0, 18, 0.22f, 0.29f, 0.47f, 0.82f, 0, 0),
            new Row("glaive.heavy", 46, 0, 48, 0, 25, 0.44f, 0.51f, 0.72f, 1.04f, 0, 0),
            new Row("glaive.charged", 66, 82, 70, 94, 33, 0.14f, 0.14f, 0.30f, 1.20f, 0, 0),
            new Row("glaive.dodgeattack", 28, 0, 21, 0, 16, 0.12f, 0.16f, 0.30f, 0.58f, 0, 0),
            new Row("glaive.counter", 38, 0, 52, 0, 20, 0.22f, 0.27f, 0.40f, 0.80f, 0, 0),
            new Row("glaive.utility", 5, 0, 30, 0, 14, 0.12f, 0.15f, 0.24f, 0.62f, 0, 0),
            new Row("glaive.art.part1", 34, 0, 30, 0, 38, 0.16f, 0.20f, 0.30f, 0.44f, 0, 0),
            new Row("glaive.art.part2", 39, 0, 34, 0, 0, 0.14f, 0.18f, 0.34f, 0.48f, 0, 0),
            new Row("glaive.art.part3", 52, 0, 64, 0, 0, 0.18f, 0.22f, 0.36f, 0.90f, 0, 0),
            // Wave H: dodge stamina 22 -> 10. Ten is 10% of the 100 bar and buys ten consecutive rolls from full, both
            // DS3's own figures. Wave J: the clip 0.62 -> 0.70 s, DS3's own 42-tick period, so the roll has room to be
            // an actual revolution rather than a crouch-and-slide.
            new Row("player.dodge", 0, 0, 0, 0, 10, 0, 0, 0, 0.70f, 0, 0),
            new Row("player.phial", 0, 0, 0, 0, 0, 0, 0, 0, 1.15f, 0, 0),
        };

        [Test]
        public void EM_AttackTimeline_AllPlayerDefinitionsValidate()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            List<string> problems = new List<string>();
            AttackValidator.ValidateCatalog(cat, problems);
            Assert.AreEqual(0, problems.Count, "catalog problems:\n" + string.Join("\n", problems));
            Assert.AreEqual(34, cat.Attacks.Count, "32 weapon rows + player.dodge + player.phial");
            Assert.AreEqual(3, cat.Weapons.Count);
        }

        [Test]
        public void EM_AttackTimeline_WeaponFeelIsPerWeaponAndCapped()
        {
            // Critic cycle 1 defect 11: "hit-stop and impulse identical per class across weapons". They now differ per
            // weapon — Grave Maul heaviest, Thorn Glaive between, Vigil Blade lightest — inside the spec §24.8 caps
            // (light 0.20, heavy 0.38, Art 0.60 trauma; hit-stop ≤ Sim.MaxHitStopSeconds 0.14 s), which the validator
            // enforces per impulse category in EM_AttackTimeline_AllPlayerDefinitionsValidate.
            CombatCatalog cat = CombatHarness.SharedCatalog;
            string[][] classes =
            {
                new[] { "vigil.light1", "glaive.light1", "maul.light1" },
                new[] { "vigil.light2", "glaive.light2", "maul.light2" },
                new[] { "vigil.light3", "glaive.light3", "maul.light3" },
                new[] { "vigil.heavy", "glaive.heavy", "maul.heavy" },
                new[] { "vigil.charged", "glaive.charged", "maul.charged" },
                new[] { "vigil.dodgeattack", "glaive.dodgeattack", "maul.dodgeattack" },
                new[] { "vigil.counter", "glaive.counter", "maul.counter" },
                new[] { "vigil.utility", "glaive.utility", "maul.utility" },
            };
            for (int c = 0; c < classes.Length; c++)
            {
                AttackDefinition light = cat.Find(classes[c][0]);
                AttackDefinition mid = cat.Find(classes[c][1]);
                AttackDefinition heavy = cat.Find(classes[c][2]);
                Assert.IsNotNull(light, classes[c][0]); Assert.IsNotNull(mid, classes[c][1]); Assert.IsNotNull(heavy, classes[c][2]);
                string what = classes[c][0] + " < " + classes[c][1] + " < " + classes[c][2];
                Assert.Less(light.HitStopSeconds, mid.HitStopSeconds, "hit-stop " + what);
                Assert.Less(mid.HitStopSeconds, heavy.HitStopSeconds, "hit-stop " + what);
                Assert.Less(light.CameraImpulse, mid.CameraImpulse, "impulse " + what);
                Assert.Less(mid.CameraImpulse, heavy.CameraImpulse, "impulse " + what);
            }
            // and no row exceeds its §24.8 category cap or the hit-stop ceiling
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                if (d.Owner != AttackOwner.Player) continue;
                Assert.LessOrEqual(d.HitStopSeconds, Sim.MaxHitStopSeconds + 1e-5f, d.Id + " hit-stop over the ceiling");
                Assert.LessOrEqual(d.CameraImpulse, cat.Rules.ImpulseCap(d.ImpulseCategory) + 1e-5f,
                    d.Id + " impulse over the §24.8 cap for category " + d.ImpulseCategory);
            }
        }

        [Test]
        public void Validate_EventTimesInsideImportedClipDuration()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            List<string> problems = new List<string>();
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                // authored clip length == recoveryEnd until B4's clips land; V-4 holds with equality
                AttackValidator.ValidateClip(d, d.ClipName, d.ExpectedClipLength, d.ExpectedClipHash, problems);
            }
            Assert.AreEqual(0, problems.Count, string.Join("\n", problems));
        }

        [Test]
        public void Timeline_EventsWithinClip()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                for (int w = 0; w < d.ActiveWindowCount; w++)
                {
                    Assert.LessOrEqual(d.ActiveWindow(w).end, d.RecoveryEnd + 1e-4f, d.Id + " window " + w);
                    Assert.LessOrEqual(d.ActiveEndTick(w), d.Ticks.RecoveryEnd, d.Id + " window ticks " + w);
                }
                // A cancel window may run to the END of recovery, and for a fully charged attack that is recoveryEndMax,
                // not recoveryEnd (AttackValidator V-15 uses the same bound: "late recovery of a full charge is cancelable too").
                float cancelBound = d.RecoveryEndMax > d.RecoveryEnd ? d.RecoveryEndMax : d.RecoveryEnd;
                for (int c = 0; c < d.CancelWindowCount; c++) Assert.LessOrEqual(d.CancelWindowAt(c).end, cancelBound + 1e-4f, d.Id + " cancel " + c);
                Assert.LessOrEqual(d.Ticks.LastActiveEnd, d.HitShapes.IsEmpty ? int.MaxValue : d.HitShapes.SampleCount, d.Id + " track covers active");
            }
        }

        [Test]
        public void EM_AttackTimeline_ShortenedClipFails()
        {
            AttackDefinition d = CombatHarness.SharedCatalog.Find("vigil.light1");
            List<string> problems = new List<string>();
            AttackValidator.ValidateClip(d, d.ClipName, d.ExpectedClipLength - 0.10f, d.ExpectedClipHash, problems);
            Assert.IsTrue(problems.Count >= 1, "a shortened clip must fail");
            Assert.IsTrue(problems[0].Contains("V-1") && problems[0].Contains("clip length changed"), problems[0]);
        }

        [Test]
        public void EM_AttackTimeline_RenamedClipFails()
        {
            AttackDefinition d = CombatHarness.SharedCatalog.Find("vigil.light1");
            List<string> problems = new List<string>();
            AttackValidator.ValidateClip(d, d.ClipName + "_renamed", d.ExpectedClipLength, d.ExpectedClipHash, problems);
            Assert.IsTrue(problems.Count >= 1);
            Assert.IsTrue(problems[0].Contains("V-2") && problems[0].Contains("renamed"), problems[0]);
            // a differing hash (re-authored curves) also fails even with the same name and length
            AttackDefinition h = ScriptableObjectClone(d, "deadbeef");
            problems.Clear();
            AttackValidator.ValidateClip(h, h.ClipName, h.ExpectedClipLength, "00000000", problems);
            Assert.IsTrue(problems.Count >= 1 && problems[0].Contains("hash"), string.Join("\n", problems));
        }

        private static AttackDefinition ScriptableObjectClone(AttackDefinition source, string hash)
        {
            AttackDefinition d = UnityEngine.ScriptableObject.CreateInstance<AttackDefinition>();
            CatalogAttack row = null;
            CatalogFile file = CombatHarness.SharedCatalog.File;
            for (int i = 0; i < file.attacks.Length; i++) if (file.attacks[i].id == source.Id) row = file.attacks[i];
            d.Apply(row);
            d.SetHitShapes(source.HitShapes, source.ExpectedClipLength, hash);
            return d;
        }

        [Test]
        public void EM_AttackTimeline_SpecValuesMatch()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            List<string> mismatches = new List<string>();
            for (int i = 0; i < Spec.Length; i++)
            {
                Row r = Spec[i];
                AttackDefinition d = cat.Find(r.Id);
                if (d == null) { mismatches.Add(r.Id + ": missing"); continue; }
                Check(mismatches, r.Id, "damage", r.Dmg, d.HealthDamage);
                Check(mismatches, r.Id, "damageMax", r.DmgMax, d.HealthDamageMax);
                Check(mismatches, r.Id, "break", r.Brk, d.BreakDamage);
                Check(mismatches, r.Id, "breakMax", r.BrkMax, d.BreakDamageMax);
                Check(mismatches, r.Id, "stamina", r.Sta, d.StaminaCost);
                Check(mismatches, r.Id, "windUp", r.WindUp, d.WindUpEnd);
                if (r.ActiveEnd > 0f)
                {
                    if (d.ActiveWindowCount == 0) mismatches.Add(r.Id + ": no active window");
                    else
                    {
                        Check(mismatches, r.Id, "activeStart", r.ActiveStart, d.ActiveWindow(0).start);
                        Check(mismatches, r.Id, "activeEnd", r.ActiveEnd, d.ActiveWindow(0).end);
                    }
                }
                Check(mismatches, r.Id, "recovery", r.Recovery, d.RecoveryEnd);
                Check(mismatches, r.Id, "comboStart", r.ComboStart, d.ComboWindowStart);
                Check(mismatches, r.Id, "comboEnd", r.ComboEnd, d.ComboWindowEnd);
            }
            Assert.AreEqual(0, mismatches.Count, string.Join("\n", mismatches));
            // weapon modifiers (BALANCE §6.1)
            WeaponDefinition vigil = cat.Weapon(WeaponId.VigilBlade), maul = cat.Weapon(WeaponId.GraveMaul), glaive = cat.Weapon(WeaponId.ThornGlaive);
            Assert.AreEqual(1.00f, vigil.MoveSpeedMultiplier, 1e-5f); Assert.AreEqual(1.00f, vigil.DodgeDistanceMultiplier, 1e-5f); Assert.AreEqual(1.00f, vigil.GuardStability, 1e-5f); Assert.AreEqual(1.00f, vigil.BreakMultiplier, 1e-5f);
            // Wave F (F-3, motion half): the move/dodge spread was 1.00 / 0.96 / 1.03 and 1.00 / 0.94 / 1.05 - +/-3.5%
            // and +/-5%, under the ~5-10% at which a speed difference is perceived at all. Widened, signs unchanged.
            Assert.AreEqual(0.88f, maul.MoveSpeedMultiplier, 1e-5f); Assert.AreEqual(0.82f, maul.DodgeDistanceMultiplier, 1e-5f); Assert.AreEqual(1.10f, maul.GuardStability, 1e-5f); Assert.AreEqual(1.32f, maul.BreakMultiplier, 1e-5f);
            Assert.AreEqual(1.08f, glaive.MoveSpeedMultiplier, 1e-5f); Assert.AreEqual(1.12f, glaive.DodgeDistanceMultiplier, 1e-5f); Assert.AreEqual(0.82f, glaive.GuardStability, 1e-5f); Assert.AreEqual(0.90f, glaive.BreakMultiplier, 1e-5f);
            Assert.AreEqual(0.65f, vigil.CounterWindowSeconds, 1e-5f); Assert.AreEqual(0.70f, maul.CounterWindowSeconds, 1e-5f);
            // charge thresholds (spec §13)
            Assert.AreEqual(0.80f, cat.Find("vigil.charged").ChargeThreshold, 1e-5f); Assert.AreEqual(1.45f, cat.Find("vigil.charged").FullCharge, 1e-5f);
            Assert.AreEqual(1.00f, cat.Find("maul.charged").ChargeThreshold, 1e-5f); Assert.AreEqual(1.75f, cat.Find("maul.charged").FullCharge, 1e-5f);
            Assert.AreEqual(0.78f, cat.Find("glaive.charged").ChargeThreshold, 1e-5f); Assert.AreEqual(1.40f, cat.Find("glaive.charged").FullCharge, 1e-5f);
            // player baseline (BALANCE §1–§4)
            PlayerBaselineDefinition p = cat.Player;
            Assert.AreEqual(100f, p.MaxHealth); Assert.AreEqual(100f, p.MaxStamina); Assert.AreEqual(100f, p.MaxToll); Assert.AreEqual(3, p.Phials);
            Assert.AreEqual(4.65f, p.BaseMoveSpeed, 1e-5f); Assert.AreEqual(34f, p.Acceleration); Assert.AreEqual(46f, p.Deceleration);
            Assert.AreEqual(900f, p.FacingSpeedFree); Assert.AreEqual(660f, p.FacingSpeedLocked);
            // The regen DELAY is the economy, not the rate, and it is not a number of its own: it is whatever clears the
            // roll's PERIOD, so that a chained roll refunds exactly nothing. Wave H set 38 against a 37-tick roll;
            // Wave J moved the period to DS3's own 42, so the delay followed to 43. Leaving it at 38 would have
            // refunded 2.7 stamina a roll. Regen itself is UNCHANGED at 40/s. BALANCE §2b, Docs/WaveJ/J1_ROLL.md.
            Assert.AreEqual(40f, p.StaminaRegen); Assert.AreEqual(10f, p.GuardedStaminaRegen); Assert.AreEqual(43, p.RegenDelayTicks); Assert.AreEqual(63, p.ExhaustionDelayTicks);
            // Wave H put the window's START on tick 0 — DS3's roll is invulnerable the instant it begins, before the
            // body has visibly moved, and Wave G's animation-read authority was the wrong authority. Wave J then moved
            // the PERIOD to DS3's own 42 ticks, because Joel played Wave H and said "The rolls dont feel great still.
            // I want to really ROLL": that is about the BODY, and the clip needed room to be an actual revolution
            // rather than a crouch-and-slide. The COUNT is not chosen either time — it falls out of holding the
            // 16-tick naked tail, which is a reaction-time quantity (267 ms is inside human reaction, so you cannot
            // react out of a roll you threw away) and therefore does not scale with clip length: 42 - 16 = 26, which
            // is DS3's own count. Period, count and tail now all match the source.
            // Roll cost 10 = 10% of the bar, and ten consecutive rolls from full — both DS3's own figures.
            Assert.AreEqual(10f, p.DodgeStamina); Assert.AreEqual(42, p.DodgeDurationTicks); Assert.AreEqual(0, p.DodgeIFrameStartTick); Assert.AreEqual(26, p.DodgeIFrameEndTick);
            Assert.AreEqual(26, p.DodgeAttackEarliestTick, "the dodge attack still opens exactly where the i-frames close (spec §13.2, BALANCE §2)");
            // Travel did NOT move with the period: Wave J lengthened the clip, not the escape, so the last 13 ticks are
            // a stationary rise and 98.7% of the 2.58 m is now inside the i-frames (was 87.3%).
            Assert.AreEqual(2.58f, p.DodgeTravelMetres, 1e-5f); Assert.AreEqual(10, p.DodgeBufferTicks); Assert.AreEqual(42, p.DodgeLateCancelTick);
            Assert.AreEqual(2f, p.DodgeEaseExponent, 1e-5f, "dodgeEaseExponent is authored and now drives MotionSpec.Progress");
            Assert.AreEqual(0.55f, p.ExhaustedMoveSpeedScale, 1e-5f, "exhaustion has a physical consequence");
            // Wave J: the payoff moves 47 -> 24 ticks (0.78 -> 0.40 s); the COMMITMENT does not move. Measured across
            // all 30 player rows the kit pays out at a mean fraction of 0.310 and a maximum of 0.493; the phial paid at
            // 0.678, the latest in the game by 1.37x the maximum, which is the "drinking is a little slow" Joel felt.
            // Duration stays 69 ticks because that is the Medium punish band (73-78) and shortening it would move the
            // heal into the Light band — i.e. make it safer, which is a different change from making it feel quicker.
            Assert.AreEqual(69, p.PhialDurationTicks); Assert.AreEqual(24, p.PhialApplyTick); Assert.AreEqual(42f, p.PhialHeal); Assert.AreEqual(0.35f, p.PhialMoveSpeedScale, 1e-5f);
            Assert.AreEqual(69, p.GuardBreakTicks);
            CombatRulesDefinition rules = cat.Rules;
            Assert.AreEqual(125f, rules.GuardArcDegrees); Assert.AreEqual(0.80f, rules.GuardReduction, 1e-5f); Assert.AreEqual(8, rules.PerfectWindowTicks); Assert.AreEqual(2, rules.PerfectGraceTicks);
            Assert.AreEqual(29, rules.PostHitProtectionTicks);
            Assert.AreEqual(14f, rules.PerfectGuardToll(InterruptClass.Light)); Assert.AreEqual(25f, rules.PerfectGuardToll(InterruptClass.Grab));
            Assert.AreEqual(10f, rules.GuardDamageFor(GuardDamageClass.Light)); Assert.AreEqual(30f, rules.GuardDamageFor(GuardDamageClass.Heavy));
            Assert.AreEqual(45f, rules.GuardDamageFor(GuardDamageClass.Charged)); Assert.AreEqual(40f, rules.GuardDamageFor(GuardDamageClass.Shove)); Assert.AreEqual(35f, rules.GuardDamageFor(GuardDamageClass.GuardCounter));
        }

        private static void Check(List<string> mismatches, string id, string field, float expected, float actual)
        {
            if (System.Math.Abs(expected - actual) > 1e-4f) mismatches.Add(id + "." + field + ": spec " + expected + " != data " + actual);
        }

        [Test]
        public void IdHash_IsStableFnv1a()
        {
            Assert.AreEqual(AttackDefinition.HashId("vigil.light1"), AttackDefinition.HashId("vigil.light1"));
            Assert.AreNotEqual(AttackDefinition.HashId("vigil.light1"), AttackDefinition.HashId("vigil.light2"));
            Assert.AreEqual(0, AttackDefinition.HashId(""));
        }
    }
}
