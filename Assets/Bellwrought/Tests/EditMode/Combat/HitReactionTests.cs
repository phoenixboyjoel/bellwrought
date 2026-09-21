// Bellwrought.Tests.EditMode.Combat — Wave F, F-5 and F-6. What a boss hit now DOES to the player.
//
// Before this lane: PlayerMotor.BeginKnockback had one caller and every boss step handed it the same 0.55 m over
// 0.18 s, ReactionKind.Knockdown was produced by nothing, and PlayerClipTable answered every light flinch with
// unfinished_hurt_light — an alias of hurt_front — so a hit taken in the back flinched forward.
//
// These tests drive the real CombatResolver against the real PlayerStateMachine and the real PlayerMotor through the
// shared harness. Nothing here asserts a feeling; it asserts displacement in metres, ticks in states, and clip names.
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class HitReactionTests
    {
        /// <summary>The shoulder rush as the fight now authors it: gp 52, Heavy + High, derived push.</summary>
        private const float RushGuardPressure = 52f;
        /// <summary>The jaw snap: gp 18, Medium + Low.</summary>
        private const float BiteGuardPressure = 18f;
        /// <summary>Attacker stand-off used by every case here.</summary>
        private const float StandMetres = 2f;

        /// <summary>
        /// A contact capsule that REACHES the player instead of passing through it. Reach runs straight
        /// through the player's own vertical hurtbox axis, and two intersecting segments have no meaningful closest-point
        /// direction — CapsuleMath.Overlap returns a numerically arbitrary perpendicular there (measured: (-1, 0, 0) for
        /// an attacker standing on +Z). That is fine for tests that only count hits, and useless for a test about which
        /// way a blow throws you. This one stops 0.8 m short of the player's axis, so the contact normal is the real
        /// attacker-to-target direction.
        /// </summary>
        private static readonly Capsule Reach = new Capsule(new Vector3(0f, 1.0f, 0.4f), new Vector3(0f, 1.0f, 1.2f), 0.9f);

        /// <summary>
        /// A boss step built the way BossAttackFactory builds one, with the derived impact profile on it. Not
        /// registered; the caller does that.
        /// </summary>
        private static AttackDefinition BossStep(string id, float damage, float guardPressure, InterruptClass interrupt,
            DamageClass damageClass, Capsule localCapsule, float activeStart = 4f / 60f, float activeEnd = 8f / 60f, float recovery = 0.6f)
        {
            ImpactProfile impact = ImpactProfile.ForStep(guardPressure, interrupt, damageClass);
            CatalogAttack row = new CatalogAttack
            {
                id = id, name = id, owner = "Boss", bossId = "test", category = "Boss", clip = id,
                windUpEnd = activeStart, trackingEnd = 0f,
                active = new[] { new CatalogWindow { start = activeStart, end = activeEnd } },
                recoveryEnd = recovery, maxSweepStep = 0.25f,
                damage = damage, guardPressure = 0f, perfectGuardBreak = 0f, unguardable = true,
                interruptClass = interrupt.ToString(), damageClass = damageClass.ToString(), deflectable = "None",
                hitStop = impact.HitStopSeconds, impulse = impact.CameraImpulse, impulseCategory = impact.ImpulseCategory,
                knockback = new CatalogKnockback
                {
                    metres = impact.KnockbackMetres,
                    seconds = impact.KnockbackSeconds,
                    direction = KnockbackDirection.AwayFromAttacker.ToString(),
                },
                accessibilityCue = "audio.test", arc = new CatalogArc { kind = "None" },
            };
            AttackDefinition def = ScriptableObject.CreateInstance<AttackDefinition>();
            def.name = id;
            def.Apply(row);
            def.SetHitShapes(TrackBuilder.Static(localCapsule, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), recovery, "");
            return def;
        }

        /// <summary>The pre-Wave-F row: the one flat pair every Morrowfang step used to ship.</summary>
        private static AttackDefinition FlatBossStep(string id, float damage, InterruptClass interrupt, DamageClass damageClass, Capsule localCapsule)
        {
            CatalogAttack row = new CatalogAttack
            {
                id = id, name = id, owner = "Boss", bossId = "test", category = "Boss", clip = id,
                windUpEnd = 4f / 60f, trackingEnd = 0f,
                active = new[] { new CatalogWindow { start = 4f / 60f, end = 8f / 60f } },
                recoveryEnd = 0.6f, maxSweepStep = 0.25f,
                damage = damage, guardPressure = 0f, unguardable = true,
                interruptClass = interrupt.ToString(), damageClass = damageClass.ToString(), deflectable = "None",
                hitStop = 0.09f, impulse = 0.38f, impulseCategory = 0,    // the shipped values, including the unset category
                knockback = new CatalogKnockback { metres = 0f, seconds = 0f, direction = "" },
                accessibilityCue = "audio.test", arc = new CatalogArc { kind = "None" },
            };
            AttackDefinition def = ScriptableObject.CreateInstance<AttackDefinition>();
            def.name = id;
            def.Apply(row);
            def.SetHitShapes(TrackBuilder.Static(localCapsule, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), 0.6f, "");
            return def;
        }

        /// <summary>
        /// Runs one boss step from <paramref name="attackerAt"/> against the player standing at the origin facing +Z,
        /// and steps far enough for the whole push to have been paid out (the step's own timeline plus the knockback's
        /// own duration plus slack, so a measurement is never one tick short of the authored distance).
        /// </summary>
        private static void Land(CombatHarness h, AttackDefinition def, Vector3 attackerAt, float attackerYaw)
        {
            h.Resolver.RegisterAttack(def);
            ScriptedAttacker attacker = h.AddAttacker(attackerAt, attackerYaw);
            h.Step(1);
            attacker.BeginAttack(def, h.Tick + 1);
            h.Step(def.Ticks.RecoveryEnd + Sim.TicksFromSeconds(def.Knockback.Seconds) + 4);
        }

        // ---------------------------------------------------------------- F-5

        [Test]
        public void AShoulderChargeUsedToLeaveThePlayerStandingStill_AndNowDoesNot()
        {
            // THE before/after. Same 32-damage Heavy + High step, same geometry, same tick budget.
            float before, after;
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition flat = FlatBossStep("test.rush_before", 32f, InterruptClass.Heavy, DamageClass.High, Reach);
                Land(h, flat, new Vector3(0f, 0f, StandMetres), 180f);
                before = h.Motor.Position.magnitude;
                Assert.AreEqual(1, h.Events.Landed.Count, "the before arm must actually land its hit");
                // This arm restores the pre-Wave-F DATA (knockback 0/0, one flat hit-stop, no impulse category), not
                // the pre-Wave-F resolver, so it takes the new reaction. That is the honest comparison for F-5: the
                // question is what the shipped numbers did to the player, and the answer was nothing at all.
                Assert.AreEqual(0f, h.Events.Landed[0].Normal.y, 1e-3f, "the contact normal must be planar for this to mean anything");
                // And the second half of the shipped state, measured rather than reasoned: the row asked for the heavy
                // impulse 0.38 but carried no category, so the resolver capped it at the LIGHT cap on the way out and a
                // charging shoulder shook the camera exactly as hard as a dragged chain.
                Assert.AreEqual(0.38f, flat.CameraImpulse, 1e-4f, "the shipped row did ask for the heavy impulse");
                Assert.AreEqual(h.Resolver.Rules.ImpulseCap(0), h.Events.Landed[0].ImpulseRequested, 1e-4f,
                    "and it arrived clamped to the light cap because impulseCategory was never written");
            }
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition derived = BossStep("test.rush_after", 32f, RushGuardPressure, InterruptClass.Heavy, DamageClass.High, Reach);
                Land(h, derived, new Vector3(0f, 0f, StandMetres), 180f);
                after = h.Motor.Position.magnitude;
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(ReactionKind.Knockdown, h.Events.Landed[0].Reaction);
            }

            Assert.AreEqual(0f, before, 1e-4f, "BEFORE: a 32-damage shoulder charge moved the player 0.00 m");
            Assert.AreEqual(ImpactProfile.KnockbackCeilingMetres, after, 0.02f,
                "AFTER: the same charge moves the player the full derived ceiling, 0.80 m");
            TestContext.Out.WriteLine("EVIDENCE F-5 shoulder charge, player displacement: before " + before.ToString("0.000")
                + " m, after " + after.ToString("0.000") + " m over " + Sim.TicksFromSeconds(ImpactProfile.KnockdownPushSeconds) + " ticks");
        }

        [Test]
        public void TheDistanceScalesWithWhatTheAttackIs()
        {
            // A jaw snap and a shoulder charge must not push the same distance. They used to: one constant, twenty steps.
            float bite = Displacement(BiteGuardPressure, InterruptClass.Medium, DamageClass.Low, 15f);
            float rake = Displacement(28f, InterruptClass.Medium, DamageClass.Medium, 22f);
            float pounce = Displacement(42f, InterruptClass.Heavy, DamageClass.High, 28f);
            float rush = Displacement(RushGuardPressure, InterruptClass.Heavy, DamageClass.High, 32f);
            TestContext.Out.WriteLine("EVIDENCE F-5 measured displacement m: bite " + bite.ToString("0.00") + ", rake " + rake.ToString("0.00")
                + ", pounce " + pounce.ToString("0.00") + ", rush " + rush.ToString("0.00"));
            Assert.Less(bite, rake, "a jaw pushes less far than a forepaw");
            Assert.Less(rake, pounce, "a forepaw pushes less far than the whole animal landing");
            Assert.Less(pounce, rush, "a landing pushes less far than a charge");
            Assert.Greater(rush - bite, 0.4f, "the spread has to be readable, not a rounding difference");
        }

        private static float Displacement(float guardPressure, InterruptClass interrupt, DamageClass damageClass, float damage)
        {
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition def = BossStep("test.push_" + guardPressure, damage, guardPressure, interrupt, damageClass, Reach);
                Land(h, def, new Vector3(0f, 0f, StandMetres), 180f);
                Assert.AreEqual(1, h.Events.Landed.Count, "gp " + guardPressure + " must land");
                return h.Motor.Position.magnitude;
            }
        }

        [Test]
        public void ThePushIsAwayFromTheAttacker()
        {
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition def = BossStep("test.push_dir", 22f, 28f, InterruptClass.Medium, DamageClass.Medium, Reach);
                Land(h, def, new Vector3(0f, 0f, StandMetres), 180f);
                Assert.AreEqual(1, h.Events.Landed.Count);
                Vector3 p = h.Motor.Position;
                TestContext.Out.WriteLine("EVIDENCE F-5 push direction: attacker at +Z " + StandMetres.ToString("0.0")
                    + " m, contact normal " + h.Events.Landed[0].Normal.ToString("F2") + ", player ends at " + p.ToString("F3"));
                Assert.Less(p.z, -0.1f, "an attacker at +Z must push the player toward -Z");
                Assert.AreEqual(0f, p.x, 0.05f, "and not sideways");
            }
        }

        [Test]
        public void HitStopAndImpulseArriveDifferentiatedAndUnclamped()
        {
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition rush = BossStep("test.imp_rush", 32f, RushGuardPressure, InterruptClass.Heavy, DamageClass.High, Reach);
                Land(h, rush, new Vector3(0f, 0f, StandMetres), 180f);
                Assert.AreEqual(1, h.Events.Landed.Count);
                HitLanded e = h.Events.Landed[0];
                Assert.AreEqual(ImpactProfile.HitStopCeilingSeconds, e.HitStopRequested, 1e-4f, "the heaviest step keeps the ceiling hit-stop it always had");
                Assert.AreEqual(ImpactProfile.ImpulseHeavyCeiling, e.ImpulseRequested, 1e-4f,
                    "and its impulse survives the cap now that the row carries a category; it used to be clamped to the light cap 0.20");
            }
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition shards = BossStep("test.imp_shards", 12f, 10f, InterruptClass.Light, DamageClass.Low, Reach);
                Land(h, shards, new Vector3(0f, 0f, StandMetres), 180f);
                Assert.AreEqual(1, h.Events.Landed.Count);
                HitLanded e = h.Events.Landed[0];
                Assert.AreEqual(ImpactProfile.HitStopFloorSeconds, e.HitStopRequested, 1e-4f, "and the lightest step asks for LESS than the old flat 0.05");
                Assert.AreEqual(ImpactProfile.ImpulseLightFloor, e.ImpulseRequested, 1e-4f, "less shake, not more");
            }
        }

        // ---------------------------------------------------------------- F-6: the knockdown

        [Test]
        public void TheKnockdownPlaysItsOwnClipForItsOwnLength()
        {
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition rush = BossStep("test.kd_clip", 32f, RushGuardPressure, InterruptClass.Heavy, DamageClass.High, Reach);
                h.Resolver.RegisterAttack(rush);
                ScriptedAttacker attacker = h.AddAttacker(new Vector3(0f, 0f, StandMetres), 180f);
                h.Step(1);
                attacker.BeginAttack(rush, h.Tick + 1);
                int wait = h.StepUntil(PlayerState.Knockdown, 60);
                Assert.GreaterOrEqual(wait, 0, "a Heavy + High hit must put the player in PlayerState.Knockdown");
                Assert.AreEqual(PlayerClipTable.HurtKnockdownClip,
                    PlayerClipTable.ClipFor(PlayerState.Knockdown, null, h.Player.Weapon, false, 0f, 0f),
                    "and the clip table must name the 96-tick clip");

                int down = 0;
                for (int i = 0; i < PlayerClipTable.KnockdownTicks + 10; i++)
                {
                    if (h.State.State != PlayerState.Knockdown) break;
                    down++;
                    h.Step();
                }
                Assert.AreEqual(PlayerClipTable.KnockdownTicks, down, 1,
                    "the state's length is the clip's length: 96 ticks, not hurt_heavy's 37");
                Assert.AreEqual(PlayerState.Locomotion, h.State.State, "and it ends on its feet");
            }
        }

        [Test]
        public void OnlyTheWholeAnimalKnocksYouDown()
        {
            Assert.AreEqual(ReactionKind.Knockdown, ReactionOf(RushGuardPressure, InterruptClass.Heavy, DamageClass.High, 32f), "charge");
            Assert.AreEqual(ReactionKind.Knockdown, ReactionOf(42f, InterruptClass.Heavy, DamageClass.High, 28f), "landing");
            Assert.AreEqual(ReactionKind.HeavyStagger, ReactionOf(28f, InterruptClass.Medium, DamageClass.Medium, 22f), "forepaw");
            Assert.AreEqual(ReactionKind.HeavyStagger, ReactionOf(BiteGuardPressure, InterruptClass.Medium, DamageClass.Low, 15f), "jaw");
            Assert.AreEqual(ReactionKind.LightStagger, ReactionOf(16f, InterruptClass.Light, DamageClass.Low, 12f), "dragged chain");
        }

        private static ReactionKind ReactionOf(float guardPressure, InterruptClass interrupt, DamageClass damageClass, float damage)
        {
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition def = BossStep("test.react_" + guardPressure + "_" + interrupt, damage, guardPressure, interrupt, damageClass, Reach);
                Land(h, def, new Vector3(0f, 0f, StandMetres), 180f);
                Assert.AreEqual(1, h.Events.Landed.Count);
                return h.Events.Landed[0].Reaction;
            }
        }

        [Test]
        public void NothingButThePlayerIsEverKnockedDown()
        {
            // Nine of the player's own attacks are Heavy + High (both charged swings, the Maul's landing, every Glaive
            // art part), so the class rule alone would start asking a quadruped boss to fall over — and Morrowfang's
            // clip set has four hit reactions and no knockdown in it. A target that cannot report being down cannot be
            // tripped; it staggers instead, which is what the boss side already expects.
            using (CombatHarness h = new CombatHarness(WeaponId.VigilBlade))
            {
                DummyTarget dummy = h.AddDummy(new Vector3(0f, 0f, 1.6f), 180f, true);
                AttackDefinition heavyHigh = BossStep("test.player_class_heavy_high", 72f, RushGuardPressure,
                    InterruptClass.Heavy, DamageClass.High, Reach);
                h.Resolver.RegisterAttack(heavyHigh);
                ScriptedAttacker attacker = h.AddAttacker(new Vector3(0f, 0f, 1.6f + StandMetres), 180f);
                attacker.Team = Team.Player;      // a player-team source striking the dummy
                h.Step(1);
                attacker.BeginAttack(heavyHigh, h.Tick + 1);
                h.Step(heavyHigh.Ticks.RecoveryEnd + 4);

                Assert.Greater(h.Events.Landed.Count, 0, "the strike must land on the dummy");
                for (int i = 0; i < h.Events.Landed.Count; i++)
                {
                    if (h.Events.Landed[i].Target != dummy.Id) continue;
                    Assert.AreEqual(ReactionKind.HeavyStagger, h.Events.Landed[i].Reaction,
                        "a target with no reportable down-state takes the stagger, never the knockdown");
                }
                Assert.AreEqual(ReactionKind.Knockdown, ImpactProfile.ReactionFor(InterruptClass.Heavy, DamageClass.High),
                    "and the class rule itself is unchanged — the refusal is the resolver's, where the invariant lives");
            }
        }

        [Test]
        public void AKnockdownCannotChainLockThePlayer()
        {
            // The one reaction long enough to matter: 96 ticks against 29 ticks of post-hit protection, so a charging
            // boss gets three more contacts in before the player can act. Two things stop that becoming a loop, and
            // both are asserted here: a hit on a DOWNED player changes no state at all, and a second knockdown is
            // refused (downgraded to a stagger) until the lockout has run.
            //
            // The step is authored at 5 damage so the sequence can run to its end without killing the player. That is
            // legitimate data, not a fudge: DamageClass.High is "damage >= 24 OR guardPressure >= 40" and gp 52 alone
            // satisfies it (SHARED_CONTRACTS §4).
            using (CombatHarness h = new CombatHarness())
            {
                AttackDefinition rush = BossStep("test.kd_chain", 5f, RushGuardPressure, InterruptClass.Heavy, DamageClass.High, Reach);
                h.Resolver.RegisterAttack(rush);
                ScriptedAttacker attacker = h.AddAttacker(new Vector3(0f, 0f, StandMetres), 180f);

                long downAt = h.Tick;
                Assert.AreEqual(ReactionKind.Knockdown, Hit(h, attacker, rush), "the first charge puts the player down");
                Assert.AreEqual(PlayerState.Knockdown, h.State.State);

                // Past post-hit protection (29 ticks) but still well inside the 96-tick knockdown.
                h.Step(35);
                Assert.AreEqual(PlayerState.Knockdown, h.State.State, "still down");
                Assert.AreEqual(ReactionKind.None, Hit(h, attacker, rush), "a hit on a downed player must not re-trip or stand them up");
                Assert.AreEqual(PlayerState.Knockdown, h.State.State, "and it must leave them exactly where they were");

                // The knockdown ends on its own schedule whatever landed on top of it.
                int up = h.StepUntil(PlayerState.Locomotion, 200);
                Assert.GreaterOrEqual(up, 0, "the player must get up");
                Assert.LessOrEqual(h.Tick - downAt, PlayerClipTable.KnockdownTicks + 8,
                    "being hit while down must not extend the time on the floor");

                // On their feet, but inside the lockout: a qualifying hit staggers instead of tripping again.
                Assert.Less(h.Tick - downAt, CombatResolver.KnockdownLockoutTicks, "this arm has to run inside the lockout to mean anything");
                Assert.AreEqual(ReactionKind.HeavyStagger, Hit(h, attacker, rush), "inside the lockout a qualifying hit staggers");

                // Past it, the fight is allowed to do it again.
                h.StepUntil(() => h.Tick - downAt > CombatResolver.KnockdownLockoutTicks, 400);
                Assert.AreEqual(ReactionKind.Knockdown, Hit(h, attacker, rush), "past the lockout it can happen again");
            }
        }

        /// <summary>
        /// Runs one attack instance to contact and returns the reaction the resolver published. The attacker is placed
        /// back at its stand-off first, because the previous hit pushed the player out of its reach — which is exactly
        /// what a boss's own Reposition does, and without it the second half of a chain test measures nothing.
        /// </summary>
        private static ReactionKind Hit(CombatHarness h, ScriptedAttacker attacker, AttackDefinition def)
        {
            attacker.Teleport(h.Motor.Position + new Vector3(0f, 0f, StandMetres), 180f);
            int before = h.Events.Landed.Count;
            attacker.BeginAttack(def, h.Tick + 1);
            int waited = h.StepUntil(() => h.Events.Landed.Count > before, def.Ticks.RecoveryEnd + 4);
            Assert.GreaterOrEqual(waited, 0, "the scripted hit must land");
            return h.Events.Landed[h.Events.Landed.Count - 1].Reaction;
        }

        [Test]
        public void TheLockoutIsTheClipPlusOneWholeDodge()
        {
            // The constant is derived, and this is the assertion that keeps it derived: 96 ticks of hurt_knockdown plus
            // one complete roll of agency. If B4 re-times the clip or B2 re-times the dodge, this fails rather than
            // drifting into a number nobody can explain.
            PlayerBaselineDefinition baseline = CombatHarness.SharedCatalog.Player;
            Assert.AreEqual(PlayerClipTable.KnockdownTicks + baseline.DodgeDurationTicks, CombatResolver.KnockdownLockoutTicks,
                "KnockdownLockoutTicks must stay hurt_knockdown (96) + the authored dodge duration (" + baseline.DodgeDurationTicks + ")");
            Assert.Greater(CombatResolver.KnockdownLockoutTicks, PlayerClipTable.KnockdownTicks,
                "a lockout shorter than the knockdown itself would not be a lockout");
        }

        // ---------------------------------------------------------------- F-6: directional hurt

        [Test]
        public void AHitFromBehindNoLongerFlinchesForward()
        {
            using (CombatHarness h = new CombatHarness())
            {
                // Player at the origin facing +Z; the attacker stands behind it at -Z.
                AttackDefinition def = BossStep("test.hurt_from_behind", 12f, 16f, InterruptClass.Light, DamageClass.Low, Reach);
                Land(h, def, new Vector3(0f, 0f, -StandMetres), 0f);
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(ReactionKind.LightStagger, h.Events.Landed[0].Reaction);

                float pushYaw = CapsuleMath.WrapDegrees(CapsuleMath.ForwardToYaw(h.State.StateDirection) - h.Motor.Yaw);
                string clip = PlayerClipTable.ClipFor(PlayerState.HurtLight, null, h.Player.Weapon, false, 0f, pushYaw);
                TestContext.Out.WriteLine("EVIDENCE F-6 hit from behind: push yaw " + pushYaw.ToString("0.0") + " deg -> " + clip
                    + " (before Wave F: always " + PlayerClipTable.HurtFrontClip + ")");
                Assert.AreEqual(PlayerClipTable.HurtBackClip, clip, "a blow from behind throws the player forward, so it plays hurt_back");
                Assert.AreNotEqual(PlayerClipTable.HurtFrontClip, clip);
            }
        }

        [Test]
        public void AllFourQuadrantsResolveAndMirrorTheDodge()
        {
            // The push points away from the attacker, so the quadrants are the dodge's mirrored. Boundaries are shared
            // with PlayerLocomotion.DodgeClip on purpose: two answers to "which of four directions" in one kit is a bug.
            Assert.AreEqual(PlayerClipTable.HurtBackClip, PlayerClipTable.HurtClip(0f));
            Assert.AreEqual(PlayerClipTable.HurtBackClip, PlayerClipTable.HurtClip(44f));
            Assert.AreEqual(PlayerClipTable.HurtBackClip, PlayerClipTable.HurtClip(-44f));
            Assert.AreEqual(PlayerClipTable.HurtLeftClip, PlayerClipTable.HurtClip(90f));
            Assert.AreEqual(PlayerClipTable.HurtRightClip, PlayerClipTable.HurtClip(-90f));
            Assert.AreEqual(PlayerClipTable.HurtFrontClip, PlayerClipTable.HurtClip(180f));
            Assert.AreEqual(PlayerClipTable.HurtFrontClip, PlayerClipTable.HurtClip(-180f));
            Assert.AreEqual(PlayerClipTable.HurtFrontClip, PlayerClipTable.HurtClip(136f));

            // The unfinished_hurt_light alias must no longer be what a light flinch asks for in any direction.
            for (float yaw = -180f; yaw <= 180f; yaw += 5f)
                Assert.AreNotEqual("unfinished_hurt_light", PlayerClipTable.HurtClip(yaw), "yaw " + yaw);
        }

        [Test]
        public void EveryReactionClipIsNowRequiredByTheCrossCheck()
        {
            // The five reaction clips were delivered, imported and visited by nothing, so the prefab generator's
            // clips.json cross-check would not have noticed one going missing.
            System.Collections.Generic.List<string> visited = new System.Collections.Generic.List<string>();
            PlayerClipTable.ForEachRequiredClip(CombatHarness.SharedCatalog.Player, null, (clip, ticks) => visited.Add(clip));
            CollectionAssert.Contains(visited, PlayerClipTable.HurtFrontClip);
            CollectionAssert.Contains(visited, PlayerClipTable.HurtBackClip);
            CollectionAssert.Contains(visited, PlayerClipTable.HurtLeftClip);
            CollectionAssert.Contains(visited, PlayerClipTable.HurtRightClip);
            CollectionAssert.Contains(visited, PlayerClipTable.HurtKnockdownClip);
            CollectionAssert.Contains(visited, PlayerClipTable.HurtHeavyClip);
        }
    }
}
