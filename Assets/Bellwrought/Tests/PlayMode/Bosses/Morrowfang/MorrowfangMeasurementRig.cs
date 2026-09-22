// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — the shared measurement rig for Wave D lane D-7.
//
// A real CombatLabRig (SimulationDriver, CombatWorld, CombatResolver, HitDetection, a real PlayerController over
// attacks.json) with a real BossEncounter + MorrowfangDriver over the shipping Morrowfang data beside it. Nothing on the
// damage path is faked: every number the D-7 fixtures print came out of the one HitDetection sweep and the one
// CombatResolver. What IS staged is placement and, where a fixture says so, which branch runs — and each fixture says so
// in its own header.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.PlayMode.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    internal sealed class MorrowfangMeasurementRig : System.IDisposable
    {
        /// <summary>The boss stands here so a 14 m rush and an 11 m pounce both fit inside the 12.5 m arena circle.</summary>
        public static readonly Vector3 BossStand = new Vector3(0f, 0f, -5f);

        public readonly CombatLabRig Lab;
        public readonly BossEncounter Encounter;
        public readonly MorrowfangDriver Driver;
        public readonly HitDetection Detection;

        private readonly GameObject _bossGo;
        private readonly BossDefinition _boss;
        private readonly List<BranchDefinition> _branches;
        private readonly PhaseDefinition _phaseOne;
        private readonly PhaseDefinition _phaseTwo;

        /// <summary>The fake arena the player can be walled in by, matching MorrowfangTuning.ArenaRadius (Wave F, lane F4).</summary>
        public const float ArenaHalfExtentMetres = 12.5f;

        /// <summary>
        /// <paramref name="playerCatalog"/> (Wave F, lane F4): build the PLAYER side from a different attacks.json
        /// shape; the boss is untouched either way. <paramref name="arenaWalls"/> puts a 12.5 m box round the fixture:
        /// without it the plane is infinite and a scripted player that only rolls simply leaves - F4 measured a
        /// roll-spammer 134-188 m away at the end of a 60 s run, which makes any damage number it produces a statement
        /// about escape distance rather than about combat. Default false, which is every pre-existing caller.
        /// </summary>
        public MorrowfangMeasurementRig(bool suppressAutonomy = true, uint seed = 1u, CombatCatalog playerCatalog = null, bool arenaWalls = false,
            BossBalanceDefinition balance = null)
        {
            Lab = new CombatLabRig(WeaponId.VigilBlade, false, 1u, playerCatalog);
            if (arenaWalls) Lab.Query.AddArenaBox(ArenaHalfExtentMetres);
            Detection = Lab.Detection;
            _boss = MorrowfangDataBuilder.BuildInMemory(out _branches, out _phaseOne, out _phaseTwo);
            // Wave G / G2: BuildInMemory passes no balance asset, so the runtime falls back to BossPacing.FromDefaults().
            // MorrowfangDanceTests needs the pacing to be a variable rather than a constant, because a before/after with
            // no control arm is a claim and not a measurement. Every pre-existing caller passes null and is unchanged.
            if (balance != null) _boss.balance = balance;

            _bossGo = new GameObject("Morrowfang");
            _bossGo.SetActive(false);
            _bossGo.transform.SetPositionAndRotation(BossStand, Quaternion.identity);
            Encounter = _bossGo.AddComponent<BossEncounter>();
            Encounter.SetDefinition(_boss, MorrowfangIds.CombatantId);
            Driver = _bossGo.AddComponent<MorrowfangDriver>();
            Driver.SetEncounter(Encounter);
            _bossGo.SetActive(true);

            Encounter.Bind(Lab.Driver);
            Driver.Bind(Lab.Driver);
            Encounter.SetPlayer(Lab.Core.Combatant);
            Lab.World.Register(Encounter.Health);

            Assert.Greater(Encounter.AttackDefinitionCount, 0, "the encounter built no AttackDefinitions: its steps cannot hit");
            Encounter.SetSeed(seed);
            Encounter.SuppressAutonomy(suppressAutonomy);
            Encounter.Begin();
            Lab.Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 6);
            Lab.Events.Clear();
        }

        public long Tick => Lab.Tick;

        /// <summary>The authored step id behind an AttackIdHash, or "#hash" when the boss has no definition for it.</summary>
        public string StepIdOf(int attackIdHash)
        {
            for (int d = 0; d < Encounter.AttackDefinitionCount; d++)
            {
                AttackDefinition def = Encounter.AttackDefinitionAt(d);
                if (def != null && def.IdHash == attackIdHash) return def.Id;
            }
            return "#" + attackIdHash;
        }

        /// <summary>The step id with everything before the last dot removed (table columns).</summary>
        public static string Short(string attackId)
        {
            int dot = attackId.LastIndexOf('.');
            return dot >= 0 && dot + 1 < attackId.Length ? attackId.Substring(dot + 1) : attackId;
        }

        public void Dispose()
        {
            Object.DestroyImmediate(_bossGo);
            Lab.Dispose();
            for (int i = 0; i < _branches.Count; i++) Object.DestroyImmediate(_branches[i]);
            Object.DestroyImmediate(_phaseOne);
            Object.DestroyImmediate(_phaseTwo);
            Object.DestroyImmediate(_boss);
        }
    }
}
