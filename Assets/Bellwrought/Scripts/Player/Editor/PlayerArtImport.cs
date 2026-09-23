// Bellwrought.Player.Editor — [ContentGenerator(190)]: the import settings for
// Art/Generated/Player/unfinished/sk_unfinished.fbx. Runs BEFORE PlayerPrefabGenerator (200), because the prefab
// generator binds the clips this file configures.
//
// WHY THIS FILE EXISTS. Joel, after Wave H: "the feet dont swap when walking." Lane J3 traced it and the cause is one
// line of import configuration that had never been written: `sk_unfinished.fbx.meta` carried `clipAnimations: []`, so
// Unity fell back to `defaultClipAnimations`, where `loopTime` is false. The word `loopTime` appeared ZERO times in
// that file. A non-looping Mecanim clip plays one cycle and clamps on its last frame, so the player took exactly one
// stride — 0.800 s of walk, 0.600 s of run — and then glided on a frozen pose while the motor kept moving. That is
// "the feet dont swap", literally, and it is not a tuning problem.
//
// `Art/Generated/Player/clips.json` declares `"loop": true` on twenty clips and, before this file, nothing in the C#
// tree read that flag for the player. Two independent corroborations that an importer was simply missing rather than
// mis-set: Morrowfang already has one (`MorrowfangArtImport.BuildClipAnimations`) and its meta carries twelve
// `loopTime: 1` entries; and the `|` take prefix survives on every player clip and on none of Morrowfang's, which is
// the fingerprint of an FBX Unity imported with nobody naming its takes. Same engine, same schema, one importer
// written and one not.
//
// THE LOOP FLAG IS READ, NEVER LISTED. The clips that loop are whatever the art says loop. A hand-maintained list of
// looping clip names in C# would be the second copy of a fact, and a second copy of a fact is how this class of defect
// starts — the twenty include the three per-weapon idles, five guard loops, three charged-hold loops and
// `vigil_art_stance_loop`, not just the ten locomotion clips, and nobody would keep that list right by hand.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bellwrought.Combat.Editor;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Player.Editor
{
    public static class PlayerArtImport
    {
        public const string ModelPath = PlayerPrefabGenerator.ModelPath;
        public const string ClipsJsonPath = WeaponDataGenerator.PlayerArtRoot + "/clips.json";

        [Serializable]
        private sealed class ClipsJson
        {
            public ClipRow[] clips = Array.Empty<ClipRow>();
        }

        [Serializable]
        private sealed class ClipRow
        {
            public string name = "";
            public int ticks = 0;
            public bool loop = false;
        }

        /// <summary>The art's own loop flags, keyed by clip name. Empty (with a warning) when clips.json is absent.</summary>
        public static Dictionary<string, bool> ReadLoopFlags(ContentContext ctx, string what)
        {
            Dictionary<string, bool> flags = new Dictionary<string, bool>(StringComparer.Ordinal);
            string full = Path.Combine(ctx.ProjectRoot, ClipsJsonPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
            {
                ctx.Warn(what + ": " + ClipsJsonPath + " is absent; no clip can be told to loop");
                return flags;
            }
            try
            {
                ClipsJson parsed = JsonUtility.FromJson<ClipsJson>(File.ReadAllText(full));
                if (parsed != null && parsed.clips != null)
                    for (int i = 0; i < parsed.clips.Length; i++)
                    {
                        ClipRow r = parsed.clips[i];
                        if (r != null && !string.IsNullOrEmpty(r.name)) flags[r.name] = r.loop;
                    }
            }
            catch (Exception ex)
            {
                ctx.Warn(what + ": " + ClipsJsonPath + " could not be parsed (" + ex.Message + ")");
            }
            return flags;
        }

        [ContentGenerator(190, Name = "PlayerArtImport")]
        public static void Generate(ContentContext ctx)
        {
            ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                ctx.Warn("PlayerArtImport: " + ModelPath + " is absent; the prefab generator falls back to a placeholder capsule");
                return;
            }

            Dictionary<string, bool> flags = ReadLoopFlags(ctx, "PlayerArtImport");
            string signature = Configure(ctx, importer, flags);
            if (string.Equals(importer.userData, signature, StringComparison.Ordinal))
            {
                ctx.Add(ModelPath, "import settings already current (" + importer.clipAnimations.Length + " named clips)");
            }
            else
            {
                importer.userData = signature;
                importer.SaveAndReimport();
                ctx.Add(ModelPath, "reimported: " + importer.clipAnimations.Length + " named clips, loop flags from clips.json");
            }
            Report(ctx, importer, flags);
        }

        /// <summary>Applies the settings and returns the signature stored in userData, so a no-op run does not reimport the model.</summary>
        private static string Configure(ContentContext ctx, ModelImporter importer, Dictionary<string, bool> flags)
        {
            // Rig. Generic, not Humanoid: the rig is bw_rig_type "player" with nine non-standard sockets, and a
            // Humanoid avatar would retarget them away. optimizeGameObjects stays OFF for the same reason Morrowfang's
            // does — Weapon_R, LockOn and the six VFX_* sockets must survive as real Transforms, because
            // WeaponVisualBinder and Presentation's VFX pools look them up by name.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = true;
            importer.importConstraints = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.useFileScale = true;
            importer.sortHierarchyByName = false;

            // Animation fidelity. The attack clips carry four-to-six-frame contact poses the player is watching for;
            // the default 0.5-degree keyframe reduction spends its budget exactly there. Same ruling as D-021 made for
            // the boss, applied to the player for the same reason.
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.resampleCurves = true;

            ModelImporterClipAnimation[] clips = BuildClipAnimations(ctx, importer, flags);
            importer.clipAnimations = clips;

            StringBuilder sig = new StringBuilder(2048);
            sig.Append("bw.player.import/1;generic;avatar;compOff;clips=").Append(clips.Length).Append(';');
            for (int i = 0; i < clips.Length; i++) sig.Append(clips[i].name).Append(clips[i].loopTime ? "L" : "-").Append(',');
            return sig.ToString();
        }

        /// <summary>
        /// One named clip per FBX take, renamed from "unfinished|unfinished_x" to "unfinished_x" so the Animator state,
        /// the clip and <c>PlayerClipTable</c> all spell the same string, with the loop flag taken from clips.json
        /// rather than guessed from the name. Guessing from the `_loop` suffix would be a second copy of the art's own
        /// statement and would silently disagree with it the first time a clip was renamed.
        /// </summary>
        private static ModelImporterClipAnimation[] BuildClipAnimations(ContentContext ctx, ModelImporter importer, Dictionary<string, bool> flags)
        {
            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0)
            {
                ctx.Warn("PlayerArtImport: the FBX declares no animation takes");
                return Array.Empty<ModelImporterClipAnimation>();
            }
            List<ModelImporterClipAnimation> outClips = new List<ModelImporterClipAnimation>(takes.Length);
            int looped = 0, unknown = 0;
            for (int i = 0; i < takes.Length; i++)
            {
                ModelImporterClipAnimation c = takes[i];
                string name = PlayerLocomotion.ClipNameOf(string.IsNullOrEmpty(c.takeName) ? c.name : c.takeName);
                c.name = name;
                bool loop;
                if (!flags.TryGetValue(name, out loop))
                {
                    unknown++;
                    loop = false;
                }
                c.loopTime = loop;
                // Pose looping is deliberately off. loopPose blends the first and last poses to force a seam-free
                // cycle; the clips are authored seam-free already (bw_validate warns when a loop's curves do not end
                // where they start), and letting Unity re-fit the pose would move authored contact frames.
                c.loopPose = false;
                c.lockRootRotation = false;
                c.lockRootHeightY = false;
                c.lockRootPositionXZ = false;
                // The exporter already applied the rootMotionPolicy (SHARED_CONTRACTS §13) and the motor owns every
                // planar metre, so the importer must not add a second opinion about the root.
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                if (loop) looped++;
                outClips.Add(c);
            }
            if (unknown > 0)
                ctx.Warn("PlayerArtImport: " + unknown + " imported take(s) are not in clips.json; they import as non-looping, "
                    + "which is right for an attack and wrong for anything the art meant to loop");
            if (ctx.Verbose) Debug.Log("[Content] PlayerArtImport: " + outClips.Count + " clips, " + looped + " looping");
            return outClips.ToArray();
        }

        /// <summary>Every clip the art declares as looping and the FBX does not carry, and the count that did bind.</summary>
        private static void Report(ContentContext ctx, ModelImporter importer, Dictionary<string, bool> flags)
        {
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            HashSet<string> imported = new HashSet<string>(StringComparer.Ordinal);
            int looped = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                imported.Add(clips[i].name);
                if (clips[i].loopTime) looped++;
            }
            int declared = 0;
            List<string> absent = new List<string>();
            foreach (KeyValuePair<string, bool> kv in flags)
            {
                if (!kv.Value) continue;
                declared++;
                if (!imported.Contains(kv.Key)) absent.Add(kv.Key);
            }
            if (absent.Count > 0)
                ctx.Warn("PlayerArtImport: clips.json declares " + absent.Count + " looping clip(s) the FBX does not carry: "
                    + string.Join(", ", absent.ToArray()) + " (rebuild the art, or the art and the data disagree)");
            Debug.Log("[Content] PlayerArtImport: " + clips.Length + " clips imported, " + looped + " looping against "
                + declared + " declared looping in clips.json");
        }

        [MenuItem("Bellwrought/Content/Reimport Player Art")]
        private static void MenuReimport()
        {
            ContentContext ctx = new ContentContext(Path.GetDirectoryName(Application.dataPath), true);
            Generate(ctx);
            Debug.Log("[Content] PlayerArtImport: " + ctx.Generated + " item(s), " + ctx.Warnings + " warning(s), " + ctx.Errors + " error(s)");
        }
    }
}
