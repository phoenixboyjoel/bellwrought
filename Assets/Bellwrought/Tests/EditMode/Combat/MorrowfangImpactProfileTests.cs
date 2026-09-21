// Bellwrought.Tests.EditMode.Combat — Wave F, F-5. The whole of Morrowfang's impact table, before and after, printed.
//
// This fixture exists because the audit that opened this lane was reading the wrong file. Data/Bosses/Morrowfang/
// morrowfang-attacks.json is a GENERATED CONTRACT EXPORT written by MorrowfangDataGenerator; it is read by the art
// pipeline and by nothing at runtime, and its writer never filled in knockback, hitStop, impulse or impulseCategory.
// So the export said `knockback {0, 0}, hitStop 0, impulse 0` for all twenty steps while the fight itself was
// compiling 0.55 m / 0.18 s / 0.05 or 0.09 / 0.20 or 0.38 into every one of them. The boss DID knock the player back.
// It knocked them back exactly the same distance for a jaw snap and for a fourteen-metre shoulder charge, which is
// the real defect and the one F-5 names.
//
// The table below is built from MorrowfangAttackTable — the single source of truth for the fight — through the same
// ImpactProfile the runtime and the generator now both use, so it cannot drift from either.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    [Category("Morrowfang")]
    public sealed class MorrowfangImpactProfileTests
    {
        // What every step shipped before this lane, from MorrowfangAttackDefinitions' own constants.
        private const float BeforeKnockbackMetres = 0.55f;
        private const float BeforeKnockbackSeconds = 0.18f;
        private const byte BeforeImpulseCategory = 0;     // never written, so every impulse was capped at the light 0.20

        [Test]
        public void EveryStepNowCarriesAnImpactDerivedFromItsOwnForce()
        {
            CombatRulesDefinition rules = Bellwrought.Tests.Combat.Support.CombatHarness.SharedCatalog.Rules;
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE F-5 Morrowfang impact table (derived from each step's authored guard pressure)");
            sb.AppendLine();
            sb.AppendLine("| step | dmg | gp | interrupt | class | reaction | kb m | kb s | m/s | hit-stop | impulse | cat | impulse before cap |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");

            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            List<string> seen = new List<string>(24);
            int knockdowns = 0, steps = 0;
            float beforeImpulseTotal = 0f, afterImpulseTotal = 0f;
            float beforeHitStopTotal = 0f, afterHitStopTotal = 0f;

            for (int r = 0; r < rows.Length; r++)
            {
                for (int s = 0; s < rows[r].Steps.Length; s++)
                {
                    MorrowfangStep step = rows[r].Steps[s];
                    if (seen.Contains(step.AttackId)) continue;
                    seen.Add(step.AttackId);
                    steps++;

                    ImpactProfile impact = ImpactProfile.ForStep(step.GuardPressure, step.InterruptClass, step.DamageClass);
                    if (impact.Reaction == ReactionKind.Knockdown) knockdowns++;

                    float effective = System.Math.Min(impact.CameraImpulse, rules.ImpulseCap(impact.ImpulseCategory));
                    float speed = impact.KnockbackSeconds > 0f ? impact.KnockbackMetres / impact.KnockbackSeconds : 0f;

                    // BEFORE: hit-stop was 0.09 at DamageClass.High and 0.05 otherwise; impulse was 0.38 / 0.20 but the
                    // category was never written, so everything was clamped to the LIGHT cap on the way out.
                    bool wasHeavy = step.DamageClass == DamageClass.High;
                    float beforeHitStop = wasHeavy ? MorrowfangAttackDefinitions.HitStopHeavySeconds : MorrowfangAttackDefinitions.HitStopLightSeconds;
                    float beforeImpulse = System.Math.Min(wasHeavy ? MorrowfangAttackDefinitions.ImpulseHeavy : MorrowfangAttackDefinitions.ImpulseLight,
                        rules.ImpulseCap(BeforeImpulseCategory));
                    beforeImpulseTotal += beforeImpulse;
                    afterImpulseTotal += effective;
                    beforeHitStopTotal += beforeHitStop;
                    afterHitStopTotal += impact.HitStopSeconds;

                    sb.Append("| ").Append(Short(step.AttackId))
                      .Append(" | ").Append(step.Damage.ToString("0"))
                      .Append(" | ").Append(step.GuardPressure.ToString("0"))
                      .Append(" | ").Append(step.InterruptClass)
                      .Append(" | ").Append(step.DamageClass)
                      .Append(" | ").Append(impact.Reaction)
                      .Append(" | ").Append(impact.KnockbackMetres.ToString("0.00"))
                      .Append(" | ").Append(impact.KnockbackSeconds.ToString("0.00"))
                      .Append(" | ").Append(speed.ToString("0.00"))
                      .Append(" | ").Append(impact.HitStopSeconds.ToString("0.00"))
                      .Append(" | ").Append(effective.ToString("0.00"))
                      .Append(" | ").Append(impact.ImpulseCategory)
                      .Append(" | ").Append(impact.CameraImpulse.ToString("0.00"))
                      .AppendLine(" |");

                    Assert.LessOrEqual(impact.HitStopSeconds, MorrowfangAttackDefinitions.HitStopHeavySeconds + 1e-6f,
                        step.AttackId + ": no step may ask for more hit-stop than the fight already shipped");
                    Assert.AreEqual(impact.CameraImpulse, effective, 1e-6f,
                        step.AttackId + ": the authored impulse must survive its own cap (this is the category bug)");
                }
            }

            sb.AppendLine();
            sb.AppendLine("BEFORE: every one of the " + steps + " steps shipped knockback " + BeforeKnockbackMetres.ToString("0.00")
                + " m over " + BeforeKnockbackSeconds.ToString("0.00") + " s, hit-stop 0.05 or 0.09, and an impulse clamped to "
                + rules.ImpulseCap(BeforeImpulseCategory).ToString("0.00") + " because impulseCategory was never written.");
            sb.AppendLine("AFTER:  " + knockdowns + " of " + steps + " steps knock down; total hit-stop across the kit "
                + beforeHitStopTotal.ToString("0.00") + " s -> " + afterHitStopTotal.ToString("0.00")
                + " s; total camera impulse " + beforeImpulseTotal.ToString("0.00") + " -> " + afterImpulseTotal.ToString("0.00") + ".");
            TestContext.Out.WriteLine(sb.ToString());

            Assert.AreEqual(20, steps, "Morrowfang's twenty authored steps");
            Assert.AreEqual(5, knockdowns, "the two rushes and the three pounces — the whole animal arriving — and nothing else");
        }

        [Test]
        public void TheDerivationIsNotJuice()
        {
            // The standing rule for the wave, asserted rather than asserted-in-prose: the ceiling does not move, and
            // across the whole kit the effects layer gets QUIETER, not louder. The knockback is the only thing that
            // goes up, and knockback is motion, not an effect.
            CombatRulesDefinition rules = Bellwrought.Tests.Combat.Support.CombatHarness.SharedCatalog.Rules;
            float beforeHitStop = 0f, afterHitStop = 0f, worstHitStopRise = 0f, maxAfterHitStop = 0f;
            int quieter = 0, louder = 0, steps = 0;
            List<string> seen = new List<string>(24);
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            for (int r = 0; r < rows.Length; r++)
            {
                for (int s = 0; s < rows[r].Steps.Length; s++)
                {
                    MorrowfangStep step = rows[r].Steps[s];
                    if (seen.Contains(step.AttackId)) continue;
                    seen.Add(step.AttackId);
                    steps++;
                    bool wasHeavy = step.DamageClass == DamageClass.High;
                    ImpactProfile impact = ImpactProfile.ForStep(step.GuardPressure, step.InterruptClass, step.DamageClass);
                    float wasHitStop = wasHeavy ? MorrowfangAttackDefinitions.HitStopHeavySeconds : MorrowfangAttackDefinitions.HitStopLightSeconds;
                    beforeHitStop += wasHitStop;
                    afterHitStop += impact.HitStopSeconds;
                    if (impact.HitStopSeconds - wasHitStop > worstHitStopRise) worstHitStopRise = impact.HitStopSeconds - wasHitStop;
                    if (impact.HitStopSeconds > maxAfterHitStop) maxAfterHitStop = impact.HitStopSeconds;
                    float beforeImpulse = System.Math.Min(wasHeavy ? MorrowfangAttackDefinitions.ImpulseHeavy : MorrowfangAttackDefinitions.ImpulseLight,
                        rules.ImpulseCap(BeforeImpulseCategory));
                    if (impact.CameraImpulse < beforeImpulse - 1e-6f) quieter++;
                    else if (impact.CameraImpulse > beforeImpulse + 1e-6f) louder++;
                }
            }
            TestContext.Out.WriteLine("EVIDENCE F-5 restraint: hit-stop across the kit " + beforeHitStop.ToString("0.000") + " s -> "
                + afterHitStop.ToString("0.000") + " s (ceiling " + maxAfterHitStop.ToString("0.00") + " s, largest single rise "
                + worstHitStopRise.ToString("0.000") + " s); camera impulse quieter on " + quieter + " of " + steps
                + " steps, louder on " + louder + ".");
            // Hit-stop is REDISTRIBUTED, not raised. The honest claims, and the only ones asserted:
            //   * the ceiling does not move — the hardest hit freezes for exactly as long as it always did;
            //   * no step gains more than one hundredth of a second, which is 0.6 of a tick;
            //   * and the kit-wide total stays inside a twentieth of where it was (it moves by +0.04 s over 20 steps,
            //     because eight mid-force steps gain 0.01 while the pounces and the shards each lose 0.01).
            Assert.AreEqual(MorrowfangAttackDefinitions.HitStopHeavySeconds, maxAfterHitStop, 1e-6f, "the hit-stop ceiling must not move");
            Assert.LessOrEqual(worstHitStopRise, 0.0101f, "no single step may gain more than a hundredth of a second of freeze");
            Assert.LessOrEqual(afterHitStop, beforeHitStop * 1.05f, "the kit-wide hit-stop budget must stay where it was");
            Assert.Greater(quieter, louder, "more steps must shake the camera less than shake it more");
        }

        [Test]
        public void TheGeneratedCatalogNoLongerReportsZeroImpact()
        {
            // The file lane F3 nominally owns. It is generated, so the assertion is on the generator's inputs: every
            // step must produce a non-zero knockback, hit-stop and impulse for the export to carry. Regenerating
            // morrowfang-attacks.json (regenerate_unity_content.ps1) writes exactly these numbers.
            List<string> seen = new List<string>(24);
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            for (int r = 0; r < rows.Length; r++)
            {
                for (int s = 0; s < rows[r].Steps.Length; s++)
                {
                    MorrowfangStep step = rows[r].Steps[s];
                    if (seen.Contains(step.AttackId)) continue;
                    seen.Add(step.AttackId);
                    ImpactProfile impact = ImpactProfile.ForStep(step.GuardPressure, step.InterruptClass, step.DamageClass);
                    Assert.Greater(impact.KnockbackMetres, 0f, step.AttackId + " knockback");
                    Assert.Greater(impact.KnockbackSeconds, 0f, step.AttackId + " knockback seconds");
                    Assert.Greater(impact.HitStopSeconds, 0f, step.AttackId + " hit-stop");
                    Assert.Greater(impact.CameraImpulse, 0f, step.AttackId + " impulse");
                    Assert.AreNotEqual(BeforeKnockbackMetres, impact.KnockbackMetres,
                        step.AttackId + " must no longer use the one flat distance every step shared");
                }
            }
        }

        private static string Short(string id)
        {
            int i = id.LastIndexOf('.');
            return i >= 0 && i + 1 < id.Length ? id.Substring(i + 1) : id;
        }
    }
}
