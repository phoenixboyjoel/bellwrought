// Bellwrought.Tests.EditMode.Audio — the generated corpus itself, measured off disk.
//
// AUDIT_hit_feedback.md §5 named the hole these close: "Peak dBFS and RMS here are measured from the files, but ...
// whether a landed light hit is audible over arena ambience at default volumes is a listening test, not a file
// measurement." A listening test is still out of reach from a lane that cannot run the game, but the half that IS
// mechanical — is the file silent, does the loop click, did the committed library drift from the manifest, did the
// importer quietly put the loudness ladder back — is mechanical, and was never checked.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Audio
{
    [TestFixture]
    [Category("H3")]
    public sealed class GeneratedAudioTests
    {
        /// <summary>Under this a cue is inaudible at any sane bus gain; a synth bug that produces silence lands here.</summary>
        private const float SilenceDbfs = -60f;

        private AudioLibraryGenerator.ManifestFile _manifest;

        [SetUp]
        public void SetUp()
        {
            Assert.IsTrue(File.Exists(Manifest.Path_), "manifest missing (run Tools/audio/synth_sfx.py)");
            _manifest = Manifest.Load();
            Assert.IsNotNull(_manifest);
        }

        [Test]
        public void EveryGeneratedClip_ContainsASound()
        {
            List<string> problems = new List<string>();
            for (int i = 0; i < _manifest.cues.Length; i++)
            {
                AudioLibraryGenerator.ManifestCue c = _manifest.cues[i];
                for (int f = 0; f < c.files.Length; f++)
                {
                    string full = Path.Combine(Manifest.Folder, c.files[f]);
                    if (!File.Exists(full)) { problems.Add(c.id + ": missing " + c.files[f]); continue; }
                    Wav w = Wav.Read(full);
                    if (w.Seconds <= 0.01f) problems.Add(c.id + ": " + c.files[f] + " is " + w.Seconds + " s long");
                    else if (w.PeakDbfs < SilenceDbfs) problems.Add(c.id + ": " + c.files[f] + " peaks at " + w.PeakDbfs.ToString("0.0") + " dBFS");
                    else if (w.RmsDbfs < SilenceDbfs) problems.Add(c.id + ": " + c.files[f] + " is a click in silence (RMS " + w.RmsDbfs.ToString("0.0") + " dBFS)");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.ToArray()));
        }

        /// <summary>
        /// Each file is normalised to the peak its cue authors, so a drift here means the loudness ladder moved. The
        /// ladder is the whole reason a Weapon Art does not sound like a menu move.
        /// </summary>
        [Test]
        public void EveryClip_HitsItsAuthoredPeak()
        {
            List<string> problems = new List<string>();
            for (int i = 0; i < _manifest.cues.Length; i++)
            {
                AudioLibraryGenerator.ManifestCue c = _manifest.cues[i];
                for (int f = 0; f < c.files.Length; f++)
                {
                    Wav w = Wav.Read(Path.Combine(Manifest.Folder, c.files[f]));
                    // 0.3 dB of slack: the files are 16-bit, so the quantised peak lands just under the float target.
                    if (Mathf.Abs(w.PeakDbfs - c.peakDbfs) > 0.3f)
                        problems.Add(c.id + "/" + c.files[f] + ": peak " + w.PeakDbfs.ToString("0.00") + " dBFS, manifest says " + c.peakDbfs);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.ToArray()));
        }

        /// <summary>
        /// The bed and the two themes are the project's first looping cues. A loop that clicks once per bar is worse
        /// than no bed at all, and it is the kind of defect nobody hears in a 3-second preview and everybody hears in
        /// a 3-minute fight. Synth.finish_loop() skips the tail fade and only circular filters run on a loop, so the
        /// seam should be far below the signal.
        /// </summary>
        [Test]
        public void LoopingCues_AreSeamless()
        {
            int loops = 0;
            for (int i = 0; i < _manifest.cues.Length; i++)
            {
                AudioLibraryGenerator.ManifestCue c = _manifest.cues[i];
                if (!c.loop) continue;
                loops++;
                for (int f = 0; f < c.files.Length; f++)
                {
                    Wav w = Wav.Read(Path.Combine(Manifest.Folder, c.files[f]));
                    Assert.Greater(w.Seconds, 8f, c.id + ": a bed or a theme this short will be heard as a loop");
                    Assert.Less(w.LoopSeamDb(), -12f,
                        c.id + ": the wrap from the last sample to the first is " + w.LoopSeamDb().ToString("0.0")
                        + " dB relative to the clip's own level — that is an audible click once per loop");
                }
            }
            Assert.GreaterOrEqual(loops, 4, "expected the two beds and the two themes to be authored as loops");
        }

        /// <summary>
        /// The committed AudioCueLibrary.asset is written offline by Tools/audio/sync_unity_audio.py because Wave H's
        /// lanes may not open an editor, while AudioLibraryGenerator remains the source of truth. That is a duplicated
        /// writer, so this is the check that keeps the duplication honest: the two must agree on every field.
        /// </summary>
        [Test]
        public void CommittedLibrary_MatchesTheManifest()
        {
            AudioCueLibrary library = RecordingSink.LoadLibrary();
            Assert.IsNotNull(library, "AudioCueLibrary.asset missing at " + PresentationEditorPaths.AudioLibraryPath);
            Assert.AreEqual(_manifest.cues.Length, library.Count, "the library has a different number of cues than the manifest");
            List<string> problems = new List<string>();
            for (int i = 0; i < _manifest.cues.Length; i++)
            {
                AudioLibraryGenerator.ManifestCue c = _manifest.cues[i];
                AudioCueEntry entry;
                if (!library.TryGet(c.id, out entry)) { problems.Add(c.id + ": not in the library"); continue; }
                AudioBus bus;
                if (System.Enum.TryParse(c.bus, true, out bus) && entry.bus != bus) problems.Add(c.id + ": bus " + entry.bus + " != " + c.bus);
                if (entry.loop != c.loop) problems.Add(c.id + ": loop " + entry.loop + " != " + c.loop);
                if (entry.maxVoices != c.maxVoices) problems.Add(c.id + ": maxVoices " + entry.maxVoices + " != " + c.maxVoices);
                if (entry.cooldownTicks != c.cooldownTicks) problems.Add(c.id + ": cooldownTicks " + entry.cooldownTicks + " != " + c.cooldownTicks);
                if (entry.clips == null || entry.clips.Length != c.files.Length) problems.Add(c.id + ": " + (entry.clips == null ? 0 : entry.clips.Length) + " clips, manifest has " + c.files.Length);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.ToArray()));
        }

        /// <summary>
        /// The import settings that the loudness ladder depends on. `normalize` re-normalises a downmixed clip to full
        /// scale; every .meta in the folder carried Unity's default `normalize: 1` until Wave H. It has no public C#
        /// accessor in Unity 6000.3, so the .meta IS the enforcement and this is the thing that watches it.
        /// </summary>
        [Test]
        public void ImportSettings_DoNotRenormalise_AndStreamTheLongCues()
        {
            List<string> problems = new List<string>();
            string[] metas = Directory.GetFiles(Manifest.Folder, "*.wav.meta");
            Assert.Greater(metas.Length, 100, "expected a .meta beside every generated WAV");
            for (int i = 0; i < metas.Length; i++)
            {
                string text = File.ReadAllText(metas[i]);
                string name = Path.GetFileName(metas[i]);
                if (text.Contains("normalize: 1")) problems.Add(name + ": normalize is on, which flattens the authored loudness ladder");
                string wav = metas[i].Substring(0, metas[i].Length - 5);
                if (!File.Exists(wav)) { problems.Add(name + ": orphan meta, no WAV beside it"); continue; }
                bool longClip = new FileInfo(wav).Length > GeneratedAudioImportRules.StreamingBytes;
                bool streaming = text.Contains("loadType: 2");
                if (longClip != streaming)
                    problems.Add(name + (longClip ? ": a bed or theme that is not set to stream" : ": a one-shot set to stream, so its transient arrives late"));
            }
            for (int i = 0; i < _manifest.cues.Length; i++)
                for (int f = 0; f < _manifest.cues[i].files.Length; f++)
                    if (!File.Exists(Path.Combine(Manifest.Folder, _manifest.cues[i].files[f] + ".meta")))
                        problems.Add(_manifest.cues[i].files[f] + ": no .meta, so Unity will invent a GUID the library does not reference");
            Assert.IsEmpty(problems, string.Join("\n", problems.ToArray()));
        }

        /// <summary>
        /// RESEARCH_atmosphere.md §6.2's only mix rule, restated as a measurement: the bed must sit far enough under a
        /// boss wind-up that the wind-up is always the loudest new event. Both sides of the comparison are OUR files
        /// and OUR snapshot table — the research lane obtained no measured audio figure of any kind and declined to
        /// invent one, so there is no external number to check against and none is used.
        /// </summary>
        [Test]
        public void TheBed_SitsFarBelowABossTell_InTheCombatSnapshot()
        {
            AudioSnapshotTable table = new AudioSnapshotTable();
            float bedRms = Manifest.Read(_manifest, AmbienceDirector.ArenaBed)[0].RmsDbfs + table.Db(AudioSnapshotId.Combat, AudioBus.Ambience);
            float tellRms = Manifest.Read(_manifest, "morrowfang.cue.chest_low")[0].RmsDbfs + table.Db(AudioSnapshotId.Combat, AudioBus.Telegraphs);
            float musicRms = Manifest.Read(_manifest, AmbienceDirector.MusicPhaseOne)[0].RmsDbfs + table.Db(AudioSnapshotId.Combat, AudioBus.Music);
            Assert.Greater(tellRms - bedRms, 15f, "a Morrowfang tell is not clearly above the arena bed in the Combat snapshot");
            Assert.Greater(tellRms - musicRms, 6f, "a Morrowfang tell is not clearly above its own boss theme");
            Assert.Greater(musicRms, bedRms, "the theme should be the thing you notice once it enters, not the bed");
        }
    }
}
