// Bellwrought.Tests.EditMode.Bosses — fix wave 2 (critic cycle 1 defect 11 "IPracticeScenario unwired so placement rows are
// ignored" and the P2 hurtbox defect "the leg capsule is what low swings hit at 1.7 m"). Pure logic only: arena-anchor
// resolution (ArenaAnchors / PracticeScenarioPlacement) and the hurtbox geometry rules the definition owns. The component that
// applies them (PracticeEffigyScenario) is PlayMode.
//
// Note on scope: Bellwrought.Bosses may not reference Bellwrought.Combat (SHARED_CONTRACTS §9), so these tests cannot sweep a
// real synthesized weapon track against the hurtboxes. That cross-check was run offline against Data/Weapons/attacks.json with
// a Python mirror of HitDetection (results and the script path are in Docs/WaveB/B5_fixwave2_report.md); what is pinned here is
// the invariant the definition is responsible for: the body is the first overlap everywhere a kit swing can cross the effigy,
// and the plinth stops well below that band.
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class EffigyPlacementAndHurtboxTests
    {
        /// <summary>Lowest and highest grip height in Data/Weapons/attacks.json (maul.dodgeattack 0.85 → maul.art.land 1.30).</summary>
        private const float LowestKitGripHeight = 0.85f;
        private const float HighestKitGripHeight = 1.30f;
        /// <summary>Fattest capsule in any kit chain: the Grave Maul head (radius 0.22).</summary>
        private const float FattestKitCapsuleRadius = 0.22f;

        /// <summary>The shipped hurtbox track, taken from the static authoring method so these tests need no ScriptableObject.</summary>
        private static HurtboxCapsule[] Shipped()
        {
            return PracticeEffigyDefinition.DefaultHurtboxes();
        }

        // ------------------------------------------------------------------ hurtboxes

        [Test]
        public void Hurtboxes_ValidateClean_AndKeepTheAuthoredZoneSet()
        {
            HurtboxCapsule[] hbs = Shipped();
            List<string> problems = new List<string>();
            PracticeEffigyDefinition.ValidateHurtboxes("effigy", hbs, problems);
            Assert.AreEqual(0, problems.Count, string.Join(" | ", problems.ToArray()));
            Assert.AreEqual(3, hbs.Length);
            Assert.AreEqual(HurtZone.Body, hbs[0].zone, "the body must be first: HitDetection keeps the first overlap inside a sub-step");
            Assert.AreEqual(HurtZone.Leg, hbs[1].zone);
            Assert.AreEqual(HurtZone.Head, hbs[2].zone);
            Assert.AreEqual(SurfaceFamily.Iron, hbs[0].surface);
            Assert.AreEqual(SurfaceFamily.Stone, hbs[1].surface);
            Assert.AreEqual(SurfaceFamily.Brass, hbs[2].surface);
        }

        [Test]
        public void Hurtboxes_LegCapsuleStopsBelowEveryKitSwing()
        {
            HurtboxCapsule leg = Shipped()[1];
            float top = Mathf.Max(leg.a.y, leg.b.y) + leg.radius;
            Assert.AreEqual(0.62f, top, 1e-4f, "plinth top (critic cycle 1 shipped 0.45 + 0.55 = 1.00 m)");
            Assert.LessOrEqual(top, PracticeEffigyDefinition.MaxLegHurtboxTopMetres, "the documented Leg budget");
            Assert.Less(top + FattestKitCapsuleRadius, LowestKitGripHeight,
                "even the maul head swept at the lowest kit grip height cannot reach the plinth from grip level");
        }

        [Test]
        public void Hurtboxes_ValidateRejectsALegCapsuleThatClimbsBackIntoTheSwingBand()
        {
            HurtboxCapsule[] bad = PracticeEffigyDefinition.DefaultHurtboxes();
            bad[1].b = new Vector3(0f, 0.45f, 0f);
            bad[1].radius = 0.55f;                       // exactly the critic-cycle-1 capsule
            List<string> problems = new List<string>();
            PracticeEffigyDefinition.ValidateHurtboxes("effigy", bad, problems);
            Assert.AreEqual(1, problems.Count, string.Join(" | ", problems.ToArray()));
            StringAssert.Contains("would register as leg hits", problems[0]);
        }

        [Test]
        public void Hurtboxes_ValidateRejectsALegCapsuleAheadOfTheBody()
        {
            HurtboxCapsule[] all = PracticeEffigyDefinition.DefaultHurtboxes();
            HurtboxCapsule[] bad = { all[1], all[0], all[2] };
            List<string> problems = new List<string>();
            PracticeEffigyDefinition.ValidateHurtboxes("effigy", bad, problems);
            Assert.AreEqual(1, problems.Count, string.Join(" | ", problems.ToArray()));
            StringAssert.Contains("precedes the body", problems[0]);
        }

        [Test]
        public void Hurtboxes_BodyIsTheFirstOverlapAcrossTheWholeKitSwingBand()
        {
            HurtboxCapsule[] hbs = Shipped();
            // A swing crossing the effigy axis at height y, using the fattest kit capsule so this is the pessimistic case.
            for (float y = LowestKitGripHeight; y <= HighestKitGripHeight + 1e-4f; y += 0.01f)
            {
                HurtZone zone; string id;
                Assert.IsTrue(FirstOverlap(hbs, y, FattestKitCapsuleRadius, out id, out zone), "nothing overlapped at y=" + y.ToString("0.00"));
                Assert.AreEqual(HurtZone.Body, zone, "y=" + y.ToString("0.00") + " resolved on '" + id + "' — body contacts must be the normal case");
            }
            // and well outside it too: everything from just above the plinth to just under the crown is body
            for (float y = 0.30f; y <= 1.90f; y += 0.05f)
            {
                HurtZone zone; string id;
                Assert.IsTrue(FirstOverlap(hbs, y, 0.09f, out id, out zone), "nothing overlapped at y=" + y.ToString("0.00"));
                Assert.AreEqual(HurtZone.Body, zone, "y=" + y.ToString("0.00") + " resolved on '" + id + "'");
            }
        }

        [Test]
        public void Hurtboxes_GroundSlamsStillReachThePlinth_AndOverheadsStillReachTheCrown()
        {
            HurtboxCapsule[] hbs = Shipped();
            HurtZone zone; string id;
            Assert.IsTrue(FirstOverlap(hbs, 0.15f, 0.09f, out id, out zone), "a ground slam at 0.15 m must hit something");
            Assert.AreEqual(HurtZone.Leg, zone, "the Leg zone stays reachable (BALANCE zone multipliers are not dead data)");
            Assert.IsTrue(FirstOverlap(hbs, 2.20f, 0.09f, out id, out zone), "an overhead descending at 2.20 m must hit something");
            Assert.AreEqual(HurtZone.Head, zone, "the crown carries the riposte weak-point multiplier");
        }

        [Test]
        public void Hurtboxes_ZoneMultipliersAreUnchangedByFixWave2()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                Assert.AreEqual(1f, def.ZoneMultiplier(HurtZone.Body).Health, 1e-4f);
                Assert.AreEqual(1f, def.ZoneMultiplier(HurtZone.Body).Break, 1e-4f);
                Assert.AreEqual(1f, def.ZoneMultiplier(HurtZone.Head).Health, 1e-4f);
                Assert.AreEqual(1f, def.ZoneMultiplier(HurtZone.Leg).Health, 1e-4f);
                Assert.AreEqual(1f, def.ZoneMultiplier(HurtZone.WeakPoint).Health, 1e-4f, "unlisted zones are 1/1");
                Assert.AreEqual(1.15f, def.breakProfile.riposteWeakPointHealthMultiplier, 1e-4f, "the head bonus is the riposte window's, per BALANCE §7");
                Assert.AreEqual(3, def.hurtboxes.Length, "the asset ships the authored track");
                Assert.AreEqual(HurtZone.Body, def.hurtboxes[0].zone);
            }
            finally { Object.DestroyImmediate(def); }
        }

        /// <summary>
        /// Mirrors HitDetection's per-sub-step rule for one horizontal swing capsule crossing the effigy axis at
        /// <paramref name="height"/>: the first hurtbox in array order that overlaps wins. Repeated here because
        /// Bellwrought.Bosses may not reference Bellwrought.Combat (so CapsuleMath is out of reach).
        /// </summary>
        private static bool FirstOverlap(HurtboxCapsule[] hbs, float height, float radius, out string id, out HurtZone zone)
        {
            Vector3 a = new Vector3(-1.5f, height, 0f);
            Vector3 b = new Vector3(1.5f, height, 0f);
            for (int i = 0; i < hbs.Length; i++)
            {
                HurtboxCapsule h = hbs[i];
                if (SegmentDistance(a, b, h.a, h.b) <= radius + h.radius)
                {
                    id = h.id;
                    zone = h.zone;
                    return true;
                }
            }
            id = "";
            zone = HurtZone.Body;
            return false;
        }

        private static float SegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            const float eps = 1e-9f;
            float s, t;
            if (a <= eps && e <= eps) return r.magnitude;
            if (a <= eps) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= eps) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    s = den > eps ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        // ------------------------------------------------------------------ arena anchors

        private static void AssertPosition(Vector3 expected, Vector3 actual, string what)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-3f, what + " x");
            Assert.AreEqual(expected.y, actual.y, 1e-3f, what + " y");
            Assert.AreEqual(expected.z, actual.z, 1e-3f, what + " z");
        }

        [Test]
        public void Anchors_ResolveTheContractsVocabulary()
        {
            Vector3 p;
            Assert.IsTrue(ArenaAnchors.TryResolve("center", Vector3.zero, 14f, 1.5f, out p));
            AssertPosition(Vector3.zero, p, "center");
            Assert.IsTrue(ArenaAnchors.TryResolve("", Vector3.zero, 14f, 1.5f, out p), "an empty anchor is the centre");
            AssertPosition(Vector3.zero, p, "empty");
            Assert.IsTrue(ArenaAnchors.TryResolve(null, Vector3.zero, 14f, 1.5f, out p));
            AssertPosition(Vector3.zero, p, "null");

            Assert.IsTrue(ArenaAnchors.TryResolve("edge.north", Vector3.zero, 14f, 1.5f, out p));
            AssertPosition(new Vector3(0f, 0f, 12.5f), p, "north = +Z, 1.5 m inside the 14 m radius");
            Assert.IsTrue(ArenaAnchors.TryResolve("edge.east", Vector3.zero, 14f, 1.5f, out p));
            AssertPosition(new Vector3(12.5f, 0f, 0f), p, "east = +X");
            Assert.IsTrue(ArenaAnchors.TryResolve("EDGE.South ", Vector3.zero, 14f, 1.5f, out p), "anchors are case- and space-insensitive");
            AssertPosition(new Vector3(0f, 0f, -12.5f), p, "south");
            Assert.IsTrue(ArenaAnchors.TryResolve("corner.nw", Vector3.zero, 14f, 1.5f, out p));
            AssertPosition(new Vector3(-12.5f * 0.70710678f, 0f, 12.5f * 0.70710678f), p, "corner.nw");

            Assert.IsFalse(ArenaAnchors.TryResolve("edge.up", Vector3.zero, 14f, 1.5f, out p), "unknown anchors are refused, not guessed");
            Assert.IsFalse(ArenaAnchors.IsKnown("corner.n"));
            Assert.IsTrue(ArenaAnchors.IsKnown("corner.se"));

            Assert.IsTrue(ArenaAnchors.TryResolve("edge.north", Vector3.zero, 1f, 1.5f, out p), "an inset larger than the radius clamps to the centre");
            AssertPosition(Vector3.zero, p, "over-inset");
        }

        [Test]
        public void Anchors_YawFollowsUnityConvention()
        {
            Assert.AreEqual(Vector3.forward.z, ArenaAnchors.ForwardFromYaw(0f).z, 1e-4f, "0° faces +Z (north)");
            Assert.AreEqual(1f, ArenaAnchors.ForwardFromYaw(90f).x, 1e-4f, "90° faces +X (east)");
            Assert.AreEqual(-1f, ArenaAnchors.ForwardFromYaw(180f).z, 1e-4f);
            Assert.AreEqual(-1f, ArenaAnchors.ForwardFromYaw(270f).x, 1e-4f);
            Assert.AreEqual(90f, ArenaAnchors.NormalizeYaw(-270f), 1e-4f);
            Assert.AreEqual(10f, ArenaAnchors.NormalizeYaw(370f), 1e-4f);
            Assert.AreEqual(0f, ArenaAnchors.NormalizeYaw(360f), 1e-4f);
        }

        // ------------------------------------------------------------------ scenario placement resolution

        private static ScenarioPlacement Rows(string playerAnchor, float playerYaw, string bossAnchor, float bossYaw)
        {
            ScenarioPlacement p = new ScenarioPlacement();
            p.player = new ScenarioActorPlacement { arenaPos = playerAnchor, facingDeg = playerYaw };
            p.boss = new ScenarioActorPlacement { arenaPos = bossAnchor, facingDeg = bossYaw };
            return p;
        }

        /// <summary>
        /// Every F1 catalog row places both actors at "center". Resolution must reproduce the Combat Lab's hand placement
        /// exactly — LabSceneBuilder puts the player at (0,0,0) yaw 0 and the effigy at (0,0,1.7) yaw 180 — so wiring the
        /// scenario cannot move the actors the captures were scored at.
        /// </summary>
        [Test]
        public void Placement_SameAnchorPutsTheBossAtKitSpacingFacingThePlayer()
        {
            string note;
            ResolvedPlacement r = PracticeScenarioPlacement.Resolve(Rows("center", 0f, "center", 0f), Vector3.zero, 14f, 1.5f, 1.7f, out note);
            Assert.IsTrue(r.Coincident);
            AssertPosition(Vector3.zero, r.PlayerPosition, "player");
            Assert.AreEqual(0f, r.PlayerYawDegrees, 1e-4f);
            Assert.AreEqual(0f, r.BossPosition.x, 1e-4f);
            Assert.AreEqual(1.7f, r.BossPosition.z, 1e-4f, "LabSceneBuilder.EffigyStart");
            Assert.AreEqual(180f, r.BossYawDegrees, 1e-4f, "the effigy faces the player");
            Assert.AreEqual(-1f, ArenaAnchors.ForwardFromYaw(r.BossYawDegrees).z, 1e-4f);
            StringAssert.Contains("1.70 m ahead of the player", note);
        }

        [Test]
        public void Placement_StandoffFollowsThePlayersFacing()
        {
            string note;
            ResolvedPlacement r = PracticeScenarioPlacement.Resolve(Rows("center", 90f, "center", 0f), Vector3.zero, 14f, 1.5f, 2.1f, out note);
            Assert.AreEqual(2.1f, r.BossPosition.x, 1e-4f, "a glaive row asks for 2.1 m and gets it along the player's facing");
            Assert.AreEqual(0f, r.BossPosition.z, 1e-3f);
            Assert.AreEqual(270f, r.BossYawDegrees, 1e-4f, "still facing the player");
        }

        [Test]
        public void Placement_DistinctAnchorsAreHonouredLiterally()
        {
            string note;
            ResolvedPlacement r = PracticeScenarioPlacement.Resolve(Rows("edge.south", 0f, "edge.north", 180f), Vector3.zero, 14f, 1.5f, 1.7f, out note);
            Assert.IsFalse(r.Coincident);
            Assert.AreEqual(-12.5f, r.PlayerPosition.z, 1e-3f);
            Assert.AreEqual(12.5f, r.BossPosition.z, 1e-3f);
            Assert.AreEqual(0f, r.PlayerYawDegrees, 1e-4f);
            Assert.AreEqual(180f, r.BossYawDegrees, 1e-4f, "the boss row's own facingDeg is used when the anchors differ");
            Assert.AreEqual("", note, "nothing to explain");
        }

        [Test]
        public void Placement_UnknownAnchorsFallBackToTheCentreAndSaySo()
        {
            string note;
            ResolvedPlacement r = PracticeScenarioPlacement.Resolve(Rows("edge.up", 0f, "center", 0f), Vector3.zero, 14f, 1.5f, 1.7f, out note);
            AssertPosition(Vector3.zero, r.PlayerPosition, "player");
            Assert.IsTrue(r.Coincident, "an unknown player anchor becomes the centre, which the boss row also names");
            StringAssert.Contains("unknown player anchor", note);
        }

        [Test]
        public void Placement_NullBlockIsTreatedAsCentreCentre()
        {
            string note;
            ResolvedPlacement r = PracticeScenarioPlacement.Resolve(null, Vector3.zero, 14f, 1.5f, 1.7f, out note);
            AssertPosition(Vector3.zero, r.PlayerPosition, "player");
            Assert.AreEqual(1.7f, r.BossPosition.z, 1e-3f);
            Assert.IsTrue(r.Coincident);
        }

        [Test]
        public void Placement_HonoursAnOffCentreArena()
        {
            string note;
            Vector3 centre = new Vector3(5f, 0f, -3f);
            ResolvedPlacement r = PracticeScenarioPlacement.Resolve(Rows("center", 0f, "center", 0f), centre, 14f, 1.5f, 1.7f, out note);
            AssertPosition(centre, r.PlayerPosition, "player");
            AssertPosition(new Vector3(5f, 0f, -1.3f), r.BossPosition, "boss");
        }
    }
}
