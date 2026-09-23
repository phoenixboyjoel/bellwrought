// Bellwrought.Tests.EditMode — Wave H lane H5. Pins the atmosphere to the SERIALIZED ASSETS, not to the code.
//
// This project's recurring defect is code saying one thing while the asset says another, and Wave H found three more
// of them in the render settings alone:
//   * MorrowfangArenaSceneGenerator carried "enabled by presentation at the phase transition" on a light that no
//     runtime code has ever touched;
//   * PC_RPAsset.asset said MSAA 1 while the shipped default user setting applies MSAA 4 at runtime;
//   * PC_RPAsset.asset pointed URP's quality-level volume profile at Unity's SampleSceneProfile, which carries an
//     active Vignette nobody in this repository authored, in a project whose own research document lists vignette
//     first among the things the reference game deliberately did not use.
//
// So these tests read the committed YAML as text and assert what is IN IT. They deliberately do not reference the
// generator's constants: a test that asks the generator what it intended cannot catch the generator failing to write
// it. Every assertion here fails on HEAD before Wave H, which is the only way to know it is a test and not a comment.
//
// THEY REQUIRE A REGENERATE FIRST. Scenes and prefabs in this project are generator output (D-017), so the arena
// assertions below go green only after Tools\regenerate_unity_content.ps1 has run. That ordering is deliberate: a
// test that tolerated "the generator has not run yet" would pass on a scene that never got the change.
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Rendering
{
    [TestFixture]
    [Category("H5")]
    [Category("Contract")]
    public sealed class ArenaAtmosphereAssetTests
    {
        private static string Root { get { return Path.Combine(Application.dataPath, "Bellwrought"); } }
        private static string ArenaScene { get { return Path.Combine(Root, "Scenes/Bosses/Morrowfang.unity"); } }
        private static string PcAsset { get { return Path.Combine(Root, "Settings/PC_RPAsset.asset"); } }
        private static string MobileAsset { get { return Path.Combine(Root, "Settings/Mobile_RPAsset.asset"); } }
        private static string DefaultProfile { get { return Path.Combine(Root, "Settings/DefaultVolumeProfile.asset"); } }
        private static string CourtyardProfile { get { return Path.Combine(Root, "Settings/CourtyardVolumeProfile.asset"); } }

        // ---------------------------------------------------------------- fog

        [Test]
        public void ArenaFogIsOnAndAuthored()
        {
            string[] lines = Read(ArenaScene);
            Assert.AreEqual(1, Scalar(lines, "m_Fog"), "RenderSettings.fog is off in the arena. It was off in EVERY scene in " +
                "this project, because SkyGenerator.ApplySky wrote RenderSettings.fog = false on every regenerate. " +
                "Fog is the largest single depth cue this frame has and the reason the 88 m skyline stops silhouetting " +
                "at 5.3:1 against a playable space that never exceeds 2:1.");
            Assert.AreEqual(3, Scalar(lines, "m_FogMode"), "fog mode must be 3 = ExponentialSquared (RESEARCH_atmosphere §1.3: " +
                "'less fog at close range, but it increases quicker' — clean footing, dissolved horizon)");
            Assert.AreEqual(0.018f, Scalar(lines, "m_FogDensity"), 0.0005f,
                "fog density must be the authored 0.018: ~5 % at the 12.5 m arena rim, ~93 % at the 88 m bell-city ring");

            // The committed colour was Unity's untouched 50 % grey (0.5, 0.5, 0.5) — neutral, 12x brighter than the
            // zenith, a completely different hue from the horizon, and chosen by nobody.
            Vector3 fog = Colour(lines, "m_FogColor");
            Assert.IsTrue(Mathf.Abs(fog.x - 0.5f) > 0.001f || Mathf.Abs(fog.z - 0.5f) > 0.001f,
                "the fog colour is still Unity's untouched 50 % grey default — neutral, roughly 12x brighter than the " +
                "zenith, a completely different hue from the horizon, and chosen by nobody in this repository");
            Assert.Greater(fog.x, fog.z, "the fog must be WARM (R > B): it reads as the sky's own horizon band, one step lighter");
            Assert.Greater(fog.x, 0.30f, "the fog must be LIGHTER than the scene average (mean luma byte 66-70). " +
                "RESEARCH_atmosphere §4.3: fog darker than the scene reads as smoke or as a bug, not as depth.");
            // The upper bound is SkyGenerator's own rule, not taste: a fog light enough to copy DS3's (205, 183, 172)
            // lifts the 88 m skyline ABOVE the arena wall and inverts the depth order the backdrop exists to create.
            Assert.Less(fog.x, 0.45f, "the fog is bright enough to lift the 88 m skyline above the arena wall; " +
                "the backdrop must stay darker than every wall in the room so the room reads in front of it");
        }

        // ---------------------------------------------------------------- the cast shadow

        [Test]
        public void KeyLightShadowStrengthIsDeepenedButNotBlack()
        {
            // Wave H, root: this originally scanned for a top-level `m_ShadowStrength:`, on the stated assumption that
            // "every Light serializes m_ShadowStrength". Unity does not. It serializes a nested block:
            //
            //   m_Shadows:
            //     m_Type: 2
            //     m_Strength: 0.82
            //
            // so the test failed against a scene that carried the right value all along. The generator was correct and
            // the assertion was reading a key that does not exist — which is the same failure shape this wave found
            // four times in the game itself, arrived at here because no lane may open Unity to see real YAML.
            // Scoped to the block, because a bare `m_Strength:` also appears on other components.
            string[] lines = Read(ArenaScene);
            bool found = false;
            for (int i = 0; i < lines.Length && !found; i++)
            {
                if (lines[i].TrimStart() != "m_Shadows:") continue;
                for (int j = i + 1; j < lines.Length && j < i + 10; j++)
                {
                    string t = lines[j].TrimStart();
                    if (!t.StartsWith("m_Strength:")) continue;
                    float v;
                    if (float.TryParse(t.Substring("m_Strength:".Length).Trim(), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out v) && Mathf.Abs(v - 0.82f) < 0.005f)
                    { found = true; }
                    break;
                }
            }
            Assert.IsTrue(found,
                "no light in the arena carries shadow strength 0.82. At the shipped 0.62 the cast shadow was a 2.02:1 " +
                "step on the floor — shallower than the 2.5:1 floor of the reference band — and at 1.0 it would be " +
                "5.37:1, which is how 'dark' becomes 'black' (RESEARCH_atmosphere §3.3, D-016's 2026-09-20 amendment).");
        }

        // ---------------------------------------------------------------- the Volume that did not exist

        [Test]
        public void ArenaHasItsOwnVolumeOnTheCourtyardProfile()
        {
            Assert.IsTrue(File.Exists(CourtyardProfile), CourtyardProfile + " does not exist; run the Atmosphere generator (order 215)");
            string guid = MetaGuid(CourtyardProfile + ".meta");
            string scene = File.ReadAllText(ArenaScene);
            StringAssert.Contains("sharedProfile:", scene, "the arena scene has no Volume component at all");
            Assert.IsTrue(scene.Contains("guid: " + guid),
                "the arena scene does not reference " + Path.GetFileName(CourtyardProfile) + ". The Courtyard was the only " +
                "playable room in the game with no Volume at all — Hub, CombatLab and CaptureStage each have one — so the " +
                "only real fight was graded by whatever the pipeline defaults happened to hold.");
        }

        [Test]
        public void CourtyardProfileIsRestrained()
        {
            string[] lines = Read(CourtyardProfile);
            Assert.AreEqual(1, Block(lines, "Tonemapping", "mode"), "D-016 requires Neutral tonemapping (1); ACES was rejected");
            Assert.GreaterOrEqual(Block(lines, "Bloom", "threshold"), 1.2f,
                "D-016 requires bloom threshold >= 1.2 so only genuinely emissive things bloom, not grey stone");
            Assert.AreEqual(0f, Block(lines, "Vignette", "intensity"), 0.001f,
                "RESEARCH_atmosphere §11: no vignette. FromSoftware licensed middleware that ships one and did not use it.");
            Assert.AreEqual(0f, Block(lines, "ChromaticAberration", "intensity"), 0.001f, "RESEARCH_atmosphere §11: no chromatic aberration");
            Assert.AreEqual(0f, Block(lines, "FilmGrain", "intensity"), 0.001f, "RESEARCH_atmosphere §11: no film grain");
            Assert.AreEqual(0f, Block(lines, "LensDistortion", "intensity"), 0.001f, "no lens distortion");
            Assert.AreEqual(0f, Block(lines, "ColorAdjustments", "postExposure"), 0.001f,
                "RESEARCH_atmosphere §1.1: do the exposure work in the lights so the shadow floor stays where you put it");
            Assert.AreEqual(0f, Block(lines, "ColorAdjustments", "contrast"), 0.001f,
                "contrast must stay 0. The measured frame is already 95 % inside a 32-byte band, so negative contrast " +
                "spends range we do not have; and URP pivots contrast at ACEScc mid-grey (linear ~0.41) while our median " +
                "pixel is linear 0.078, so ANY positive value darkens the median — which the brief forbids outright.");
        }

        // ---------------------------------------------------------------- the pipeline assets

        [Test]
        public void PcPipelineIsHdrGradedAndAntialiased()
        {
            string[] lines = Read(PcAsset);
            Assert.AreEqual(1, Scalar(lines, "m_ColorGradingMode"),
                "colour grading must be HDR (1). In LDR mode URP saturate()s the input before the grading LUT, which " +
                "clips the above-white sky glow flat instead of rolling it off through the Neutral curve — and that " +
                "glow is the only thing in this frame that can satisfy SOULSLIKE_SPEC §10 #8.");
            Assert.GreaterOrEqual(Scalar(lines, "m_MSAA"), 4,
                "the serialized asset said MSAA 1 while the shipped default user setting (SettingsData.display." +
                "antiAliasing = 2 -> DisplayPlan.MsaaFor(2) = 4) writes 4 into the live asset at runtime. The asset " +
                "and the running game must not disagree.");
        }

        [Test]
        public void NoStrayQualityLevelVolumeProfile()
        {
            foreach (string path in new[] { PcAsset, MobileAsset })
            {
                string[] lines = Read(path);
                string value = Raw(lines, "m_VolumeProfile");
                Assert.IsNotNull(value, "m_VolumeProfile is missing from " + Path.GetFileName(path));
                Assert.IsTrue(value.Contains("fileID: 0"),
                    Path.GetFileName(path) + " still carries a quality-level volume profile. URP 17 applies it as a " +
                    "THIRD default layer (UniversalRenderPipeline.Initialize(globalDefault, asset.volumeProfile); " +
                    "VolumeManager applies the global first and the quality one second), so it is live in every scene " +
                    "while being invisible to a grep for 'sharedProfile'. The one that shipped was Unity's " +
                    "SampleSceneProfile, carrying an active Vignette at 0.2 and a bloom threshold of 1.0.");
            }
        }

        [Test]
        public void ProjectWideDefaultIsNeutralAndD016Compliant()
        {
            string[] lines = Read(DefaultProfile);
            Assert.AreEqual(1, Block(lines, "Tonemapping", "mode"),
                "the URP global default profile forced Tonemapping = None, so any room that forgets to author a Volume " +
                "renders untonemapped. D-016 says Neutral; this is where Neutral becomes true for the whole project.");
            Assert.GreaterOrEqual(Block(lines, "Bloom", "threshold"), 1.2f, "D-016: bloom threshold >= 1.2, enforced at the floor");
            Assert.AreEqual(0f, Block(lines, "Bloom", "intensity"), 0.001f, "bloom is a room's decision; the floor must not grant it");
            Assert.AreEqual(0f, Block(lines, "Vignette", "intensity"), 0.001f, "RESEARCH_atmosphere §11: no vignette anywhere");
        }

        // ---------------------------------------------------------------- the camera

        [Test]
        public void ArenaCameraHasPostAaAndDithering()
        {
            string[] lines = Read(ArenaScene);
            Assert.AreEqual(2, Scalar(lines, "m_Antialiasing"),
                "the arena camera must run SMAA (2). MSAA cannot antialias D-016's outline, which is a FULL-SCREEN " +
                "depth/normal edge pass drawn into a resolved single-sample target — so MSAA alone leaves smooth " +
                "geometry carrying a hard-edged line, which is worse than neither.");
            Assert.AreEqual(1, Scalar(lines, "m_Dithering"),
                "dithering must be on: this room's sky is a large smooth three-stop gradient and the fog now covers the " +
                "far half of the frame. Both are textbook 8-bit banding, and dithering costs a noise fetch.");
        }

        // ---------------------------------------------------------------- the phase-two beat

        [Test]
        public void PhaseTwoDressingIsWiredToSomethingThatRuns()
        {
            string scripts = Path.Combine(Root, "Scripts");
            string dressing = Path.Combine(scripts, "UI/Transition/ArenaPhaseDressing.cs");
            Assert.IsTrue(File.Exists(dressing),
                "FillLight_Phase2 and Bell_Crack_Phase2 are authored, disabled, and labelled 'enabled by presentation at " +
                "the phase transition'. Before Wave H a grep of every runtime assembly for those names returned nothing: " +
                "MASTER_PROMPT §16.6 requires the phase change to alter the lighting and nothing did.");
            string src = File.ReadAllText(dressing);
            StringAssert.Contains("PhaseTransitionStarted", src, "the dressing must subscribe to the phase transition");
            StringAssert.Contains("BossState.Dormant", src,
                "the dressing must revert on encounter reset: the arena retries IN PLACE without a scene reload, so " +
                "nothing else would put the room back into phase one");

            string scene = File.ReadAllText(ArenaScene);
            StringAssert.Contains("FillLight_Phase2", scene, "the arena scene lost its amber phase-two fill");
            StringAssert.Contains("Bell_Crack_Phase2", scene, "the arena scene lost the bell crack");
        }

        // ---------------------------------------------------------------- the death screen

        [Test]
        public void DeathScreenHasAVisualConsumer()
        {
            string card = Path.Combine(Root, "Scripts/UI/Transition/DeathCard.cs");
            Assert.IsTrue(File.Exists(card),
                "DeathScreenRequested had exactly one subscriber project-wide and it was the audio binder. In a " +
                "soulslike the genre's signature moment was a beep.");
            string src = File.ReadAllText(card);
            StringAssert.Contains("DeathScreenRequested", src, "the card must consume the event the resolver already publishes");
            StringAssert.Contains("THE BELL DOES NOT ANSWER", src, "MASTER_PROMPT §12.12 step 5 and §23.6");

            string bootstrap = Path.Combine(Root, "Scenes/Bootstrap.unity");
            if (File.Exists(bootstrap))
                StringAssert.Contains("DeathCard", File.ReadAllText(bootstrap),
                    "the death card is not in Bootstrap.unity; run the content generators (BootstrapMenus, order 310)");
        }

        // ---------------------------------------------------------------- tiny YAML readers
        //
        // Text, not the AssetDatabase, on purpose: loading the asset would ask Unity what it thinks the file means,
        // and the whole class of defect these tests exist for is the file not meaning what everyone thought.

        private static string[] Read(string path)
        {
            Assert.IsTrue(File.Exists(path), path + " does not exist");
            return File.ReadAllLines(path);
        }

        /// <summary>The first `  <key>: <number>` in the file, as a float. Sufficient for a scene's RenderSettings block.</summary>
        private static float Scalar(string[] lines, string key)
        {
            string raw = Raw(lines, key);
            Assert.IsNotNull(raw, "key '" + key + "' is not in the file at all");
            float v;
            Assert.IsTrue(float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v),
                "key '" + key + "' is not a number: '" + raw + "'");
            return v;
        }

        private static string Raw(string[] lines, string key)
        {
            string needle = key + ":";
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].TrimStart();
                if (!t.StartsWith(needle)) continue;
                return t.Substring(needle.Length);
            }
            return null;
        }

        private static Vector3 Colour(string[] lines, string key)
        {
            string raw = Raw(lines, key);
            Assert.IsNotNull(raw, "key '" + key + "' is not in the file");
            string body = raw.Trim().Trim('{', '}');
            string[] parts = body.Split(',');
            float[] v = new float[3];
            for (int i = 0; i < parts.Length && i < 3; i++)
            {
                int colon = parts[i].IndexOf(':');
                float f;
                float.TryParse(parts[i].Substring(colon + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f);
                v[i] = f;
            }
            return new Vector3(v[0], v[1], v[2]);
        }

        /// <summary>
        /// The `m_Value` of <paramref name="field"/> inside the sub-asset whose `m_Name` is <paramref name="component"/>.
        /// A VolumeProfile is one file of many MonoBehaviour blocks, so a flat key search would read the wrong one.
        /// </summary>
        private static float Block(string[] lines, string component, string field)
        {
            bool inside = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].TrimStart();
                if (t.StartsWith("m_Name: ")) inside = t.Substring(8).Trim() == component;
                if (!inside || t != field + ":") continue;
                for (int j = i + 1; j < lines.Length && j < i + 4; j++)
                {
                    string v = lines[j].TrimStart();
                    if (!v.StartsWith("m_Value:")) continue;
                    float f;
                    Assert.IsTrue(float.TryParse(v.Substring(8).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f),
                        component + "." + field + " is not a number: '" + v + "'");
                    return f;
                }
            }
            Assert.Fail("could not find " + component + "." + field + " in the profile");
            return 0f;
        }

        private static string MetaGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), metaPath + " does not exist");
            foreach (string line in File.ReadAllLines(metaPath))
                if (line.StartsWith("guid:")) return line.Substring(5).Trim();
            Assert.Fail("no guid in " + metaPath);
            return null;
        }
    }
}
