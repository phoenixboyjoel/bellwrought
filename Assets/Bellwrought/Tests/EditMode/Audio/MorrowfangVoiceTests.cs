// Bellwrought.Tests.EditMode.Audio — SOULSLIKE_SPEC §10 acceptance #7 ("Morrowfang makes its own sounds: 11/11
// telegraph cues, a death cue, hurt vocalisations") and the audio half of #6 ("a light hit and a heavy hit are
// distinguishable through each channel independently").
//
// These are the tests that would have caught the Wave H finding. At bb49f1f all eleven authored cue ids were absent
// from AudioCueLibrary.asset and every tell fell through to telegraph.generic; nothing failed, because nothing asked.
using System.Collections.Generic;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Audio
{
    [TestFixture]
    [Category("H3")]
    public sealed class MorrowfangVoiceTests
    {
        /// <summary>The eleven ids MorrowfangIds.cs authors. Listed here so a rename on either side fails loudly.</summary>
        private static readonly string[] AuthoredTellCues =
        {
            MorrowfangIds.CueCollarClickOne, MorrowfangIds.CueCollarClickTwo, MorrowfangIds.CueShoulderRise,
            MorrowfangIds.CueChestLow, MorrowfangIds.CueChainTaut, MorrowfangIds.CueChainDrag,
            MorrowfangIds.CueChainSnag, MorrowfangIds.CuePawScrape, MorrowfangIds.CueTwoBell,
            MorrowfangIds.CueFrenzy, MorrowfangIds.CueCollarBreak,
        };

        private AudioCueLibrary _library;

        [SetUp]
        public void SetUp()
        {
            _library = RecordingSink.LoadLibrary();
            Assert.IsNotNull(_library, "AudioCueLibrary.asset missing at " + PresentationEditorPaths.AudioLibraryPath);
        }

        private void AssertBound(string cueId, string why)
        {
            AudioCueEntry entry;
            Assert.IsTrue(_library.TryGet(cueId, out entry), why + ": cue '" + cueId + "' is not in AudioCueLibrary.asset");
            Assert.IsTrue(entry.HasClips, why + ": cue '" + cueId + "' has no clip bound");
        }

        // ------------------------------------------------------------------ acceptance #7

        [Test]
        public void All_Eleven_AuthoredTellCues_AreInTheLibrary()
        {
            Assert.AreEqual(11, AuthoredTellCues.Length);
            for (int i = 0; i < AuthoredTellCues.Length; i++) AssertBound(AuthoredTellCues[i], "acceptance #7 (11/11 telegraph cues)");
        }

        [Test]
        public void Death_PhaseTwo_AndHurtVocalisations_AreInTheLibrary()
        {
            for (int i = 0; i < CombatAudioBinder.MorrowfangVoiceIds.Length; i++)
                AssertBound(CombatAudioBinder.MorrowfangVoiceIds[i], "acceptance #7 (death cue + hurt vocalisations)");
        }

        /// <summary>
        /// THE criterion the brief names: "a test that fails if a telegraph falls back to telegraph.generic".
        ///
        /// It runs the shipped decision - CombatAudioBinder.PlayTelegraph - over the shipped cue library, once per
        /// authored branch, with the exact (CueId, AccessibilityTag, CueSeverity) triple BossStateMachine publishes at
        /// Telegraph entry (BossStateMachine.cs:620 takes them straight off the BranchDefinition).
        /// </summary>
        [Test]
        public void NoAuthoredBranch_FallsBackToTelegraphGeneric()
        {
            RecordingSink sink = new RecordingSink(_library);
            PresentationCueLog log = new PresentationCueLog(256);
            List<string> generic = new List<string>();
            int ownVoice = 0, pulseOnly = 0;

            MorrowfangBranch[] branches = MorrowfangAttackTable.All;
            Assert.Greater(branches.Length, 0, "the attack table produced no branches");
            int sharedFloorCue = 0;
            for (int i = 0; i < branches.Length; i++)
            {
                MorrowfangBranch b = branches[i];
                if (b.CueId == Bellwrought.Bosses.BranchDefinition.BrokenRingFloorCue) sharedFloorCue++;
                sink.Clear();
                int sounded = CombatAudioBinder.PlayTelegraph(sink, log, 0L, b.CueId, Vector3.zero, b.AccessibilityTag, b.CueSeverity);
                Assert.Greater(sounded, 0, b.BranchId + ": its tell made no sound at all");
                if (sink.Played.Contains(CombatAudioBinder.TelegraphGeneric)) generic.Add(b.BranchId);
                if (sink.Played.Contains(b.CueId) && b.CueId.StartsWith(MorrowfangIds.BossId)) ownVoice++;
                else if (sink.Played.Contains(CombatAudioBinder.UndeflectablePulse)) pulseOnly++;
            }

            Assert.IsEmpty(generic,
                "these branches still fall back to telegraph.generic: " + string.Join(", ", generic.ToArray()));
            Assert.AreEqual(branches.Length - sharedFloorCue, ownVoice,
                "every branch that names its own cue on TelegraphStarted must be heard saying it");
            // The rest are the branches whose BranchDefinition.cueId is the SHARED floorcue.broken_ring, which A4 §9
            // *requires* for undeflectable melee - so TelegraphStarted carries no boss cue for them at all and they
            // announce with the accessibility pulse alone. Their authored voices exist as assets (the test above) and
            // become reachable the moment BossStateMachine publishes a per-step BossAudioCue; see H3_VOICE.md,
            // shared-contract request 1. Asserting the identity rather than a ceiling keeps this honest when H5 adds
            // branches and silent when H4 lands the publisher.
            Assert.AreEqual(sharedFloorCue, pulseOnly,
                "a branch is neither speaking with its own voice nor announcing with the shared pulse");
        }

        [Test]
        public void EveryAuthoredStepCue_HasAnAsset()
        {
            List<string> missing = new List<string>();
            MorrowfangBranch[] branches = MorrowfangAttackTable.All;
            for (int i = 0; i < branches.Length; i++)
            {
                for (int s = 0; s < branches[i].Steps.Length; s++)
                {
                    string cue = branches[i].Steps[s].AudioCueId;
                    if (string.IsNullOrEmpty(cue) || !cue.StartsWith(MorrowfangIds.BossId)) continue;
                    AudioCueEntry entry;
                    if (!_library.TryGet(cue, out entry) || !entry.HasClips) missing.Add(branches[i].Steps[s].AttackId + " -> " + cue);
                }
            }
            Assert.IsEmpty(missing, "authored step audio cues with no asset: " + string.Join(", ", missing.ToArray()));
        }

        [Test]
        public void TellCues_AreOnTheTelegraphBus_AndVoicesOnTheBossBus()
        {
            for (int i = 0; i < AuthoredTellCues.Length; i++)
            {
                AudioCueEntry entry;
                Assert.IsTrue(_library.TryGet(AuthoredTellCues[i], out entry));
                Assert.AreEqual(AudioBus.Telegraphs, entry.bus, AuthoredTellCues[i] + " is a tell and belongs on the Telegraphs bus (0 dB in Combat)");
            }
            for (int i = 0; i < CombatAudioBinder.MorrowfangVoiceIds.Length; i++)
            {
                AudioCueEntry entry;
                Assert.IsTrue(_library.TryGet(CombatAudioBinder.MorrowfangVoiceIds[i], out entry));
                Assert.AreEqual(AudioBus.Boss, entry.bus,
                    CombatAudioBinder.MorrowfangVoiceIds[i] + " is the animal's own voice and belongs on the Boss bus, which the "
                    + "PlayerDeath / BossDeath snapshots mix separately from Telegraphs");
            }
        }

        // ------------------------------------------------------------------ acceptance #6, the audio half

        /// <summary>
        /// A light hit and a heavy hit must be tellable apart through audio alone. The impact layers already do this
        /// (body_light -15 dBFS / 0.16 s against body_heavy -9 / 0.34); this pins that the boss's own voice agrees
        /// with them instead of contradicting them - louder, longer, and LOWER, which is the direction the perception
        /// literature supports for "bigger" (RESEARCH_impact_feel.md §6: loudness beats pitch, and a longer contact
        /// reads as heavier).
        /// </summary>
        [Test]
        public void HurtVoice_LouderLongerLower_AsTheBlowGetsHeavier()
        {
            AudioLibraryGenerator.ManifestFile m = Manifest.Load();
            List<Wav> light = Manifest.Read(m, "morrowfang.cue.hurt_light");
            List<Wav> heavy = Manifest.Read(m, "morrowfang.cue.hurt_heavy");
            List<Wav> brk = Manifest.Read(m, "morrowfang.cue.hurt_break");
            Assert.IsNotEmpty(light);
            Assert.IsNotEmpty(heavy);
            Assert.IsNotEmpty(brk);

            Assert.Greater(heavy[0].PeakDbfs, light[0].PeakDbfs + 2f, "the heavy grunt must be audibly louder");
            Assert.Greater(brk[0].PeakDbfs, heavy[0].PeakDbfs + 2f, "the Break bellow must be louder still");
            Assert.Greater(heavy[0].Seconds, light[0].Seconds * 1.5f, "the heavy grunt must be audibly longer");
            Assert.Greater(brk[0].Seconds, heavy[0].Seconds * 1.5f);
            Assert.Less(heavy[0].CentroidHz(), light[0].CentroidHz(),
                "a bigger sound source is a LOWER one; if the heavy grunt reads brighter than the light one the cue is fighting the hit");
        }

        /// <summary>
        /// The tells must not all sound the same, and the family must hold together: the collar is brass and the chain
        /// is iron, so the two collar clicks sit near the project's brass impact and the chain cues near its iron.
        /// </summary>
        [Test]
        public void TellCues_AreSpectrallyDistinct_AndMatchTheirMaterial()
        {
            AudioLibraryGenerator.ManifestFile m = Manifest.Load();
            float brass = Manifest.Read(m, "impact.brass")[0].CentroidHz();
            float iron = Manifest.Read(m, "impact.iron")[0].CentroidHz();
            Assert.Greater(iron, brass, "reference: the project's iron impact is brighter than its brass one");

            float click = Manifest.Read(m, MorrowfangIds.CueCollarClickOne)[0].CentroidHz();
            float taut = Manifest.Read(m, MorrowfangIds.CueChainTaut)[0].CentroidHz();
            float chest = Manifest.Read(m, MorrowfangIds.CueChestLow)[0].CentroidHz();
            Assert.Greater(taut, click, "the chain (iron) must read brighter than the collar (brass)");
            Assert.Less(chest, click * 0.6f, "'a low rising bell tone' must be the lowest thing in the tell vocabulary");

            // No two tells may be the same length to within a frame: length is the cheapest discriminator the ear has.
            List<float> lengths = new List<float>();
            for (int i = 0; i < AuthoredTellCues.Length; i++)
            {
                float seconds = Manifest.Read(m, AuthoredTellCues[i])[0].Seconds;
                for (int j = 0; j < lengths.Count; j++)
                    Assert.Greater(Mathf.Abs(lengths[j] - seconds), 1f / 60f,
                        AuthoredTellCues[i] + " is the same length as another tell to within one tick");
                lengths.Add(seconds);
            }
        }
    }
}
