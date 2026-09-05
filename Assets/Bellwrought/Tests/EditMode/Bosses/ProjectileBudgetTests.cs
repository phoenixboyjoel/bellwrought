// Bellwrought.Tests.EditMode.Bosses — projectile caps 90 / 160 (spec §15.9; QA_MATRIX E16 cap half) and the BALANCE.md ↔
// BossBalanceDefinition.Defaults cross-check (the caps are data read from the ledger-backed asset, not literals in logic).
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class ProjectileBudgetTests
    {
        [Test]
        public void Caps_NormalNinety_PeakOneSixty_FromBalanceDefinition()
        {
            BossBalanceDefinition def = ScriptableObject.CreateInstance<BossBalanceDefinition>();
            try
            {
                ProjectileBudget budget = ProjectileBudget.From(def);
                Assert.AreEqual(90, budget.NormalCap);
                Assert.AreEqual(160, budget.PeakCap);
                Assert.IsTrue(budget.TryReserve(90, false));
                Assert.IsFalse(budget.TryReserve(1, false), "91st ordinary projectile refused");
                Assert.AreEqual(1, budget.Refusals);
                Assert.IsTrue(budget.TryReserve(70, true), "peak-tagged pattern may go to 160");
                Assert.IsFalse(budget.TryReserve(1, true), "161st refused even at peak");
                Assert.AreEqual(0, budget.FreeNormal);
                Assert.AreEqual(0, budget.FreePeak);
                Assert.AreEqual(160, budget.Reserved);
                for (int i = 0; i < 160; i++) budget.OnSpawned();
                Assert.AreEqual(160, budget.Live);
                Assert.AreEqual(160, budget.PeakLive);
                Assert.AreEqual(0, budget.Reserved);
                for (int i = 0; i < 100; i++) budget.OnDespawned();
                Assert.AreEqual(60, budget.Live);
                Assert.AreEqual(30, budget.FreeNormal);
                Assert.AreEqual(100, budget.FreePeak);
                budget.Reset();
                Assert.AreEqual(0, budget.Live); Assert.AreEqual(0, budget.Reserved); Assert.AreEqual(0, budget.PeakLive);
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void Reservation_MustPrecedeSpawn_AndCancelReturnsSlots()
        {
            ProjectileBudget budget = new ProjectileBudget(90, 160);
            Assert.Throws<System.InvalidOperationException>(() => budget.OnSpawned(), "spawn without reservation is a caster bug");
            Assert.IsTrue(budget.TryReserve(12, false));   // Broken Toll: 3 lanes × 4 shards
            budget.CancelReservation(4);
            Assert.AreEqual(8, budget.Reserved);
            Assert.AreEqual(82, budget.FreeNormal);
            int id1 = budget.OnSpawned();
            int id2 = budget.OnSpawned();
            Assert.AreEqual(id1 + 1, id2, "per-encounter unique ids");
            Assert.Throws<System.ArgumentException>(() => new ProjectileBudget(100, 90), "peak below normal is a data error");
        }

        [Test]
        public void BalanceDefinition_ValidatorCatchesCapDrift()
        {
            BossBalanceDefinition def = ScriptableObject.CreateInstance<BossBalanceDefinition>();
            try
            {
                List<string> problems = new List<string>();
                Assert.AreEqual(0, def.Validate(problems), string.Join("\n", problems));
                def.projectileNormalCap = 120;
                def.projectilePeakCap = 100;
                Assert.Greater(def.Validate(problems), 0);
            }
            finally { Object.DestroyImmediate(def); }
        }

        /// <summary>The ledger is the human truth (BALANCE.md header); the Defaults the generator writes must match it (QA_MATRIX E28 for the boss framework rows).</summary>
        [Test]
        public void Balance_DefaultsMatchLedger()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Docs", "BALANCE.md"));
            Assert.IsTrue(File.Exists(path), path);
            string text = File.ReadAllText(path);

            Match caps = Regex.Match(text, @"projectile caps\s*(\d+)\s*/\s*peak\s*(\d+)");
            Assert.IsTrue(caps.Success, "BALANCE §7 Veyr row lists 'projectile caps 90 / peak 160'");
            Assert.AreEqual(int.Parse(caps.Groups[1].Value), BossBalanceDefinition.Defaults.ProjectileNormalCap);
            Assert.AreEqual(int.Parse(caps.Groups[2].Value), BossBalanceDefinition.Defaults.ProjectilePeakCap);

            Match delay = Regex.Match(text, @"Break recovery delay\s*\|\s*([\d.]+)\s*s");
            Assert.IsTrue(delay.Success, "BALANCE §4 'Break recovery delay | 3.0 s'");
            Assert.AreEqual(float.Parse(delay.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), BossBalanceDefinition.Defaults.BreakRecoveryDelaySeconds, 1e-5f);

            Match punish = Regex.Match(text, @"Break punish window\s*\|\s*([\d.]+)\s*[–-]\s*([\d.]+)\s*s");
            Assert.IsTrue(punish.Success, "BALANCE §4 'Break punish window | 2.0–3.5 s'");
            Assert.AreEqual(float.Parse(punish.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), BossBalanceDefinition.Defaults.BreakPunishMinSeconds, 1e-5f);
            Assert.AreEqual(float.Parse(punish.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), BossBalanceDefinition.Defaults.BreakPunishMaxSeconds, 1e-5f);

            Match phial = Regex.Match(text, @"Phial use\s*\|\s*([\d.]+)\s*s");
            Assert.IsTrue(phial.Success, "BALANCE §4 'Phial use | 1.15 s' bounds the heal-punish window");
            Assert.AreEqual(float.Parse(phial.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), BossBalanceDefinition.Defaults.HealPunishWindowEndSeconds, 1e-5f);
        }
    }
}
