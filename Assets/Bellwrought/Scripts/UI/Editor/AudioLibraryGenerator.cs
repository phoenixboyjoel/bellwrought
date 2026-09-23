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
            /// <summary>The peak the generator normalised every file of this cue to — the loudness ladder, as data.
            /// Not consumed at runtime (the level is already in the samples); read by the audio tests, which is the
            /// point: a silent drift in synth_sfx.py's ladder now fails a test instead of quietly flattening the mix.</summary>
            public float peakDbfs = -6f;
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

    /// <summary>
    /// Import rules for the generated SFX: PCM, decompress on load, mono, no 3D (panning is computed by the router).
    ///
    /// Two Wave H (H3) amendments, both mirrored by <c>Tools/audio/sync_unity_audio.py</c> so the committed .meta files
    /// and this postprocessor never disagree:
    ///
    /// 1. <b>normalize is now explicitly OFF</b> - in the committed .meta files, not here, because
    ///    <c>AudioImporter.normalize</c> has no public C# accessor in Unity 6000.3 (it is inspector-only serialized
    ///    state, <c>m_Normalize</c>). Every .meta in the folder carried Unity's default <c>normalize: 1</c>, which
    ///    re-normalises a clip to full scale when the importer downmixes it to mono. The generator authors a ~20 dB
    ///    loudness ladder into the files themselves (a menu move at -24 dBFS, a Weapon Art at -4), so a re-normalise
    ///    would make a light tap exactly as loud as a Break. Unity applies it only when there is an actual downmix and
    ///    these files are already 1-channel, so it was most likely inert - but the ladder is the whole loudness design
    ///    and it should not rest on "most likely". <c>Tools/audio/sync_unity_audio.py</c> writes the flag and
    ///    <c>--check</c> (and the EditMode audio tests) fail if it ever comes back.
    /// 2. <b>The beds and the themes stream.</b> Wave H added looping Ambience and Music cues; the arena bed and the
    ///    two Morrowfang themes are 2-3 MB each, and DecompressOnLoad + preload would hold all of them in memory and
    ///    pay for them at scene load. Over 1 MiB (the longest one-shot in the project is 3.25 s / ~312 KiB, so nothing
    ///    percussive can cross this line by accident) the clip is a bed: Vorbis + Streaming + load in background.
    ///    Short cues keep PCM so their transients are not Vorbis-smeared, which is the reason this rule exists at all.
    /// </summary>
    public sealed class GeneratedAudioImportRules : AssetPostprocessor
    {
        /// <summary>Above this size a generated clip is a bed or a theme, not a one-shot (see the class remarks).</summary>
        public const long StreamingBytes = 1024L * 1024L;

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(PresentationEditorPaths.AudioGeneratedFolder + "/", StringComparison.Ordinal)) return;
            bool streaming = false;
            try { streaming = new FileInfo(assetPath).Length > StreamingBytes; }
            catch (IOException) { streaming = false; }   // unreadable: fall back to the safe, lossless setting
            AudioImporter importer = (AudioImporter)assetImporter;
            AudioImporterSampleSettings s = importer.defaultSampleSettings;
            s.loadType = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = streaming ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            s.quality = streaming ? 0.7f : 1f;
            s.preloadAudioData = !streaming;
            importer.defaultSampleSettings = s;
            importer.forceToMono = true;
            importer.loadInBackground = streaming;   // normalize: see the class remarks - it lives in the .meta, not in this API
        }
    }
}
