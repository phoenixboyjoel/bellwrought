// F1-08 / R-027: the baked hit-shape track IS the rendered weapon, so the simulated contact tick and the rendered
// contact tick agree by construction rather than by tuning. These tests cover the pure bake (Bellwrought.Combat);
// the clip sampling itself lives in Bellwrought.Combat.Editor.HitShapeBaker and needs the editor and the imported
// FBX, so root verifies that half by regenerating and re-capturing.
//
// What each test proves is written above it. The headline is EM_HitShapeBake_ChargedContactMatchesRenderedContact:
// it runs the REAL HitDetection over a baked track and a RenderSocketProbe-shaped sweep over the same socket motion,
// against the Practice Effigy's body capsule at the vigil kit's 1.55 m standoff, and shows the delta collapse from
// the measured -2 ticks (synthesized placeholder) to 0 (baked).
using System;
using System.IO;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class HitShapeBakeTests
    {
        // The vigil blade rig as exported (sk_vigil_blade.fbx.export.json → weaponChain.sockets), which is NOT what the
        // authored chain rest lengths say (attacks.json: 0.15 / 0.75 / 1.35). That difference is one half of R-027.
        private static readonly string[] VigilSocketNames = { "wpn_base", "wpn_mid", "wpn_tip" };
        private static readonly float[] VigilSocketDistances = { 0.10f, 0.725f, 1.35f };

        /// <summary>Practice Effigy body capsule (PracticeEffigyDefinition.DefaultHurtboxes) at the vigil standoff (TimelineInputSource.StandoffMetres).</summary>
        private const float VigilStandoffMetres = 1.55f;
        private static Capsule EffigyBody => new Capsule(new Vector3(0f, 0.85f, VigilStandoffMetres), new Vector3(0f, 1.45f, VigilStandoffMetres), 0.5f);

        /// <summary>Mirror of RenderSocketProbe.SweepStepMetres; Bellwrought.Combat tests may not reference Bellwrought.Capture.</summary>
        private const float RenderSweepStepMetres = 0.15f;

        /// <summary>
        /// Easing exponent of the fixture's rendered arc. Real animation is eased; the synthesizer's arc is linear in u,
        /// which is why the placeholder runs ahead of the blade. 2.75 puts both contacts mid-tick (T_vis at u≈0.6,
        /// T_hit at u≈0.67), so neither sits on a tick boundary where float noise could move it.
        /// </summary>
        private const float RenderedEase = 2.75f;

        // ---------------------------------------------------------------------------------------------------------
        // 1. The capsule at tick N is the socket pair at tick N — the whole point of the bake.
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_CapsulesAreTheSocketsAtEveryTick()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            AttackDefinition def = cat.Find("vigil.charged");
            WeaponDefinition weapon = cat.WeaponOf(def);
            Assert.IsNotNull(def, "vigil.charged is in attacks.json");
            Assert.IsNotNull(weapon);

            SocketMotion motion = EasedOverhead(def, VigilSocketNames, VigilSocketDistances, RenderedEase);
            string problem;
            BakeOutcome outcome;
            HitShapeTrack track = HitShapeBake.Build(def, weapon, motion, "unfinished_vigil_heavy_charged", out problem, out outcome);

            Assert.IsNull(problem, "bake reported: " + problem);
            Assert.AreEqual(BakeOutcome.Baked, outcome);
            Assert.AreEqual(HitShapeSource.Baked, track.Source);
            Assert.AreEqual("unfinished_vigil_heavy_charged", track.SourceClip);
            Assert.AreEqual(weapon.ChainLength, track.ChainLength);

            for (int tick = 0; tick < track.SampleCount; tick++)
            {
                for (int c = 0; c < weapon.ChainLength; c++)
                {
                    CapsuleChainLink link = weapon.ChainLink(c);
                    Capsule cap; ContactBand band;
                    Assert.IsTrue(track.TryGetLocal(tick, c, out cap, out band), "capsule " + c + " present at tick " + tick);
                    Vector3 a = motion.Get(tick, motion.IndexOf(link.fromSocket));
                    Vector3 b = motion.Get(tick, motion.IndexOf(link.toSocket));
                    // Tolerance is float slack, not a fudge: the bake copies the samples, it does not re-derive them.
                    Assert.Less((cap.A - a).magnitude, 1e-6f, "tick " + tick + " link " + c + " end A is the '" + link.fromSocket + "' socket");
                    Assert.Less((cap.B - b).magnitude, 1e-6f, "tick " + tick + " link " + c + " end B is the '" + link.toSocket + "' socket");
                    Assert.AreEqual(link.radius, cap.Radius, 1e-6f);
                    Assert.AreEqual(link.band, band);
                    Assert.AreEqual(link.shapeSet, track.ShapeSetOf(c));
                }
            }
            Assert.AreEqual(0f, HitShapeBake.MaxSocketError(track, weapon, motion), 1e-6f);
        }

        // ---------------------------------------------------------------------------------------------------------
        // 2. A baked track is interchangeable with a synthesized one: same tick domain, and it passes V-7.
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_CoversTheSameTicksAsTheSynthesizer()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            string[] ids = { "vigil.light1", "vigil.charged", "maul.heavy", "glaive.light3" };
            for (int i = 0; i < ids.Length; i++)
            {
                AttackDefinition def = cat.Find(ids[i]);
                WeaponDefinition weapon = cat.WeaponOf(def);
                HitShapeTrack synth = HitShapeSynthesizer.Synthesize(def, weapon);
                Assert.AreEqual(synth.SampleCount, HitShapeBake.SampleCountFor(def), ids[i] + ": bake and synthesizer must cover the same ticks");

                SocketMotion motion = EasedOverhead(def, SocketNamesOf(weapon), SocketDistancesOf(weapon), 2f);
                string problem;
                BakeOutcome outcome;
                HitShapeTrack baked = HitShapeBake.Build(def, weapon, motion, "clip", out problem, out outcome);
                Assert.IsNull(problem, ids[i] + ": " + problem);
                Assert.AreEqual(synth.SampleCount, baked.SampleCount, ids[i]);
                AttackTicks t = def.Ticks;
                string v7;
                Assert.IsTrue(baked.Validate(t.FirstActiveStart, t.LastActiveEnd, out v7), ids[i] + ": V-7 " + v7);
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // 3. Contact bands are B2's data and survive the bake, including the zero-scale pass-through (fix wave 2):
        //    the Maul haft still produces a real capsule with band Haft, and BandScale still reads 0 for it, which is
        //    what makes HitDetection let the head behind it land.
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_KeepsBandsAndTheZeroScalePassThrough()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            AttackDefinition def = cat.Find("maul.heavy");
            WeaponDefinition weapon = cat.WeaponOf(def);
            Assert.IsNotNull(def);
            Assert.AreEqual(2, weapon.ChainLength, "the maul chain is haft + head");

            SocketMotion motion = EasedOverhead(def, SocketNamesOf(weapon), SocketDistancesOf(weapon), 2f);
            string problem;
            BakeOutcome outcome;
            HitShapeTrack track = HitShapeBake.Build(def, weapon, motion, "unfinished_maul_heavy", out problem, out outcome);
            Assert.IsNull(problem, problem);

            bool sawHaft = false, sawHead = false;
            for (int c = 0; c < track.ChainLength; c++)
            {
                ContactBand band = track.BandOf(c);
                Assert.AreEqual(weapon.ChainLink(c).band, band);
                Capsule cap; ContactBand b2;
                Assert.IsTrue(track.TryGetLocal(def.Ticks.FirstActiveStart, c, out cap, out b2), "band " + band + " has a capsule inside the window");
                Assert.Greater(cap.Radius, 0f, "a pass-through band still needs a real capsule or the head behind it cannot be reached");
                if (band == ContactBand.Haft) { sawHaft = true; Assert.AreEqual(0f, HitDetection.BandScale(def, band), 1e-6f, "the maul haft is a pass-through"); }
                if (band == ContactBand.Head) { sawHead = true; Assert.Greater(HitDetection.BandScale(def, band), 0f); }
            }
            Assert.IsTrue(sawHaft && sawHead, "both maul bands survived the bake");
        }

        // ---------------------------------------------------------------------------------------------------------
        // 4. The radial ground disc is not a segment of the weapon and has no socket: it keeps the synthesizer's
        //    placement, band and shape set, so maul.charged / maul.art.land shockwave windows are unchanged.
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_RadialDiscKeepsItsSynthesizedPlacement()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            AttackDefinition def = cat.Find("maul.charged");
            WeaponDefinition weapon = cat.WeaponOf(def);
            Assert.Greater(def.Arc.radialMetres, 0f, "maul.charged authors a radial disc");

            SocketMotion motion = EasedOverhead(def, SocketNamesOf(weapon), SocketDistancesOf(weapon), 2f);
            string problem;
            BakeOutcome outcome;
            HitShapeTrack baked = HitShapeBake.Build(def, weapon, motion, "unfinished_maul_heavy_charged", out problem, out outcome);
            HitShapeTrack synth = HitShapeSynthesizer.Synthesize(def, weapon);
            Assert.IsNull(problem, problem);
            Assert.AreEqual(synth.ChainLength, baked.ChainLength, "chain + one radial capsule");

            int radial = baked.ChainLength - 1;
            Assert.AreEqual(ContactBand.Head, baked.BandOf(radial));
            Assert.AreEqual(1, baked.ShapeSetOf(radial), "the radial window selects shape set 1");
            Capsule bakedDisc, synthDisc; ContactBand bb, sb;
            int tick = def.Ticks.FirstActiveStart;
            Assert.IsTrue(baked.TryGetLocal(tick, radial, out bakedDisc, out bb));
            Assert.IsTrue(synth.TryGetLocal(tick, radial, out synthDisc, out sb));
            Assert.Less((bakedDisc.A - synthDisc.A).magnitude, 1e-6f, "the disc did not move");
            Assert.AreEqual(synthDisc.Radius, bakedDisc.Radius, 1e-6f);
        }

        // ---------------------------------------------------------------------------------------------------------
        // 5. A socket the chain names but the rig does not carry is a reported failure, never a guessed capsule.
        //    (This is the case the glaive would hit if wpn_hook were missing from the imported rig.)
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_MissingSocketRefusesToBake()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            AttackDefinition def = cat.Find("vigil.charged");
            WeaponDefinition weapon = cat.WeaponOf(def);

            // Only base and tip were found on the rig: the base→mid link cannot be baked.
            SocketMotion motion = EasedOverhead(def, new[] { "wpn_base", "wpn_tip" }, new[] { 0.10f, 1.35f }, 2f);
            string problem;
            BakeOutcome outcome;
            HitShapeTrack track = HitShapeBake.Build(def, weapon, motion, "clip", out problem, out outcome);
            Assert.IsNull(track, "no track is emitted when a socket is missing");
            Assert.AreEqual(BakeOutcome.Fallback, outcome);
            StringAssert.Contains("wpn_mid", problem);

            // A socket that exists in the name table but was never sampled counts as missing too.
            SocketMotion unsampled = new SocketMotion(VigilSocketNames, 4);
            HitShapeTrack none = HitShapeBake.Build(def, weapon, unsampled, "clip", out problem, out outcome);
            Assert.IsNull(none);
            Assert.AreEqual(BakeOutcome.Fallback, outcome);
        }

        // ---------------------------------------------------------------------------------------------------------
        // 6. Attacks with nothing that can hit (dodge, phial, the stances) bake to an empty track and are not a
        //    fallback — the same answer the synthesizer gives today.
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_AttacksWithNoShapesBakeEmpty()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            string[] ids = { "player.dodge", "player.phial", "vigil.art.stance", "maul.art.leap" };
            for (int i = 0; i < ids.Length; i++)
            {
                AttackDefinition def = cat.Find(ids[i]);
                Assert.IsNotNull(def, ids[i]);
                WeaponDefinition weapon = cat.WeaponOf(def);
                Assert.IsTrue(HitShapeBake.HasNoShapes(def, weapon), ids[i] + " has no hitting capsules");
                string problem;
                BakeOutcome outcome;
                HitShapeTrack track = HitShapeBake.Build(def, weapon, null, "", out problem, out outcome);
                Assert.AreEqual(BakeOutcome.NoShapes, outcome, ids[i]);
                Assert.IsTrue(track.IsEmpty, ids[i]);
                Assert.IsNull(problem);
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // 7. THE GATE. Same rendered motion, two tracks. The synthesized placeholder makes the simulation register the
        //    hit 2 ticks before the blade arrives (R-027's charged row); the baked track lands within 1 tick, which is
        //    the rule in BALANCE. The simulated side is the real HitDetection driven by the real vigil.charged
        //    timeline; the rendered side is RenderSocketProbe's sweep re-expressed here (its assembly is out of reach
        //    for a Combat test).
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_HitShapeBake_ChargedContactMatchesRenderedContact()
        {
            CombatCatalog cat = CombatHarness.FreshCatalog();
            AttackDefinition def = cat.Find("vigil.charged");
            WeaponDefinition weapon = cat.WeaponOf(def);
            Assert.IsNotNull(def);

            SocketMotion motion = EasedOverhead(def, VigilSocketNames, VigilSocketDistances, RenderedEase);
            string problem;
            BakeOutcome outcome;
            HitShapeTrack baked = HitShapeBake.Build(def, weapon, motion, "unfinished_vigil_heavy_charged", out problem, out outcome);
            Assert.IsNull(problem, problem);

            float renderU;
            int tVis = RenderedContactTick(motion, weapon, EffigyBody, HitShapeBake.SampleCountFor(def), out renderU);
            Assert.GreaterOrEqual(tVis, 0, "the rendered blade reaches the effigy body at 1.55 m");

            int tHitBaked = SimContactTick(def, weapon, baked);
            Assert.GreaterOrEqual(tHitBaked, 0, "the baked track registers a hit");
            int bakedDelta = tHitBaked - tVis;

            HitShapeTrack synthesized = HitShapeSynthesizer.Synthesize(def, weapon);
            int tHitSynth = SimContactTick(def, weapon, synthesized);
            Assert.GreaterOrEqual(tHitSynth, 0, "the synthesized track registers a hit");
            int synthDelta = tHitSynth - tVis;

            // Negative control: without this the test could pass on a rendered motion that happens to match the arc.
            Assert.Less(synthDelta, 0, "the placeholder leads the blade (R-027); T_hit " + tHitSynth + " vs T_vis " + tVis);
            Assert.GreaterOrEqual(Math.Abs(synthDelta), 2,
                "the placeholder reproduces the measured charged lead; T_hit " + tHitSynth + " vs T_vis " + tVis);
            // The fix: geometry, not tolerance.
            Assert.LessOrEqual(Math.Abs(bakedDelta), 1,
                "baked contact is within 1 tick of the rendered contact; T_hit " + tHitBaked + " vs T_vis " + tVis);
        }

        // ---------------------------------------------------------------------------------------------------------
        // 8. The clips.json contact reader: real file, real rows, and null contact ticks stay distinguishable from 0.
        // ---------------------------------------------------------------------------------------------------------
        [Test]
        public void EM_ClipContactTable_ReadsContactWindowsAndNulls()
        {
            string path = Path.Combine(Application.dataPath, "Bellwrought", "Art", "Generated", "Player", "clips.json");
            if (!File.Exists(path))
            {
                Assert.Ignore("clips.json is not delivered in this checkout");
                return;
            }
            System.Collections.Generic.Dictionary<string, ClipContactRow> rows = ClipContactTable.Parse(File.ReadAllText(path));
            Assert.Greater(rows.Count, 0, "clips.json has clip rows");

            ClipContactRow charged;
            Assert.IsTrue(rows.TryGetValue("unfinished_vigil_heavy_charged", out charged));
            Assert.IsTrue(charged.HasContact);
            Assert.AreEqual("vigil.charged", charged.AttackId);
            Assert.Greater(charged.Ticks, 0);

            // A clip with "contactTick": null must read as "not authored", not as tick 0.
            ClipContactRow death;
            Assert.IsTrue(rows.TryGetValue("unfinished_death", out death));
            Assert.IsFalse(death.HasContact, "a null contactTick is absent, not tick 0");
            Assert.AreEqual(-1, death.ContactTick);

            // The authored window agrees with the timeline the simulation runs (F1-08 cross-check).
            CombatCatalog cat = CombatHarness.FreshCatalog();
            AttackDefinition def = cat.Find("vigil.charged");
            Assert.AreEqual(def.Ticks.FirstActiveStart, charged.ContactTick, "clips.json contactTick is the first active tick");
        }

        // =========================================================================================================
        // fixture helpers
        // =========================================================================================================

        /// <summary>
        /// A plausible RENDERED arc for an attack: the authored start/end pitch and yaw, but eased (u^ease) instead of
        /// linear, on a grip that drops and travels forward, with the sockets at the distances the weapon rig exports.
        /// This is deliberately NOT the synthesizer's arc — that is what makes the comparison meaningful.
        /// </summary>
        private static SocketMotion EasedOverhead(AttackDefinition def, string[] socketNames, float[] distances, float ease)
        {
            int sampleCount = HitShapeBake.SampleCountFor(def);
            SocketMotion motion = new SocketMotion(socketNames, sampleCount);
            AttackTicks t = def.Ticks;
            int start = t.FirstActiveStart;
            int end = t.LastActiveEnd;
            ProceduralArc arc = def.Arc;
            for (int tick = 0; tick < sampleCount; tick++)
            {
                float u = end <= start ? (tick >= start ? 1f : 0f) : Mathf.Clamp01((tick - start) / (float)(end - start));
                float e = Mathf.Pow(u, ease);
                float yaw = arc.startYaw + (arc.endYaw - arc.startYaw) * e;
                float pitch = arc.startPitch + (arc.endPitch - arc.startPitch) * e;
                float yr = yaw * Mathf.Deg2Rad;
                float pr = pitch * Mathf.Deg2Rad;
                Vector3 axis = new Vector3(Mathf.Cos(pr) * Mathf.Sin(yr), Mathf.Sin(pr), Mathf.Cos(pr) * Mathf.Cos(yr));
                Vector3 grip = new Vector3(0.16f, arc.gripHeight - 0.10f * e, 0.18f + 0.12f * e);
                for (int s = 0; s < socketNames.Length; s++) motion.Set(tick, s, grip + axis * distances[s]);
            }
            return motion;
        }

        private static string[] SocketNamesOf(WeaponDefinition weapon)
        {
            System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>(4);
            for (int c = 0; c < weapon.ChainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                if (!names.Contains(link.fromSocket)) names.Add(link.fromSocket);
                if (!names.Contains(link.toSocket)) names.Add(link.toSocket);
            }
            return names.ToArray();
        }

        /// <summary>Socket distances from the grip, taken from the authored chain so every weapon gets a usable fixture.</summary>
        private static float[] SocketDistancesOf(WeaponDefinition weapon)
        {
            string[] names = SocketNamesOf(weapon);
            float[] d = new float[names.Length];
            for (int c = 0; c < weapon.ChainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                d[IndexOf(names, link.fromSocket)] = link.restA.z;
                d[IndexOf(names, link.toSocket)] = link.restB.z;
            }
            return d;
        }

        private static int IndexOf(string[] names, string name)
        {
            for (int i = 0; i < names.Length; i++) if (string.Equals(names[i], name, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>
        /// The first LOCAL tick at which the real HitDetection emits a hit request against the Practice Effigy body
        /// capsule at the vigil standoff, running the attack's own timeline on a static root pose. The measurement is
        /// HitDetection.RequestsEmitted rather than a resolver event, so no damage or Toll policy can colour it.
        /// -1 when nothing lands.
        /// </summary>
        private static int SimContactTick(AttackDefinition def, WeaponDefinition weapon, HitShapeTrack track)
        {
            HitShapeTrack original = def.HitShapes;
            float length = def.ExpectedClipLength;
            string hash = def.ExpectedClipHash;
            try
            {
                def.SetHitShapes(track, length, hash);
                using (CombatHarness h = new CombatHarness(weapon != null ? weapon.WeaponId : WeaponId.VigilBlade))
                {
                    DummyTarget target = h.AddDummy(new Vector3(0f, 0f, VigilStandoffMetres), 180f, false);
                    Capsule body = EffigyBody;
                    // AddHurtbox takes the capsule in the dummy's own frame; at yaw 180 an on-axis capsule is unchanged.
                    target.AddHurtbox(new Vector3(0f, body.A.y, 0f), new Vector3(0f, body.B.y, 0f), body.Radius, HurtZone.Body, SurfaceFamily.Iron);
                    ScriptedAttacker attacker = h.AddAttacker(Vector3.zero, 0f);
                    attacker.Team = Team.Player;
                    long start = h.Tick + 1;
                    attacker.BeginAttack(def, start);
                    int budget = def.Ticks.LastActiveEnd + 6;
                    for (int i = 0; i < budget; i++)
                    {
                        h.Step();
                        if (h.Detection.RequestsEmitted > 0) return (int)(h.Tick - start);
                    }
                    return -1;
                }
            }
            finally
            {
                def.SetHitShapes(original, length, hash);
            }
        }

        /// <summary>
        /// Mirror of Bellwrought.Capture.RenderSocketProbe.Measure at alpha 1: one measurement per rendered frame,
        /// each link swept from its previous-frame pose to the current one in ≤ 0.15 m steps, against the target
        /// hurtbox. The first overlapping frame while the attack timeline runs is the visible contact.
        /// </summary>
        private static int RenderedContactTick(SocketMotion motion, WeaponDefinition weapon, Capsule hurt, int sampleCount, out float subSample)
        {
            subSample = 0f;
            for (int tick = 0; tick < sampleCount; tick++)
            {
                int prev = tick > 0 ? tick - 1 : tick;
                for (int c = 0; c < weapon.ChainLength; c++)
                {
                    CapsuleChainLink link = weapon.ChainLink(c);
                    int f = motion.IndexOf(link.fromSocket);
                    int t = motion.IndexOf(link.toSocket);
                    if (f < 0 || t < 0) continue;
                    float radius = link.radius > 0f ? link.radius : 0.05f;
                    Capsule w0 = new Capsule(motion.Get(prev, f), motion.Get(prev, t), radius);
                    Capsule w1 = new Capsule(motion.Get(tick, f), motion.Get(tick, t), radius);
                    float moved = CapsuleMath.MaxEndpointTravel(in w0, in w1);
                    int k = moved <= 1e-5f ? 1 : (int)Mathf.Ceil(moved / RenderSweepStepMetres);
                    if (k < 1) k = 1;
                    for (int s = 1; s <= k; s++)
                    {
                        float u = s / (float)k;
                        Capsule cap = CapsuleMath.Lerp(in w0, in w1, u);
                        Vector3 point, normal; float dist;
                        if (!CapsuleMath.Overlap(in cap, in hurt, out point, out normal, out dist)) continue;
                        subSample = u;
                        return tick;
                    }
                }
            }
            return -1;
        }
    }
}
