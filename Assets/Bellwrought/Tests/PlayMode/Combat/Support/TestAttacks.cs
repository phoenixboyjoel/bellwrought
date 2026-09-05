// Bellwrought.Tests.Combat.Support — in-memory boss attack definitions with hand-built capsule tracks (A3 §10.2 "hand-built
// tracks"), shared by the EditMode harness and the PlayMode rig, plus the standard "covers the player" capsule.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Tests.Combat.Support
{
    public static class TestAttacks
    {
        /// <summary>
        /// A capsule in the attacker's root frame that covers the player at the origin when the attacker stands 2 m away and
        /// faces it (world x = 0, z from −1 to 5 for an attacker at (0,0,2) with yaw 180): the standard boss contact shape.
        /// </summary>
        public static readonly Capsule Cover = new Capsule(new Vector3(0f, 1f, -3f), new Vector3(0f, 1f, 3f), 1.5f);

        /// <summary>A very wide capsule across the attacker's facing (x ±6 m, r 2.5) for targets that move sideways (dodge tests).</summary>
        public static readonly Capsule Wide = new Capsule(new Vector3(-6f, 1f, 0f), new Vector3(6f, 1f, 0f), 2.5f);

        /// <summary>Builds a boss attack definition (not registered) with a static track holding <paramref name="localCapsule"/> for the whole timeline.</summary>
        public static AttackDefinition Boss(string id, float damage, float guardPressure, DeflectableBy deflectable, InterruptClass interrupt,
            float activeStart, float activeEnd, float recovery, Capsule localCapsule, bool guardable = true, float perfectGuardBreak = 24f,
            float breakDamage = 0f, bool piercesPostHit = false, bool allowRepeatHits = false)
        {
            CatalogAttack row = new CatalogAttack
            {
                id = id, name = id, owner = "Boss", bossId = "test", category = "Boss", clip = id,
                windUpEnd = activeStart, trackingEnd = 0f,
                active = new[] { new CatalogWindow { start = activeStart, end = activeEnd } },
                recoveryEnd = recovery, maxSweepStep = 0.25f,
                damage = damage, breakDamage = breakDamage, guardPressure = guardable ? guardPressure : 0f, perfectGuardBreak = perfectGuardBreak,
                interruptClass = interrupt.ToString(), damageClass = damage >= 24f || guardPressure >= 40f ? "High" : "Low",
                deflectable = deflectable.ToString(), unguardable = !guardable, piercesPostHit = piercesPostHit, allowRepeatHitsPerTarget = allowRepeatHits,
                hitStop = 0.05f, impulse = 0.2f, accessibilityCue = "audio.test", arc = new CatalogArc { kind = "None" },
            };
            AttackDefinition def = ScriptableObject.CreateInstance<AttackDefinition>();
            def.name = id;
            def.Apply(row);
            int ticks = def.Ticks.RecoveryEnd + 1;
            def.SetHitShapes(TrackBuilder.Static(localCapsule, ticks, ContactBand.Blade), recovery, "");
            return def;
        }

        /// <summary>A hit request against <paramref name="target"/> at the current tick for direct resolver calls.</summary>
        public static HitRequest Request(AttackInstanceId instance, CombatantId attacker, CombatantId target, AttackDefinition def, long tick,
            Vector3 point, Vector3 normal, HurtZone zone = HurtZone.Body, ContactBand band = ContactBand.Blade, float charge = 0f)
        {
            return new HitRequest(instance, attacker, target, def.IdHash, tick, 0.5f, 0, zone, SurfaceFamily.Flesh, band, point, normal, charge, false, 0);
        }
    }

    /// <summary>An ISimulationStep over a delegate (PlayMode rig: move a dummy per tick in the BossBrains phase).</summary>
    public sealed class LambdaStep : Bellwrought.Core.ISimulationStep
    {
        private readonly System.Action<long> _tick;
        public LambdaStep(System.Action<long> tick) { _tick = tick; }
        public void Tick(long tick) { _tick(tick); }
    }

    /// <summary>ICombatDirector for tests: every flag settable.</summary>
    public sealed class TestDirector : ICombatDirector
    {
        public bool PlayerDamage = true;
        public bool TollGain = true;
        public bool Break = true;
        public bool Practice;
        public int Phase;
        public bool PlayerDamageAllowed(long tick) => PlayerDamage;
        public bool TollGainAllowed(long tick) => TollGain;
        public bool BreakAllowed(CombatantId target, long tick) => Break;
        public bool IsPractice => Practice;
        public int PhaseReached => Phase;
    }
}
