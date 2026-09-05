// Bellwrought.Presentation.Editor — [ContentGenerator(100)]: Audio/AudioCueLibrary.asset from Audio/Generated/manifest.json
// (written by Tools/audio/synth_sfx.py). Cue ids referenced by CombatAudioBinder that the manifest lacks are warnings (the
// router then falls back or stays silent); duplicate ids are errors. Also an AssetPostprocessor that imports the generated
// WAVs as PCM / DecompressOnLoad (short transients must not be Vorbis-smeared).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Presentation.Editor
{
    public static class AudioLibraryGenerator
    {
        public const string ManifestSchema = "bellwrought.audio-manifest/1";

        [Serializable]
        public sealed class ManifestCue
        {
            public string id = "";
            public string bus = "Impacts";
            public string[] files = new string[0];
            public float gainDb = 0f;
            public float gainJitterDb = 2f;
            public float pitchJitterSemitones = 1f;
            public int maxVoices = 3;
            public int cooldownTicks = 1;
            public bool loop = false;
        }

        [Serializable]
        public sealed class ManifestFile
        {
            public string schema = "";
            public string generator = "";
            public uint seed;
            public int sampleRate;
            public int bitDepth;
            public ManifestCue[] cues = new ManifestCue[0];
        }

        [ContentGenerator(100, Name = "AudioCueLibrary")]
        public static void Generate(ContentContext ctx)
        {
            string manifestFull = Path.Combine(ctx.ProjectRoot, PresentationEditorPaths.AudioManifestPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(manifestFull))
            {
                ctx.Warn("AudioCueLibrary: " + PresentationEditorPaths.AudioManifestPath + " missing (run: uv run --python 3.13 --with numpy python Tools/audio/synth_sfx.py); library left empty");
                bool createdEmpty;
                AudioCueLibrary empty = PresentationEditorPaths.LoadOrCreateAsset<AudioCueLibrary>(PresentationEditorPaths.AudioLibraryPath, out createdEmpty);
                if (createdEmpty) { empty.SetEntries(new AudioCueEntry[0]); EditorUtility.SetDirty(empty); ctx.Add(PresentationEditorPaths.AudioLibraryPath, "created empty audio cue library"); }
                return;
            }
            ManifestFile manifest;
            try { manifest = JsonUtility.FromJson<ManifestFile>(File.ReadAllText(manifestFull)); }
            catch (Exception ex) { ctx.Error("AudioCueLibrary: manifest unreadable: " + ex.Message); return; }
            if (manifest == null || manifest.cues == null) { ctx.Error("AudioCueLibrary: manifest has no cues"); return; }
            if (manifest.schema != ManifestSchema) ctx.Warn("AudioCueLibrary: manifest schema " + manifest.schema + " (expected " + ManifestSchema + ")");

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<AudioCueEntry> entries = new List<AudioCueEntry>(manifest.cues.Length);
            int clipsBound = 0, clipsMissing = 0;
            for (int i = 0; i < manifest.cues.Length; i++)
            {
                ManifestCue c = manifest.cues[i];
                if (c == null || string.IsNullOrEmpty(c.id)) { ctx.Error("AudioCueLibrary: cue " + i + " has no id"); continue; }
                if (!seen.Add(c.id)) { ctx.Error("AudioCueLibrary: duplicate cue id " + c.id); continue; }
                AudioCueEntry e = new AudioCueEntry
                {
                    id = c.id,
                    bus = ParseBus(c.bus, ctx, c.id),
                    gainDb = c.gainDb,
                    gainJitterDb = c.gainJitterDb,
                    pitchJitterSemitones = c.pitchJitterSemitones,
                    maxVoices = c.maxVoices,
                    cooldownTicks = c.cooldownTicks,
                    loop = c.loop,
                };
                List<AudioClip> clips = new List<AudioClip>(c.files != null ? c.files.Length : 0);
                for (int f = 0; c.files != null && f < c.files.Length; f++)
                {
                    string clipPath = PresentationEditorPaths.AudioGeneratedFolder + "/" + c.files[f];
                    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
                    if (clip == null) { clipsMissing++; ctx.Warn("AudioCueLibrary: clip missing for " + c.id + ": " + clipPath); continue; }
                    clips.Add(clip);
                    clipsBound++;
                }
                e.clips = clips.ToArray();
                entries.Add(e);
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.id, b.id));

            int missingRefs = 0;
            foreach (string id in BinderCueIds())
            {
                if (!seen.Contains(id)) { missingRefs++; ctx.Warn("AudioCueLibrary: CombatAudioBinder references cue " + id + " which the manifest does not define"); }
            }

            bool created;
            AudioCueLibrary library = PresentationEditorPaths.LoadOrCreateAsset<AudioCueLibrary>(PresentationEditorPaths.AudioLibraryPath, out created);
            library.SetEntries(entries.ToArray());
            EditorUtility.SetDirty(library);
            ctx.Add(PresentationEditorPaths.AudioLibraryPath, (created ? "created" : "updated") + " audio cue library: " + entries.Count + " cues, " + clipsBound + " clips bound, " + clipsMissing + " missing, " + missingRefs + " binder ids unmapped");
        }

        private static AudioBus ParseBus(string name, ContentContext ctx, string cueId)
        {
            AudioBus bus;
            if (!string.IsNullOrEmpty(name) && Enum.TryParse(name, true, out bus)) return bus;
            ctx.Warn("AudioCueLibrary: cue " + cueId + " has unknown bus " + name + "; routed to Impacts");
            return AudioBus.Impacts;
        }

        /// <summary>Every cue id CombatAudioBinder can emit (public static string / string[] fields), so the manifest can be checked against the code.</summary>
        public static List<string> BinderCueIds()
        {
            List<string> ids = new List<string>();
            FieldInfo[] fields = typeof(CombatAudioBinder).GetFields(BindingFlags.Public | BindingFlags.Static);
            for (int i = 0; i < fields.Length; i++)
            {
                object v = fields[i].GetValue(null);
                string s = v as string;
                if (s != null) { if (!ids.Contains(s)) ids.Add(s); continue; }
                string[] arr = v as string[];
                if (arr == null) continue;
                for (int k = 0; k < arr.Length; k++) if (!string.IsNullOrEmpty(arr[k]) && !ids.Contains(arr[k])) ids.Add(arr[k]);
            }
            ids.Sort(string.CompareOrdinal);
            return ids;
        }
    }

    /// <summary>Import rules for the generated SFX: PCM, decompress on load, mono, no 3D (panning is computed by the router).</summary>
    public sealed class GeneratedAudioImportRules : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(PresentationEditorPaths.AudioGeneratedFolder + "/", StringComparison.Ordinal)) return;
            AudioImporter importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.PCM;
            s.preloadAudioData = true;
            importer.defaultSampleSettings = s;
            importer.forceToMono = true;
            importer.loadInBackground = false;
        }
    }
}
