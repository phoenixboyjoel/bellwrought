// Bellwrought.Tests.EditMode.Presentation — J3, Wave J. "The feet don't swap when walking."
//
// WHAT THIS FIXTURE IS FOR. The no-foot-slide rule is authored in the art
// (Art/Generated/Player/clips.json `locomotion.rule`: "clips are in place; scale playback rate by (motor speed /
// speedMetresPerSecond of the clip) to avoid foot slide") and it IS implemented — Bellwrought.Player.PlayerLocomotion
// .PlaybackRate feeds the Animator's LocomotionRate, which the Locomotion state carries as its speed parameter. Wave J
// found the rule correct and the thing under it broken, so these tests assert the three conditions the rule needs in
// order to be exact. Each one is separately checkable off the shipped assets, and together they are sufficient:
//
//   1. Every clip the art declares as looping must IMPORT as looping. A clip whose loopTime is false plays one cycle
//      and then holds its final pose: the foot speed falls to zero while the motor keeps moving, which is an infinite
//      mismatch, not a percentage one. This is the defect Joel reported.
//   2. Every child of the locomotion blend tree must have the same effective cycle length. Mecanim time-synchronises a
//      blend tree's children by normalized time, so the blended cycle length is pulled between the children's lengths.
//      PlaybackRate's model assumes the idle-to-walk blend only scales the STRIDE and leaves the cadence alone; that is
//      true only when the children are the same length. The 120-tick idle and the 48-tick walk are not.
//   3. Every sample must sit at its own clip's authored foot speed divided by the motor's base speed, so that at the
//      sample the tree is one clip at rate 1 and the feet travel exactly the ground the motor does.
//
// Given 1, 2 and 3, one authored cycle covers exactly the ground the motor travels at every blend point. Missing any
// one of them, it does not — so these fail on a real defect rather than on a missing field.
//
// This fixture reads the SHIPPED assets (the generated controller, the imported FBX clips, the baseline asset) and the
// delivered art metadata. It deliberately does not reference Bellwrought.Player: Presentation cannot, and a test that
// re-declared the authored speeds would be the second copy that this whole class of defect comes from. The single
// source of truth is the art metadata on disk; everything here is measured against that.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("J3")]
    [Category("Content")]
    public sealed class LocomotionFootPlantTests
    {
        private const string ControllerPath = "Assets/Bellwrought/Prefabs/Player/TheUnfinished.controller";
        private const string ModelPath = "Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx";
        private const string ClipsJsonPath = "Assets/Bellwrought/Art/Generated/Player/clips.json";
        private const string BaselinePath = "Assets/Bellwrought/Data/Weapons/rules/PlayerBaseline.asset";
        private const string ManifestRelativePath = "Docs/ASSET_MANIFEST.json";

        /// <summary>SHARED_CONTRACTS §13: the rig and every clip are authored at 60 fps, so one tick is one frame.</summary>
        private const float Fps = 60f;
        private const string LocomotionStateName = "Locomotion";

        // ---------------------------------------------------------------- 1. the clips must loop

        [Test]
        public void Locomotion_EveryClipTheArtDeclaresLoopingImportsAsLooping()
        {
            Dictionary<string, ArtClip> art = ReadArtClips();
            AnimationClip[] imported = ImportedClips();

            List<string> broken = new List<string>();
            int checkedCount = 0;
            foreach (AnimationClip clip in imported)
            {
                ArtClip row;
                if (!art.TryGetValue(ClipNameOf(clip.name), out row) || !row.Loop) continue;
                checkedCount++;
                if (!clip.isLooping) broken.Add(ClipNameOf(clip.name) + " (" + row.Ticks + " ticks)");
            }

            Assert.Greater(checkedCount, 0, "clips.json declares no looping clip, or no clip name matched an imported take");
            TestContext.WriteLine(checkedCount + " clips are declared looping in " + ClipsJsonPath + "; " +
                                  (checkedCount - broken.Count) + " import as looping.");
            Assert.IsEmpty(broken,
                "these clips loop in the art and do not loop in Unity, so they play one cycle and then hold their final " +
                "pose while the motor keeps moving — the feet stop swapping and the character slides. The FBX importer " +
                "must set ModelImporterClipAnimation.loopTime from clips.json `loop`, the way MorrowfangArtImport already " +
                "does for the boss: " + string.Join(", ", broken.ToArray()));
        }

        // ---------------------------------------------------------------- 2. one cycle length across the tree

        [Test]
        public void Locomotion_BlendTreeChildrenShareOneCycleLength()
        {
            ChildMotion[] children = LocomotionChildren();

            float shortest = float.MaxValue, longest = 0f;
            string shortestName = "", longestName = "";
            StringBuilder table = new StringBuilder();
            for (int i = 0; i < children.Length; i++)
            {
                AnimationClip clip = children[i].motion as AnimationClip;
                if (clip == null) continue;
                float scale = children[i].timeScale > 0f ? children[i].timeScale : 1f;
                float seconds = clip.length / scale;
                table.Append("  ").Append(ClipNameOf(clip.name)).Append("  ")
                     .Append(Mathf.RoundToInt(clip.length * Fps)).Append(" ticks x timeScale ")
                     .Append(scale.ToString("0.###", CultureInfo.InvariantCulture)).Append(" = ")
                     .Append(seconds.ToString("0.000", CultureInfo.InvariantCulture)).Append(" s\n");
                if (seconds < shortest) { shortest = seconds; shortestName = ClipNameOf(clip.name); }
                if (seconds > longest) { longest = seconds; longestName = ClipNameOf(clip.name); }
            }
            TestContext.WriteLine("effective cycle length of every locomotion blend-tree child:\n" + table);

            Assert.Greater(shortest, 0f, "no blend-tree child resolved to an AnimationClip");
            // Half way between the two extremes the blended cycle is (shortest + longest) / 2 while the stride has
            // only scaled by the blend weight, so the feet travel shortest / that — the size of the skate.
            float halfWay = 0.5f * (shortest + longest);
            float skate = halfWay / shortest;
            Assert.AreEqual(longest, shortest, 1f / Fps,
                "Mecanim time-synchronises blend-tree children by normalized time, so mixing clips of different lengths " +
                "stretches the gait toward the longest one. PlaybackRate assumes the cadence is constant across a blend " +
                "and only the stride scales, so nothing compensates for this. '" + longestName + "' is " +
                (longest / shortest).ToString("0.00", CultureInfo.InvariantCulture) + "x the length of '" + shortestName +
                "'; half way between them the feet cover " + (1f / skate).ToString("0.00", CultureInfo.InvariantCulture) +
                " of the ground the motor does (a " + skate.ToString("0.00", CultureInfo.InvariantCulture) +
                "x foot slide). Fix it on the tree (per-child timeScale, so every child is one cycle length) rather than " +
                "in the rate rule.");
        }

        // ---------------------------------------------------------------- 3. samples sit at the authored foot speed

        [Test]
        public void Locomotion_EverySampleSitsAtItsClipsAuthoredFootSpeed()
        {
            float baseMoveSpeed = BaseMoveSpeed();
            Dictionary<string, float> stride = ReadAuthoredStrides();
            ChildMotion[] children = LocomotionChildren();

            StringBuilder evidence = new StringBuilder();
            evidence.Append("clip | stride m/cycle | length | implied m/s | motor ")
                    .Append(baseMoveSpeed.ToString("0.###", CultureInfo.InvariantCulture))
                    .Append(" m/s | ratio | shipped sample radius\n");
            List<string> wrong = new List<string>();
            int compared = 0;
            for (int i = 0; i < children.Length; i++)
            {
                AnimationClip clip = children[i].motion as AnimationClip;
                if (clip == null) continue;
                string name = ClipNameOf(clip.name);
                float metresPerCycle;
                if (!stride.TryGetValue(name, out metresPerCycle) || metresPerCycle <= 0f) continue;   // the idle travels nothing
                float seconds = clip.length / (children[i].timeScale > 0f ? children[i].timeScale : 1f);
                float impliedSpeed = metresPerCycle / seconds;
                float radius = children[i].position.magnitude;
                float expected = impliedSpeed / baseMoveSpeed;
                evidence.Append("  ").Append(name).Append(" | ")
                        .Append(metresPerCycle.ToString("0.###", CultureInfo.InvariantCulture)).Append(" | ")
                        .Append(Mathf.RoundToInt(clip.length * Fps)).Append(" ticks (")
                        .Append(seconds.ToString("0.000", CultureInfo.InvariantCulture)).Append(" s) | ")
                        .Append(impliedSpeed.ToString("0.000", CultureInfo.InvariantCulture)).Append(" | ")
                        .Append((baseMoveSpeed / impliedSpeed).ToString("0.000", CultureInfo.InvariantCulture)).Append("x | ")
                        .Append(radius.ToString("0.0000", CultureInfo.InvariantCulture)).Append(" (want ")
                        .Append(expected.ToString("0.0000", CultureInfo.InvariantCulture)).Append(")\n");
                compared++;
                if (Mathf.Abs(radius - expected) > 0.01f * Mathf.Max(0.01f, expected))
                    wrong.Add(name + " sits at " + radius.ToString("0.0000", CultureInfo.InvariantCulture) +
                              " and is authored at " + expected.ToString("0.0000", CultureInfo.InvariantCulture));
            }
            // Printed before the assertion so the measured table reaches the committed TestResults XML either way.
            TestContext.WriteLine(evidence.ToString());
            Assert.Greater(compared, 0, "no blend-tree child could be matched to an authored stride in " + ManifestRelativePath);
            Assert.IsEmpty(wrong,
                "at its own sample a clip is the only thing weighted, so the sample radius IS the fraction of base move " +
                "speed at which that clip plays at rate 1. Where it disagrees with the authored stride over the authored " +
                "length, the feet slide at that sample and the rate rule cannot see it. Re-run the player content " +
                "generator after any art re-export that moves a stride: " + string.Join("; ", wrong.ToArray()));
        }

        // ---------------------------------------------------------------- 4. the rate rule can actually be applied

        [Test]
        public void Locomotion_StateCarriesASpeedParameterSoPlaybackCanBeScaled()
        {
            AnimatorState state = LocomotionState();
            Assert.IsTrue(state.speedParameterActive,
                "the Locomotion state has no speed parameter, so nothing can scale playback and the clips run at their " +
                "authored foot speed while the motor runs at base move speed");
            Assert.AreEqual("LocomotionRate", state.speedParameter,
                "the locomotion state's speed parameter must be the one the driver writes");
            Assert.AreEqual(1f, state.speed, 1e-4f,
                "the state's own speed multiplies the parameter; anything but 1 silently rescales the whole gait");

            AnimatorController controller = Controller();
            AnimatorControllerParameter[] parameters = controller.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name != "LocomotionRate") continue;
                Assert.AreEqual(AnimatorControllerParameterType.Float, parameters[i].type);
                Assert.AreEqual(1f, parameters[i].defaultFloat, 1e-4f,
                    "LocomotionRate's default is the rate the gait runs at before the first driver frame; 0 freezes it");
                return;
            }
            Assert.Fail("the controller declares no LocomotionRate parameter");
        }

        // ---------------------------------------------------------------- asset access

        private static AnimatorController Controller()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) Assert.Ignore(ControllerPath + " has not been generated yet");
            return controller;
        }

        private static AnimatorState LocomotionState()
        {
            AnimatorController controller = Controller();
            AnimatorControllerLayer[] layers = controller.layers;
            if (layers == null || layers.Length == 0) Assert.Ignore("the generated controller has no layers");
            ChildAnimatorState[] states = layers[0].stateMachine.states;
            for (int i = 0; i < states.Length; i++)
                if (states[i].state != null && states[i].state.name == LocomotionStateName) return states[i].state;
            Assert.Ignore("the generated controller has no '" + LocomotionStateName + "' state; the blend tree was not built");
            return null;
        }

        private static ChildMotion[] LocomotionChildren()
        {
            BlendTree tree = LocomotionState().motion as BlendTree;
            if (tree == null) Assert.Ignore("the Locomotion state carries no blend tree (partial art delivery falls back to a flat idle)");
            ChildMotion[] children = tree.children;
            Assert.Greater(children.Length, 1, "a locomotion blend tree with one child is not a blend tree");
            return children;
        }

        private static AnimationClip[] ImportedClips()
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(ModelPath);
            if (all == null || all.Length == 0) Assert.Ignore(ModelPath + " has not been imported");
            List<AnimationClip> clips = new List<AnimationClip>();
            for (int i = 0; i < all.Length; i++)
            {
                AnimationClip clip = all[i] as AnimationClip;
                // Unity adds a hidden __preview__ clip beside the real takes; it is not art.
                if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.Ordinal)) clips.Add(clip);
            }
            if (clips.Count == 0) Assert.Ignore(ModelPath + " carries no animation clips");
            return clips.ToArray();
        }

        /// <summary>An imported FBX take is "&lt;take&gt;|&lt;clip&gt;"; the art metadata holds the clip half.</summary>
        private static string ClipNameOf(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int bar = raw.LastIndexOf('|');
            return bar >= 0 ? raw.Substring(bar + 1) : raw;
        }

        // ---------------------------------------------------------------- the art metadata (the source of truth)

        private struct ArtClip
        {
            public bool Loop;
            public int Ticks;
        }

        /// <summary>
        /// clips.json `clips` is a flat array of flat objects, so a brace scan is enough and cannot be confused by a
        /// field added later. Any object carrying both a "name" and a "loop" is a clip row.
        /// </summary>
        private static Dictionary<string, ArtClip> ReadArtClips()
        {
            string json = ReadTextOrIgnore(Path.Combine(RepoRoot(), ClipsJsonPath.Replace('/', Path.DirectorySeparatorChar)));
            Dictionary<string, ArtClip> rows = new Dictionary<string, ArtClip>();
            foreach (string body in FlatObjects(json))
            {
                Match name = Regex.Match(body, "\"name\"\\s*:\\s*\"([^\"]+)\"");
                Match loop = Regex.Match(body, "\"loop\"\\s*:\\s*(true|false)");
                if (!name.Success || !loop.Success) continue;
                Match ticks = Regex.Match(body, "\"ticks\"\\s*:\\s*(\\d+)");
                ArtClip row;
                row.Loop = loop.Groups[1].Value == "true";
                row.Ticks = ticks.Success ? int.Parse(ticks.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
                rows[name.Groups[1].Value] = row;
            }
            if (rows.Count == 0) Assert.Ignore(ClipsJsonPath + " carries no clip rows this fixture can read");
            return rows;
        }

        /// <summary>
        /// Clip name -> metres travelled per authored cycle, from Docs/ASSET_MANIFEST.json. Its clip rows nest a
        /// footPlants array, so this slices between successive "clip" keys rather than counting braces; no other key in
        /// the file is called "clip" or "metersPerCycle".
        /// </summary>
        private static Dictionary<string, float> ReadAuthoredStrides()
        {
            string path = Path.Combine(RepoRoot(), ManifestRelativePath.Replace('/', Path.DirectorySeparatorChar));
            string json = ReadTextOrIgnore(path);
            Dictionary<string, float> stride = new Dictionary<string, float>();
            MatchCollection names = Regex.Matches(json, "\"clip\"\\s*:\\s*\"([^\"]+)\"");
            for (int i = 0; i < names.Count; i++)
            {
                int start = names[i].Index;
                int end = i + 1 < names.Count ? names[i + 1].Index : json.Length;
                Match m = Regex.Match(json.Substring(start, end - start), "\"metersPerCycle\"\\s*:\\s*([0-9.eE+-]+)");
                if (!m.Success) continue;
                float metres;
                if (float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out metres))
                    stride[names[i].Groups[1].Value] = metres;
            }
            if (stride.Count == 0) Assert.Ignore(ManifestRelativePath + " carries no metersPerCycle rows this fixture can read");
            return stride;
        }

        /// <summary>The motor's base speed, read from the compiled baseline asset rather than restated here.</summary>
        private static float BaseMoveSpeed()
        {
            string yaml = ReadTextOrIgnore(Path.Combine(RepoRoot(), BaselinePath.Replace('/', Path.DirectorySeparatorChar)));
            Match m = Regex.Match(yaml, "^\\s*baseMoveSpeed\\s*:\\s*([0-9.eE+-]+)\\s*$", RegexOptions.Multiline);
            if (!m.Success) Assert.Ignore(BaselinePath + " declares no baseMoveSpeed");
            float speed;
            if (!float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out speed) || speed <= 0f)
                Assert.Ignore(BaselinePath + " declares an unusable baseMoveSpeed");
            return speed;
        }

        private static string RepoRoot()
        {
            DirectoryInfo parent = Directory.GetParent(Application.dataPath);
            return parent != null ? parent.FullName : Application.dataPath;
        }

        private static string ReadTextOrIgnore(string path)
        {
            if (!File.Exists(path)) Assert.Ignore(path + " is not on disk");
            return File.ReadAllText(path);
        }

        /// <summary>
        /// Every innermost object in the document — one that opens and closes with no nested object inside it —
        /// returned as its raw body text, at whatever depth it sits. A clip row is such an object.
        /// </summary>
        private static IEnumerable<string> FlatObjects(string json)
        {
            const int MaxDepth = 64;
            int[] start = new int[MaxDepth];
            bool[] hasChild = new bool[MaxDepth];
            int depth = 0;
            bool inString = false, escaped = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (inString)
                {
                    if (escaped) escaped = false;
                    else if (c == '\\') escaped = true;
                    else if (c == '"') inString = false;
                    continue;
                }
                if (c == '"') { inString = true; continue; }
                if (c == '{')
                {
                    if (depth > 0 && depth < MaxDepth) hasChild[depth] = true;
                    depth++;
                    if (depth >= MaxDepth) yield break;          // not a document this fixture can read
                    start[depth] = i;
                    hasChild[depth] = false;
                }
                else if (c == '}')
                {
                    if (depth <= 0 || depth >= MaxDepth) yield break;
                    if (!hasChild[depth]) yield return json.Substring(start[depth], i - start[depth] + 1);
                    depth--;
                }
            }
        }
    }
}
