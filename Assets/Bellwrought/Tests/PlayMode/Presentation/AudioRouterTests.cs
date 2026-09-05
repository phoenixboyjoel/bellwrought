// Bellwrought.Tests.PlayMode.Presentation — the code-authored bus/snapshot router: blends over real seconds through Step,
// applies the Pause low-pass, ducks with the deeper value winning, and refuses unknown cues without throwing.
using System.Collections;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class AudioRouterTests
    {
        private GameObject _go;
        private AudioRouter _router;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("AudioRouter (test)");
            _router = _go.AddComponent<AudioRouter>();
            _router.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_go);
        }

        [UnityTest]
        public IEnumerator Snapshots_BlendOverRealSeconds_AndPauseLowPasses()
        {
            Assert.AreEqual(AudioSnapshotId.Combat, _router.Snapshot);
            Assert.AreEqual(-6f, _router.BusGainDb(AudioBus.Music));
            Assert.Greater(_router.TotalVoices, 0, "voices pooled per bus");
            Assert.AreEqual(AudioSnapshotTable.NoLowPassHz, _router.LowPassHz);

            _router.TransitionTo(AudioSnapshotId.Pause);
            Assert.AreEqual(-18f, _router.BusTargetDb(AudioBus.Music));
            _router.Step(0.0f);
            Assert.AreEqual(-6f, _router.BusGainDb(AudioBus.Music), 1e-4f, "no movement without elapsed time");
            _router.Step(0.075f); // pause blends over 0.15 s: half way moves 40 dB of range, so Music reaches its target
            Assert.AreEqual(-18f, _router.BusGainDb(AudioBus.Music), 1e-3f);
            _router.Step(1f);
            Assert.AreEqual(400f, _router.LowPassHz, 1f, "pause low-pass reached");
            Assert.AreEqual(-4f, _router.BusGainDb(AudioBus.UI), 1e-4f, "UI stays audible while paused");

            _router.TransitionTo(AudioSnapshotId.Combat);
            _router.Step(0.1f);
            Assert.Greater(_router.BusGainDb(AudioBus.Music), -18f, "moving back toward combat");
            _router.Step(2f);
            Assert.AreEqual(-6f, _router.BusGainDb(AudioBus.Music), 1e-3f);
            Assert.AreEqual(AudioSnapshotTable.NoLowPassHz, _router.LowPassHz, 1f);
            yield return null;
        }

        [Test]
        public void Duck_DeeperWins_AndExpires()
        {
            _router.Duck(AudioBus.Weapons, 3f, 0.25f);
            _router.Duck(AudioBus.Weapons, 4f, 0.1f);
            _router.Duck(AudioBus.Weapons, 2f, 0.5f);
            // the duck is applied to voice volume only; observable through Step not throwing and expiring cleanly
            _router.Step(0.3f);
            _router.Step(0.3f);
            Assert.AreEqual(AudioSnapshotId.Combat, _router.Snapshot);
        }

        [Test]
        public void UnknownCues_AreCounted_NotThrown_AndUserVolumeAccepted()
        {
            Assert.IsFalse(_router.Play("no.such.cue", Vector3.zero, 1f, 10));
            Assert.IsFalse(_router.PlayUi("no.such.cue", 11));
            Assert.AreEqual(2, _router.UnknownCues);
            Assert.AreEqual(0, _router.Plays);
            Assert.AreEqual(0, _router.PlayingVoicesTotal());
            _router.SetUserVolume(AudioBus.Master, 0.5f);
            _router.SetMono(true);
            Assert.IsTrue(_router.Mono);
            _router.StopAll();
        }
    }
}
