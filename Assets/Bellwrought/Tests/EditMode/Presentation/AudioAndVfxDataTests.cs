// Bellwrought.Tests.EditMode.Presentation — pure audio math, the snapshot table, cue library indexing, the cue log ring,
// and the generated audio manifest against the ids CombatAudioBinder emits.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class AudioMixMathTests
    {
        [Test]
        public void DbLinearRoundTrip_AndSilenceFloor()
        {
            Assert.AreEqual(1f, AudioMixMath.DbToLinear(0f), 1e-5f);
            Assert.AreEqual(0.5012f, AudioMixMath.DbToLinear(-6f), 1e-3f);
            Assert.AreEqual(0f, AudioMixMath.DbToLinear(-80f));
            Assert.AreEqual(0f, AudioMixMath.DbToLinear(-120f));
            Assert.AreEqual(0f, AudioMixMath.LinearToDb(1f), 1e-5f);
            Assert.AreEqual(-80f, AudioMixMath.LinearToDb(0f));
            Assert.AreEqual(-12f, AudioMixMath.LinearToDb(AudioMixMath.DbToLinear(-12f)), 1e-3f);
        }

        [Test]
        public void Semitones_Steps_Sliders_Pan()
        {
            Assert.AreEqual(2f, AudioMixMath.SemitonesToPitch(12f), 1e-5f);
            Assert.AreEqual(1.0595f, AudioMixMath.SemitonesToPitch(1f), 1e-3f);
            Assert.AreEqual(-3f, AudioMixMath.MoveTowardsDb(0f, -10f, 3f), 1e-5f);
            Assert.AreEqual(-10f, AudioMixMath.MoveTowardsDb(-9f, -10f, 3f), 1e-5f, "no overshoot, exact arrival");
            Assert.AreEqual(3.2f, AudioMixMath.StepDb(0.4f, 0.016f), 1e-4f, "full 80 dB range over 0.4 s at 16 ms");
            Assert.AreEqual(0f, AudioMixMath.SliderToDb(1f));
            Assert.AreEqual(-80f, AudioMixMath.SliderToDb(0f));
            Assert.AreEqual(-12.04f, AudioMixMath.SliderToDb(0.5f), 1e-2f);
            Assert.AreEqual(0f, AudioMixMath.PanFor(Vector3.zero, Vector3.right, new Vector3(4f, 0f, 0f), true), "mono mix never pans");
            Assert.AreEqual(0.5f, AudioMixMath.PanFor(Vector3.zero, Vector3.right, new Vector3(4f, 0f, 0f), false), 1e-4f);
            Assert.AreEqual(-0.6f, AudioMixMath.PanFor(Vector3.zero, Vector3.right, new Vector3(-40f, 0f, 0f), false), 1e-4f, "clamped at ±0.6");
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class AudioSnapshotTableTests
    {
        [Test]
        public void EverySnapshot_KeepsMasterAtZero_AndHasATransition()
        {
            AudioSnapshotTable t = new AudioSnapshotTable();
            for (int s = 0; s < AudioBuses.SnapshotCount; s++)
            {
                Assert.AreEqual(0f, t.Db((AudioSnapshotId)s, AudioBus.Master), "master stays 0 dB in " + (AudioSnapshotId)s);
                Assert.Greater(t.TransitionSeconds((AudioSnapshotId)s), 0f);
            }
            Assert.AreEqual(0f, t.Db(AudioSnapshotId.Combat, AudioBus.Telegraphs), "telegraphs sit at 0 dB in combat (A5 §6.2)");
            Assert.AreEqual(-6f, t.Db(AudioSnapshotId.Combat, AudioBus.Music));
            Assert.AreEqual(400f, t.LowPassHz(AudioSnapshotId.Pause), "pause applies the 400 Hz low-pass");
            Assert.AreEqual(-18f, t.Db(AudioSnapshotId.Pause, AudioBus.Weapons));
            Assert.AreEqual(-4f, t.Db(AudioSnapshotId.Pause, AudioBus.UI), "UI stays audible in pause");
            Assert.AreEqual(AudioBuses.SilentDb, t.Db(AudioSnapshotId.PlayerDeath, AudioBus.Impacts), "impacts silent on death");
            Assert.AreEqual(AudioSnapshotTable.NoLowPassHz, t.LowPassHz(AudioSnapshotId.Combat));
            t.Override(AudioSnapshotId.Combat, AudioBus.Music, -9f);
            Assert.AreEqual(-9f, t.Db(AudioSnapshotId.Combat, AudioBus.Music));
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class AudioCueLibraryTests
    {
        [Test]
        public void Index_LastDuplicateWins_UnknownMisses_HasClips()
        {
            AudioCueLibrary lib = ScriptableObject.CreateInstance<AudioCueLibrary>();
            try
            {
                lib.SetEntries(new[]
                {
                    new AudioCueEntry { id = "a", gainDb = 1f },
                    new AudioCueEntry { id = "b", gainDb = 2f },
                    new AudioCueEntry { id = "a", gainDb = 3f },
                    null,
                    new AudioCueEntry { id = "", gainDb = 4f },
                });
                int i;
                Assert.IsTrue(lib.TryGetIndex("a", out i));
                Assert.AreEqual(2, i, "last duplicate wins (the generator reports duplicates as errors)");
                AudioCueEntry e;
                Assert.IsTrue(lib.TryGet("b", out e));
                Assert.AreEqual(2f, e.gainDb);
                Assert.IsFalse(lib.TryGet("zzz", out e));
                Assert.IsFalse(lib.TryGetIndex(null, out i));
                Assert.IsFalse(lib.Get(0).HasClips);
                lib.Get(0).clips = new AudioClip[] { null };
                Assert.IsFalse(lib.Get(0).HasClips, "null slots do not count");
                Assert.AreEqual(5, lib.Count);
            }
            finally
            {
                Object.DestroyImmediate(lib);
            }
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class PresentationCueLogTests
    {
        [Test]
        public void Ring_DropsOldest_AndCopiesRanges()
        {
            PresentationCueLog log = new PresentationCueLog(8);
            Assert.AreEqual(8, log.Capacity);
            for (int t = 0; t < 10; t++) log.Add(t, CueStamp.KindAudio, "impact.iron", Vector3.zero);
            Assert.AreEqual(8, log.Count);
            Assert.AreEqual(10, log.TotalAdded);
            Assert.AreEqual(2, log.Get(0).Tick, "oldest surviving stamp");
            Assert.AreEqual(9, log.Get(7).Tick);
            CueStamp[] into = new CueStamp[16];
            Assert.AreEqual(3, log.CopyRange(5, 7, into));
            Assert.AreEqual(5, into[0].Tick);
            Assert.AreEqual(7, into[2].Tick);
            Assert.AreEqual(0, log.CopyRange(0, 1, into), "dropped ticks are gone");
            CueStamp[] small = new CueStamp[2];
            Assert.AreEqual(2, log.CopyRange(2, 9, small), "bounded by the destination");
            log.Clear();
            Assert.AreEqual(0, log.Count);
        }
    }

    /// <summary>The generated manifest (Tools/audio/synth_sfx.py) must define every cue id CombatAudioBinder can emit, with files on disk.</summary>
    [TestFixture]
    [Category("F1")]
    public sealed class AudioManifestTests
    {
        private static string ManifestPath => Path.Combine(Application.dataPath, "Bellwrought", "Audio", "Generated", "manifest.json");

        [Test]
        public void Manifest_CoversEveryBinderCue_AndFilesExist()
        {
            Assert.IsTrue(File.Exists(ManifestPath), "manifest missing at " + ManifestPath + " (run Tools/audio/synth_sfx.py)");
            AudioLibraryGenerator.ManifestFile manifest = JsonUtility.FromJson<AudioLibraryGenerator.ManifestFile>(File.ReadAllText(ManifestPath));
            Assert.IsNotNull(manifest);
            Assert.AreEqual(AudioLibraryGenerator.ManifestSchema, manifest.schema);
            Assert.AreEqual(48000, manifest.sampleRate);
            HashSet<string> ids = new HashSet<string>();
            string folder = Path.GetDirectoryName(ManifestPath);
            List<string> problems = new List<string>();
            for (int i = 0; i < manifest.cues.Length; i++)
            {
                AudioLibraryGenerator.ManifestCue c = manifest.cues[i];
                if (!ids.Add(c.id)) problems.Add("duplicate id " + c.id);
                if (c.files == null || c.files.Length == 0) problems.Add(c.id + " has no files");
                for (int f = 0; c.files != null && f < c.files.Length; f++)
                    if (!File.Exists(Path.Combine(folder, c.files[f]))) problems.Add(c.id + ": missing file " + c.files[f]);
                if (c.maxVoices < 1) problems.Add(c.id + ": maxVoices < 1");
                AudioBus bus;
                if (!System.Enum.TryParse(c.bus, true, out bus)) problems.Add(c.id + ": unknown bus " + c.bus);
            }
            List<string> binder = AudioLibraryGenerator.BinderCueIds();
            Assert.Greater(binder.Count, 40, "binder id reflection found the cue tables");
            for (int i = 0; i < binder.Count; i++)
                if (!ids.Contains(binder[i])) problems.Add("binder cue not in manifest: " + binder[i]);
            Assert.IsTrue(problems.Count == 0, string.Join("\n", problems));
        }
    }
}
