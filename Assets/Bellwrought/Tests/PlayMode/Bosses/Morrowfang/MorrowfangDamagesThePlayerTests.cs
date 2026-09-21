// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — Wave D, D-6. The regression test for "nothing in the game can damage
// the player".
//
// Every assertion here fails against the code as it shipped in cf620ed, for one reason: CombatResolver.Resolve had a
// single caller, HitDetection.SweepWindow, which reached attackers only through IAttackTrackSource, and the only runtime
// implementor of IAttackTrackSource was PlayerCombatant. Morrowfang telegraphed, committed and swung into empty air.
//
// Nothing is faked on the damage path. The rig is the real kernel (SimulationDriver, CombatWorld, CombatResolver,
// HitDetection) with the real PlayerController over attacks.json, and the boss is a real BossEncounter + MorrowfangDriver
// over the shipping Morrowfang data. Damage arrives because HitDetection swept the boss's own track and handed the
// CombatResolver a HitRequest, exactly as it does for the player's weapons.
//
// What IS staged, and is said out loud: the branch is forced (the Practice path) and the player is placed inside the
// branch's authored distance band before each swing. That is because this is a test about the hit pipeline, not about
// the boss's pacing or its approach; MorrowfangFightLoopTests already covers autonomous selection.
using System.Collections;
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.Combat.Support;
using Bellwrought.Tests.PlayMode.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangDamagesThePlayerTests
    {
        /// <summary>Authored Bell Jaw Snap numbers (MorrowfangAttackTable, spec §16.5). Asserted, not read, so a retune is visible here.</summary>
        private const float BellJawDamage = 15f;
        private const float BellJawGuardPressure = 18f;
        private const float BellJawPerfectGuardBreak = 18f;
        /// <summary>Distance the player stands from the boss: inside Bell Jaw Snap's 0–2.6 m band and inside the placeholder capsule.</summary>
        private const float StandoffMetres = 2.0f;

        // ---------------------------------------------------------------- the defect itself

        [UnityTest]
        public IEnumerator BossAttack_DropsThePlayersHealth()
        {
            using (BossRig rig = new BossRig())
            {
                yield return null;
                float before = rig.Lab.Resources.Health;
                Assert.AreEqual(100f, before, 1e-3f, "the player starts at full health");

                Assert.IsTrue(rig.ForceBellJawSnap(), "the forced Bell Jaw Snap never opened its active window");
                Assert.IsTrue(rig.StepUntilLanded(), "Morrowfang swung and the player was never hit: no HitRequest reached the resolver");

                HitLanded hit = rig.Lab.Events.Landed[0];
                Assert.AreEqual(rig.Encounter.Health.Id, hit.Attacker, "the attacker is Morrowfang");
                Assert.AreEqual(rig.Lab.Core.Combatant.Id, hit.Target, "the target is the player");
                Assert.AreEqual(BellJawDamage, hit.HealthDamage, 1e-3f, "Bell Jaw Snap's authored damage reached the player");
                Assert.AreEqual(before - BellJawDamage, rig.Lab.Resources.Health, 1e-3f,
                    "health went " + before + " -> " + rig.Lab.Resources.Health);
                Assert.AreEqual(ReactionKind.HeavyStagger, hit.Reaction, "Bell Jaw Snap is a Medium interrupt, and Medium maps to HeavyStagger");
                Assert.IsTrue(rig.Lab.Events.EnteredState(PlayerState.HurtHeavy), "the player reacted to the hit");
                Assert.AreEqual(0, rig.Lab.Events.Guarded.Count);
                Assert.AreEqual(0, rig.Lab.Events.PerfectGuarded.Count);

                // The hitbox events are HitDetection's now, and they bracket the swing exactly once.
                Assert.AreEqual(1, rig.Lab.Events.HitboxOn.Count, "one HitboxActivated for one swing");
                Assert.AreEqual(1, rig.Lab.Events.HitboxOff.Count, "one HitboxDeactivated for one swing");
                Assert.AreEqual(rig.Lab.Events.HitboxOn[0].Instance, rig.Lab.Events.HitboxOff[0].Instance);
                TestContext.Out.WriteLine("EVIDENCE morrowfang.p1.bell_jaw_snap landed: health " + before + " -> " + rig.Lab.Resources.Health
                    + " (-" + hit.HealthDamage + "), reaction " + hit.Reaction + ", instance " + hit.Instance
                    + ", attacker " + hit.Attacker.Value + " target " + hit.Target.Value + ", tick " + hit.Tick);
            }
        }

        // ---------------------------------------------------------------- guard, perfect guard, dodge

        [UnityTest]
        public IEnumerator Guard_ReducesTheBossHitAndSpendsStamina()
        {
            using (BossRig rig = new BossRig())
            {
                yield return null;
                rig.Lab.Input.Press(PlayerAction.Guard, rig.Lab.Tick + 1);
                rig.Lab.Step(4);
                Assert.IsTrue(rig.Lab.Core.Combatant.IsGuarding, "the player is guarding before the swing");
                float stamina = rig.Lab.Resources.Stamina;

                Assert.IsTrue(rig.ForceBellJawSnap(), "the forced Bell Jaw Snap never opened its active window");
                Assert.IsTrue(rig.StepUntilResolved(), "the guarded swing never resolved");

                Assert.AreEqual(1, rig.Lab.Events.Guarded.Count, "the swing was guarded");
                Assert.AreEqual(0, rig.Lab.Events.Landed.Count, "a guarded hit is not a landed hit");
                Guarded g = rig.Lab.Events.Guarded[0];
                Assert.AreEqual(BellJawDamage * 0.2f, g.HealthDamage, 1e-3f, "20% residual of " + BellJawDamage);
                Assert.AreEqual(BellJawGuardPressure, g.StaminaDamage, 1e-3f, "flat guard pressure / Vigil stability 1.0");
                Assert.AreEqual(100f - BellJawDamage * 0.2f, rig.Lab.Resources.Health, 1e-3f);
                Assert.Less(rig.Lab.Resources.Stamina, stamina, "guarding a real hit costs stamina");
                Assert.IsTrue(g.CounterWindowOpened, "a held guard that survives opens the counter window");
                TestContext.Out.WriteLine("EVIDENCE guarded: health 100 -> " + rig.Lab.Resources.Health + " (-" + g.HealthDamage
                    + "), stamina " + stamina + " -> " + rig.Lab.Resources.Stamina + " (-" + g.StaminaDamage + ")");
            }
        }

        [UnityTest]
        public IEnumerator PerfectGuard_DeflectsTheBossHitAndGrantsToll()
        {
            using (BossRig rig = new BossRig())
            {
                yield return null;
                float toll = rig.Lab.Resources.Toll;

                long open = rig.ForceBellJawSnapAndPredictContact();
                Assert.Greater(open, 0, "the forced Bell Jaw Snap never reached its telegraph");
                // Press inside the perfect window: guardPressTick - 2 <= contactTick <= guardPressTick + 8 (SHARED_CONTRACTS §5.2).
                rig.Lab.Input.Press(PlayerAction.Guard, open - 4);
                Assert.IsTrue(rig.StepUntilResolved(), "the deflected swing never resolved");

                Assert.AreEqual(1, rig.Lab.Events.PerfectGuarded.Count, "the swing was perfect guarded");
                Assert.AreEqual(0, rig.Lab.Events.Landed.Count);
                Assert.AreEqual(0, rig.Lab.Events.Guarded.Count, "a deflect is not an ordinary guard");
                PerfectGuarded p = rig.Lab.Events.PerfectGuarded[0];
                Assert.AreEqual(100f, rig.Lab.Resources.Health, 1e-3f, "a perfect guard takes no health at all");
                Assert.Greater(p.TollGained, 0f, "ITollAccount.OnPerfectGuard granted Toll");
                Assert.Greater(rig.Lab.Resources.Toll, toll, "the Toll meter moved");
                Assert.AreEqual(BellJawPerfectGuardBreak, p.BreakDealt, 1e-3f,
                    "a perfect guard deals Bell Jaw Snap's authored Break to Morrowfang, unscaled: no hurtbox of the attacker was touched");
                Assert.Greater(rig.Encounter.Health.BreakMeter, 0f, "the Break landed on the boss's own meter");
                TestContext.Out.WriteLine("EVIDENCE perfect guard: health " + rig.Lab.Resources.Health + ", Toll " + toll + " -> "
                    + rig.Lab.Resources.Toll + " (+" + p.TollGained + "), Break dealt to Morrowfang " + p.BreakDealt
                    + " (meter now " + rig.Encounter.Health.BreakMeter + "/" + rig.Encounter.Health.BreakThreshold + ")");
            }
        }

        [UnityTest]
        public IEnumerator Dodge_IFramesAvoidTheBossHitEntirely()
        {
            using (BossRig rig = new BossRig())
            {
                yield return null;
                long open = rig.ForceBellJawSnapAndPredictContact();
                Assert.Greater(open, 0, "the forced Bell Jaw Snap never reached its telegraph");
                // Dodge i-frames run ticks 10..22 of the dodge (DodgeTests), so start it 14 ticks before contact. The dodge
                // goes INTO the boss deliberately: a sideways roll simply leaves the capsule, which proves a miss rather
                // than invulnerability. This one stays inside the swing and survives it on i-frames.
                rig.Lab.Input.Press(PlayerAction.Dodge, open - 14, -1, new Vector3(0f, 0f, 1f));
                Assert.IsTrue(rig.StepUntilResolved(), "the dodged swing never resolved");

                Assert.AreEqual(0, rig.Lab.Events.Landed.Count, "an i-framed hit lands nothing");
                Assert.AreEqual(100f, rig.Lab.Resources.Health, 1e-3f, "the player took no damage at all");
                Assert.AreEqual(1, rig.Lab.Events.Dodged.Count, "the contact was reported as a dodge");
                Assert.IsTrue(rig.Lab.Events.Dodged[0].IFrame, "it was an i-frame dodge, not a close call");
                Assert.Greater(rig.Lab.Resources.CleanDodgeTick, 0, "ITollAccount.OnCleanDodge opened the follow-up window");
                TestContext.Out.WriteLine("EVIDENCE dodge: health " + rig.Lab.Resources.Health + ", Dodged(iframe=" + rig.Lab.Events.Dodged[0].IFrame
                    + ") at tick " + rig.Lab.Events.Dodged[0].Tick + ", clean-dodge Toll window opened at tick " + rig.Lab.Resources.CleanDodgeTick);
            }
        }

        // ---------------------------------------------------------------- death, and the retry that follows it

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator Player_CanDieToMorrowfang_AndTheArenaRetryPathRuns()
        {
            using (BossRig rig = new BossRig())
            {
                yield return null;
                GameObject arenaGo = new GameObject("MorrowfangArena");
                MorrowfangArenaRoot arena = arenaGo.AddComponent<MorrowfangArenaRoot>();
                MorrowfangAnchors anchors = arenaGo.AddComponent<MorrowfangAnchors>();
                arena.AuthorSerializedReferences(rig.Encounter, rig.Driver, anchors);
                arena.Bind(rig.Lab.Driver);
                try
                {
                    int blows = 0;
                    while (!rig.Lab.Core.Combatant.IsDead && blows < 12)
                    {
                        // Staging only: put the player back in the authored band. Nothing about the hit itself is staged.
                        rig.PlacePlayer();
                        if (!rig.ForceBellJawSnap()) break;
                        rig.StepUntilResolved();
                        blows++;
                    }

                    Assert.IsTrue(rig.Lab.Core.Combatant.IsDead,
                        "the player survived " + blows + " Bell Jaw Snaps (health " + rig.Lab.Resources.Health + "): the boss cannot kill");
                    Assert.AreEqual(7, blows, "100 health / 15 damage a blow = 7 blows");
                    Assert.AreEqual(1, rig.Lab.Events.Died.Count, "exactly one death");
                    Assert.AreEqual(rig.Lab.Core.Combatant.Id, rig.Lab.Events.Died[0].Victim, "the player is the one who died");
                    Assert.AreEqual(rig.Encounter.Health.Id, rig.Lab.Events.Died[0].Killer, "Morrowfang killed them");
                    Assert.LessOrEqual(rig.Lab.Resources.Health, 0f);

                    // The resolver sequences the death screen off its own tick, with no help from the arena.
                    rig.Lab.StepUntil(() => rig.Lab.Events.DeathScreen.Count > 0, 240);
                    Assert.AreEqual(1, rig.Lab.Events.DeathScreen.Count, "DeathScreenRequested followed the death");
                    TestContext.Out.WriteLine("EVIDENCE death: " + blows + " Bell Jaw Snaps, health " + rig.Lab.Resources.Health
                        + ", Died(victim " + rig.Lab.Events.Died[0].Victim.Value + ", killer " + rig.Lab.Events.Died[0].Killer.Value
                        + ") at tick " + rig.Lab.Events.Died[0].Tick + ", DeathScreenRequested at tick " + rig.Lab.Events.DeathScreen[0].Tick);

                    // ...and the arena's retry path runs on a real death, with no MarkDead anywhere in this test.
                    arena.RetryAttempt(99u);
                    rig.Lab.Step(2);
                    Assert.AreEqual(BossState.Dormant, rig.Encounter.State, "retry put the boss back to Dormant");
                    Assert.AreEqual(rig.Encounter.Health.MaxHealth, rig.Encounter.Health.Health, 1e-2f, "retry restored the boss's health");
                    Assert.AreEqual(0f, rig.Encounter.Health.BreakMeter, 1e-3f, "retry cleared the Break meter");
                }
                finally
                {
                    Object.DestroyImmediate(arenaGo);
                }
            }
        }

        // ---------------------------------------------------------------- the rig

        /// <summary>CombatLabRig (real driver, real CombatWorld, real player) with a real Morrowfang encounter beside it.</summary>
        private sealed class BossRig : System.IDisposable
        {
            public readonly CombatLabRig Lab;
            public readonly BossEncounter Encounter;
            public readonly MorrowfangDriver Driver;

            private readonly GameObject _bossGo;
            private readonly BossDefinition _boss;
            private readonly List<BranchDefinition> _branches;
            private readonly PhaseDefinition _phaseOne;
            private readonly PhaseDefinition _phaseTwo;

            public BossRig()
            {
                Lab = new CombatLabRig();
                _boss = MorrowfangDataBuilder.BuildInMemory(out _branches, out _phaseOne, out _phaseTwo);

                _bossGo = new GameObject("Morrowfang");
                _bossGo.SetActive(false);
                _bossGo.transform.SetPositionAndRotation(new Vector3(0f, 0f, StandoffMetres), Quaternion.Euler(0f, 180f, 0f));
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
                Encounter.SuppressAutonomy(true);
                Encounter.Begin();
                Lab.Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 6);
                Lab.Events.Clear();
            }

            /// <summary>Puts the player back at the origin facing the boss, inside Bell Jaw Snap's band.</summary>
            public void PlacePlayer()
            {
                Lab.Core.Motor.Teleport(Vector3.zero, 0f);
            }

            /// <summary>Force Bell Jaw Snap and step until its active window opens. False when it never did.</summary>
            public bool ForceBellJawSnap()
            {
                Encounter.ForceAttack(MorrowfangIds.BellJawSnap);
                for (int i = 0; i < 600; i++)
                {
                    Lab.Step(1);
                    if (Encounter.Machine.StepActive) return true;
                }
                return false;
            }

            /// <summary>
            /// Force Bell Jaw Snap and return the tick its active window will open, without stepping into it: the machine
            /// enters Telegraph, then opens the window exactly step0.TellTicks later (BossStateMachine.TickTelegraph).
            /// </summary>
            public long ForceBellJawSnapAndPredictContact()
            {
                Encounter.ForceAttack(MorrowfangIds.BellJawSnap);
                for (int i = 0; i < 600; i++)
                {
                    Lab.Step(1);
                    if (Encounter.State != BossState.Telegraph) continue;
                    StepRuntime step0 = Encounter.Machine.CurrentBranchRuntime.Steps[0];
                    return Lab.Tick + step0.TellTicks + step0.ActiveStartTicks;
                }
                return -1;
            }

            /// <summary>
            /// Step until a HitLanded appears (the 2-tick deferral included), then past the end of the active window, so
            /// the swing is over and its hitbox bracket is complete. False when no hit ever landed.
            /// </summary>
            public bool StepUntilLanded()
            {
                bool landed = Lab.StepUntil(() => Lab.Events.Landed.Count > 0, 300) >= 0;
                Lab.Step(16);
                return landed;
            }

            /// <summary>Step until the swing produced any outcome at all, then a few ticks more so the deferral resolves.</summary>
            public bool StepUntilResolved()
            {
                bool any = Lab.StepUntil(() => Lab.Events.Landed.Count > 0 || Lab.Events.Guarded.Count > 0
                    || Lab.Events.PerfectGuarded.Count > 0 || Lab.Events.Dodged.Count > 0, 300) >= 0;
                Lab.Step(8);
                return any;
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

}
