// QA_MATRIX P06 (PlayerStateTests.EveryMoveEntersAndExitsValidStates) + A3 PM_Moves_EveryMoveEntersAndExitsValidStates and
// PM_Determinism_ReplayHashMatches: for every player move of every weapon the recorded state sequence matches the A3 §1.2
// path and ends in Locomotion within recoveryEnd + 1 tick; the same tick-scheduled intents replayed at 30 / 60 / 120 fps
// and at uncapped (irregular, with a 0.1 s hitch) frame deltas through the real driver produce identical per-tick hashes.
using System;
using System.Collections;
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class PlayerStateTests
    {
        private sealed class MoveCase
        {
            public string Name;
            public PlayerState[] Path;
            public int Budget;
            public Action<CombatLabRig, long> Drive;
        }

        [UnityTest]
        public IEnumerator EveryMoveEntersAndExitsValidStates()
        {
            IEnumerator body = Run(WeaponId.VigilBlade);
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Moves_EveryMoveEntersAndExitsValidStates_Vigil()
        {
            IEnumerator body = Run(WeaponId.VigilBlade);
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Moves_EveryMoveEntersAndExitsValidStates_Maul()
        {
            IEnumerator body = Run(WeaponId.GraveMaul);
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Moves_EveryMoveEntersAndExitsValidStates_Glaive()
        {
            IEnumerator body = Run(WeaponId.ThornGlaive);
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Run(WeaponId weapon)
        {
            using (CombatLabRig rig = new CombatLabRig(weapon))
            {
                yield return null;
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = rig.MakeBossAttack("test.bite", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
                AttackDefinition slamLight = rig.MakeBossAttack("test.slam.light", 10f, 0f, DeflectableBy.None, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover, false);
                AttackDefinition slamHeavy = rig.MakeBossAttack("test.slam.heavy", 10f, 0f, DeflectableBy.None, InterruptClass.Heavy, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover, false);
                WeaponDefinition w = rig.Core.Weapon;
                Assert.AreEqual(weapon, w.WeaponId);
                List<MoveCase> cases = BuildCases(w, rig.Catalog.Player, boss, bite, slamLight, slamHeavy);
                List<string> failures = new List<string>();
                for (int c = 0; c < cases.Count; c++)
                {
                    MoveCase mc = cases[c];
                    rig.ResetForAttempt(Vector3.zero, 0f);
                    rig.Resources.SetPools(100f, 100f, 100f, 3, rig.Tick);
                    long t = rig.Tick + 1;
                    mc.Drive(rig, t);
                    rig.Step(mc.Budget + 3);
                    string problem = Compare(rig, mc, t);
                    if (problem != null) failures.Add(weapon + " / " + mc.Name + ": " + problem);
                }
                Assert.AreEqual(0, failures.Count, string.Join("\n", failures));
                Assert.GreaterOrEqual(cases.Count, 15);
            }
        }

        private static string Compare(CombatLabRig rig, MoveCase mc, long t)
        {
            List<PlayerStateChanged> states = rig.Events.States;
            List<string> got = new List<string>();
            for (int i = 0; i < states.Count; i++) got.Add(states[i].To.ToString());
            string sequence = string.Join(" → ", got);
            if (states.Count != mc.Path.Length) return "path " + sequence + " (expected " + string.Join(" → ", ToNames(mc.Path)) + ")";
            for (int i = 0; i < states.Count; i++) if (states[i].To != mc.Path[i]) return "path " + sequence + " (expected " + string.Join(" → ", ToNames(mc.Path)) + ")";
            if (states[0].From != PlayerState.Locomotion) return "did not start from Locomotion";
            if (states[0].Tick != t) return "entered at tick " + states[0].Tick + ", expected " + t;
            long span = states[states.Count - 1].Tick - states[0].Tick;
            if (Math.Abs(span - mc.Budget) > 1) return "returned to Locomotion after " + span + " ticks, expected " + mc.Budget + " ± 1 (" + sequence + ")";
            if (rig.State.State != PlayerState.Locomotion) return "not in Locomotion at the end";
            if (rig.Core.Combatant.ActiveDefinition != null) return "hitbox still active after the move";
            return null;
        }

        private static string[] ToNames(PlayerState[] path)
        {
            string[] n = new string[path.Length];
            for (int i = 0; i < path.Length; i++) n[i] = path[i].ToString();
            return n;
        }

        private static List<MoveCase> BuildCases(WeaponDefinition w, PlayerBaselineDefinition b, ScriptedAttacker boss, AttackDefinition bite, AttackDefinition slamLight, AttackDefinition slamHeavy)
        {
            List<MoveCase> cases = new List<MoveCase>();
            AttackDefinition l1 = w.Light1, l2 = w.Light2, l3 = w.Light3, heavy = w.Heavy, charged = w.Charged, da = w.DodgeAttack, counter = w.GuardCounter, utility = w.Utility;
            int held = charged.Ticks.ChargeThreshold + 5;
            int chargedRecovery = charged.RecoveryEndTicksFor(charged.ChargeFractionForHold(held));

            cases.Add(new MoveCase { Name = "light1", Path = new[] { PlayerState.Light1, PlayerState.Locomotion }, Budget = l1.Ticks.RecoveryEnd,
                Drive = (r, t) => r.Input.Press(PlayerAction.Light, t) });
            cases.Add(new MoveCase { Name = "light chain", Path = new[] { PlayerState.Light1, PlayerState.Light2, PlayerState.Light3, PlayerState.Locomotion },
                Budget = l1.Ticks.ComboStart + l2.Ticks.ComboStart + l3.Ticks.RecoveryEnd,
                Drive = (r, t) =>
                {
                    r.Input.Press(PlayerAction.Light, t);
                    r.Input.Press(PlayerAction.Light, t + l1.Ticks.ComboStart - 2);
                    r.Input.Press(PlayerAction.Light, t + l1.Ticks.ComboStart + l2.Ticks.ComboStart - 2);
                } });
            cases.Add(new MoveCase { Name = "heavy (tap)", Path = new[] { PlayerState.HeavyWindup, PlayerState.HeavyActive, PlayerState.Locomotion }, Budget = heavy.Ticks.RecoveryEnd,
                Drive = (r, t) => { r.Input.Press(PlayerAction.Heavy, t); r.Input.Release(PlayerAction.Heavy, t + 1); } });
            cases.Add(new MoveCase { Name = "charged heavy", Path = new[] { PlayerState.HeavyWindup, PlayerState.ChargeHold, PlayerState.ChargedRelease, PlayerState.Locomotion },
                Budget = held + chargedRecovery,
                Drive = (r, t) => { r.Input.Press(PlayerAction.Heavy, t); r.Input.Release(PlayerAction.Heavy, t + held); } });
            cases.Add(new MoveCase { Name = "dodge", Path = new[] { PlayerState.Dodge, PlayerState.Locomotion }, Budget = b.DodgeDurationTicks,
                Drive = (r, t) => r.Input.Press(PlayerAction.Dodge, t, -1, new Vector3(1f, 0f, 0f)) });
            cases.Add(new MoveCase { Name = "dodge attack", Path = new[] { PlayerState.Dodge, PlayerState.DodgeAttack, PlayerState.Locomotion }, Budget = b.DodgeAttackEarliestTick + da.Ticks.RecoveryEnd,
                Drive = (r, t) => { r.Input.Press(PlayerAction.Dodge, t, -1, new Vector3(1f, 0f, 0f)); r.Input.Press(PlayerAction.Light, t + b.DodgeAttackEarliestTick); } });
            cases.Add(new MoveCase { Name = "guard", Path = new[] { PlayerState.GuardEnter, PlayerState.GuardLoop, PlayerState.GuardExit, PlayerState.Locomotion }, Budget = 10 + b.GuardExitTicks,
                Drive = (r, t) => { r.Input.Press(PlayerAction.Guard, t); r.Input.Release(PlayerAction.Guard, t + 10); } });
            cases.Add(new MoveCase { Name = "guard impact + counter", Path = new[] { PlayerState.GuardEnter, PlayerState.GuardLoop, PlayerState.GuardImpact, PlayerState.GuardCounter, PlayerState.Locomotion },
                Budget = 14 + counter.Ticks.RecoveryEnd,
                Drive = (r, t) =>
                {
                    r.Input.Press(PlayerAction.Guard, t);
                    boss.BeginAttack(bite, t);            // contact at t + 12: ordinary guard, counter window opens
                    r.Input.Press(PlayerAction.Light, t + 14);
                    r.Input.Release(PlayerAction.Guard, t + 14);
                } });
            cases.Add(new MoveCase { Name = "deflect", Path = new[] { PlayerState.GuardEnter, PlayerState.GuardLoop, PlayerState.Deflect, PlayerState.GuardLoop, PlayerState.GuardExit, PlayerState.Locomotion },
                Budget = 25 + b.GuardExitTicks,
                Drive = (r, t) =>
                {
                    r.Input.Press(PlayerAction.Guard, t);
                    boss.BeginAttack(bite, t - 7);        // contact at t + 5: perfect guard → Deflect (0.22 s) → GuardLoop
                    r.Input.Release(PlayerAction.Guard, t + 25);
                } });
            cases.Add(new MoveCase { Name = "guard break", Path = new[] { PlayerState.GuardEnter, PlayerState.GuardLoop, PlayerState.GuardBreak, PlayerState.Locomotion }, Budget = 12 + b.GuardBreakTicks,
                Drive = (r, t) =>
                {
                    r.Resources.SetPools(100f, 5f, 100f, 3, r.Tick);
                    r.Input.Press(PlayerAction.Guard, t);
                    boss.BeginAttack(bite, t);            // contact at t + 12 with ~7 stamina: broken
                    r.Input.Release(PlayerAction.Guard, t + 20);
                } });
            cases.Add(new MoveCase { Name = "utility", Path = new[] { PlayerState.Utility, PlayerState.Locomotion }, Budget = utility.Ticks.RecoveryEnd,
                Drive = (r, t) => r.Input.Press(PlayerAction.Utility, t) });
            switch (w.WeaponId)
            {
                case WeaponId.VigilBlade:
                    cases.Add(new MoveCase { Name = "art (timeout)", Path = new[] { PlayerState.ArtVigilStance, PlayerState.ArtVigilTimeoutCut, PlayerState.Locomotion },
                        Budget = w.ArtPart(0).Ticks.RecoveryEnd + w.ArtPart(2).Ticks.RecoveryEnd, Drive = (r, t) => r.Input.Press(PlayerAction.WeaponArt, t) });
                    cases.Add(new MoveCase { Name = "art (deflect)", Path = new[] { PlayerState.ArtVigilStance, PlayerState.ArtVigilDeflectCut, PlayerState.Locomotion },
                        Budget = 20 + w.ArtPart(1).Ticks.RecoveryEnd,
                        Drive = (r, t) => { r.Input.Press(PlayerAction.WeaponArt, t); boss.BeginAttack(bite, t + 8); } });
                    break;
                case WeaponId.GraveMaul:
                    cases.Add(new MoveCase { Name = "art (leap + land)", Path = new[] { PlayerState.ArtMaulLeap, PlayerState.ArtMaulLand, PlayerState.Locomotion },
                        Budget = w.ArtPart(0).Ticks.RecoveryEnd + w.ArtPart(1).Ticks.RecoveryEnd, Drive = (r, t) => r.Input.Press(PlayerAction.WeaponArt, t) });
                    break;
                case WeaponId.ThornGlaive:
                    cases.Add(new MoveCase { Name = "art (miss → recover)", Path = new[] { PlayerState.ArtGlaivePart1, PlayerState.ArtGlaiveRecover, PlayerState.Locomotion },
                        Budget = w.ArtPart(0).Ticks.RecoveryEnd + w.ArtRecoverTicks, Drive = (r, t) => r.Input.Press(PlayerAction.WeaponArt, t) });
                    break;
            }
            cases.Add(new MoveCase { Name = "phial", Path = new[] { PlayerState.Heal, PlayerState.Locomotion }, Budget = b.PhialDurationTicks,
                Drive = (r, t) => r.Input.Press(PlayerAction.Phial, t) });
            cases.Add(new MoveCase { Name = "hurt light", Path = new[] { PlayerState.HurtLight, PlayerState.Locomotion }, Budget = b.HurtLightTicks,
                Drive = (r, t) => boss.BeginAttack(slamLight, t - 12) });
            cases.Add(new MoveCase { Name = "hurt heavy", Path = new[] { PlayerState.HurtHeavy, PlayerState.Locomotion }, Budget = b.HurtHeavyTicks,
                Drive = (r, t) => boss.BeginAttack(slamHeavy, t - 12) });
            cases.Add(new MoveCase { Name = "hurt inside a light (attack cancelled)", Path = new[] { PlayerState.Light1, PlayerState.HurtLight, PlayerState.Locomotion }, Budget = 5 + b.HurtLightTicks,
                Drive = (r, t) => { r.Input.Press(PlayerAction.Light, t); boss.BeginAttack(slamLight, t + 5 - 12); } });
            return cases;
        }

        // ---------------------------------------------------------------- determinism across frame rates

        [UnityTest]
        public IEnumerator PM_Determinism_ReplayHashMatches()
        {
            yield return null;
            ulong[] at60 = RunKit(FixedDelta(1.0 / 60.0), false);
            ulong[] at30 = RunKit(FixedDelta(1.0 / 30.0), false);
            ulong[] at120 = RunKit(FixedDelta(1.0 / 120.0), false);
            ulong[] uncapped = RunKit(UncappedDeltas(), false);
            Assert.AreEqual(300, at60.Length);
            CollectionAssert.AreEqual(at60, at30, "30 fps (2 ticks per frame) replays the 60 fps hash sequence");
            CollectionAssert.AreEqual(at60, at120, "120 fps (a tick every other frame) replays the 60 fps hash sequence");
            CollectionAssert.AreEqual(at60, uncapped, "irregular frame deltas with a 0.1 s hitch replay the 60 fps hash sequence");
            ulong[] variant = RunKit(FixedDelta(1.0 / 60.0), true);
            CollectionAssert.AreNotEqual(at60, variant, "different intents → different hashes");
            bool anyHit = false;
            for (int i = 1; i < at60.Length; i++) if (at60[i] != at60[i - 1]) { anyHit = true; break; }
            Assert.IsTrue(anyHit, "the kit produced contacts (the hash moved)");
        }

        private static Func<int, double> FixedDelta(double dt)
        {
            return frame => dt;
        }

        private static Func<int, double> UncappedDeltas()
        {
            XorShift128 rng = new XorShift128(0xBEEFu);
            return frame => frame == 40 ? 0.1 : 0.002 + rng.NextFloat01() * 0.03;
        }

        /// <summary>The full-kit scenario (lights, guard, dodge, a boss bite) driven through SimulationDriver.Advance with the given frame deltas; returns the per-tick hash for ticks 1..300.</summary>
        private static ulong[] RunKit(Func<int, double> frameDelta, bool variant)
        {
            using (CombatLabRig rig = new CombatLabRig(WeaponId.VigilBlade, true, 1u))
            {
                DummyTarget dummy = rig.AddDummy(new Vector3(0f, 0f, 1.4f), 180f, true);
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, 3f), 180f);
                AttackDefinition bite = rig.MakeBossAttack("test.bite", 15f, 18f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.42f, 0.54f, 0.9f,
                    new Capsule(new Vector3(0f, 1.0f, 0.5f), new Vector3(0f, 1.0f, 3.5f), 0.3f));
                if (!variant)
                {
                    rig.Input.Press(PlayerAction.Light, 2);
                    rig.Input.Press(PlayerAction.Light, 20);
                    rig.Input.Press(PlayerAction.Light, 40);
                    rig.Input.Press(PlayerAction.Guard, 60);
                    rig.Input.Release(PlayerAction.Guard, 100);
                }
                rig.Input.Press(PlayerAction.Dodge, 130, -1, new Vector3(1f, 0f, 0f));
                rig.Input.Press(PlayerAction.Heavy, 180);
                rig.Input.Release(PlayerAction.Heavy, 181);
                boss.BeginAttack(bite, 50);
                List<ulong> hashes = new List<ulong>(300);
                Action<long> onTick = tick => { if (tick <= 300) hashes.Add(ReplayHash.Mix(rig.Resolver.Hash, rig.Detection.Hash)); };
                rig.Driver.Clock.OnTick += onTick;
                rig.Driver.SetPaused(false);
                double time = 0.0;
                int frame = 0;
                while (rig.Tick < 300)
                {
                    double dt = frameDelta(frame++);
                    time += dt;
                    rig.Driver.Advance(dt, time);
                    Assert.Less(frame, 100000, "frame loop runaway");
                }
                rig.Driver.Clock.OnTick -= onTick;
                if (!variant) Assert.IsTrue(dummy.HealthDamageCalls > 0, "the lights reached the dummy");
                return hashes.ToArray();
            }
        }
    }
}
