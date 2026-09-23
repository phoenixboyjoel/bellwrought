// Bellwrought.Tests.EditMode.Audio — when the room is heard and when the theme enters.
//
// The rules under test are RESEARCH_atmosphere.md §6's, and they are structural rather than numeric, which is exactly
// what a test can hold: the hub is never scored, the theme enters on a threshold rather than a fade, phase two
// crossfades, death stops the music, and the sparse room events never form a rhythm.
using Bellwrought.Presentation;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Audio
{
    [TestFixture]
    [Category("H3")]
    public sealed class AmbienceDirectorTests
    {
        private RecordingSink _sink;
        private AmbienceDirector _director;

        [SetUp]
        public void SetUp()
        {
            _sink = new RecordingSink(null) { AcceptAnything = true };
            _director = new AmbienceDirector();
            _director.Bind(_sink);
            _director.Reseed(12345u);
        }

        [Test]
        public void ArenaGetsTheArenaBed_HubGetsTheHubBed()
        {
            _director.EnterScene(true, 0L);
            Assert.AreEqual(AmbienceDirector.ArenaBed, _director.Bed);
            CollectionAssert.Contains(_sink.Loops, AmbienceDirector.ArenaBed);

            _sink.Clear();
            _director.EnterScene(false, 100L);
            Assert.AreEqual(AmbienceDirector.HubBed, _director.Bed);
            CollectionAssert.Contains(_sink.FadedOut, AmbienceDirector.ArenaBed);
            CollectionAssert.Contains(_sink.Loops, AmbienceDirector.HubBed);
        }

        /// <summary>
        /// §6.1, Yui Tanimura on the record: music outside boss battles "would get in the way of the actual
        /// strategizing throughout the game". The hub is this game's exploration, so nothing here may score it.
        /// </summary>
        [Test]
        public void TheHubIsNeverScored()
        {
            _director.EnterScene(false, 0L);
            _director.BossEngaged(1L);          // a stray boss event must not put music in the cloister
            Assert.IsNull(_director.Theme);
            CollectionAssert.DoesNotContain(_sink.Loops, AmbienceDirector.MusicPhaseOne);
            CollectionAssert.DoesNotContain(_sink.Loops, AmbienceDirector.MusicPhaseTwo);
        }

        /// <summary>§6.3: "Entry is a threshold, not a fade ... the transition is abrupt by design."</summary>
        [Test]
        public void TheThemeEntersOnAThreshold_AndOnlyOnce()
        {
            _director.EnterScene(true, 0L);
            _sink.Clear();
            _director.BossEngaged(10L);
            Assert.AreEqual(AmbienceDirector.MusicPhaseOne, _director.Theme);
            CollectionAssert.Contains(_sink.Loops, AmbienceDirector.MusicPhaseOne);
            Assert.AreEqual(0f, _sink.FadeInSeconds[_sink.Loops.IndexOf(AmbienceDirector.MusicPhaseOne)], "the theme must not fade in");

            int loopsBefore = _sink.Loops.Count;
            _director.BossEngaged(20L);
            _director.BossEngaged(40L);
            Assert.AreEqual(loopsBefore, _sink.Loops.Count, "every later boss state must not restart the theme");
        }

        [Test]
        public void PhaseTwo_Crossfades_AndIsIdempotent()
        {
            _director.EnterScene(true, 0L);
            _director.BossEngaged(10L);
            _sink.Clear();

            _director.PhaseTwo(200L);
            Assert.AreEqual(AmbienceDirector.MusicPhaseTwo, _director.Theme);
            CollectionAssert.Contains(_sink.FadedOut, AmbienceDirector.MusicPhaseOne);
            CollectionAssert.Contains(_sink.Loops, AmbienceDirector.MusicPhaseTwo);
            Assert.Greater(_sink.FadeInSeconds[_sink.Loops.IndexOf(AmbienceDirector.MusicPhaseTwo)], 0f,
                "the phase turn is mid-fight: a hard cut here reads as a bug, not as an effect");

            int loops = _sink.Loops.Count;
            _director.PhaseTwo(260L);
            Assert.AreEqual(loops, _sink.Loops.Count);
        }

        /// <summary>§6.4 on the death card: "Music stops." Fast on the player's death, gently on the boss's.</summary>
        [Test]
        public void DeathStopsTheMusic_AndLeavesTheRoom()
        {
            _director.EnterScene(true, 0L);
            _director.BossEngaged(10L);
            _sink.Clear();
            _director.PlayerDied();
            Assert.IsNull(_director.Theme);
            CollectionAssert.Contains(_sink.FadedOut, AmbienceDirector.MusicPhaseOne);
            CollectionAssert.DoesNotContain(_sink.FadedOut, AmbienceDirector.ArenaBed);
            Assert.AreEqual(AmbienceDirector.ThemeDeathSeconds, _sink.FadeOutSeconds[0], 1e-4f);

            // ... and a dead encounter cannot be restarted by a late boss state on the way out.
            _director.BossEngaged(30L);
            Assert.IsNull(_director.Theme);
            _director.EncounterReset();
            _director.BossEngaged(40L);
            Assert.AreEqual(AmbienceDirector.MusicPhaseOne, _director.Theme, "retry-in-place must bring the theme back");
        }

        [Test]
        public void BossDeath_LetsTheThemeGo_RatherThanCuttingIt()
        {
            _director.EnterScene(true, 0L);
            _director.BossEngaged(10L);
            _sink.Clear();
            _director.BossDied();
            Assert.IsNull(_director.Theme);
            Assert.AreEqual(AmbienceDirector.ThemeVictorySeconds, _sink.FadeOutSeconds[0], 1e-4f);
            Assert.Greater(AmbienceDirector.ThemeVictorySeconds, AmbienceDirector.ThemeDeathSeconds);
        }

        /// <summary>
        /// §6.2: "two or three sparse diegetic one-shots on long randomised intervals ... long enough apart that they
        /// never form a rhythm." Two properties carry that: the gap is always inside the authored band, and the same
        /// event never fires twice running (two bells in a row is the one pattern an ear will latch onto).
        /// </summary>
        [Test]
        public void SparseOneShots_AreNeverRhythmic_AndNeverRepeat()
        {
            _director.EnterScene(true, 0L);
            _sink.Clear();

            string previous = null;
            float sinceLast = 0f;
            int fired = 0;
            for (int frame = 0; frame < 20000; frame++)          // 20 000 x 1/60 s = 333 s of arena
            {
                int before = _sink.Played.Count;
                _director.Step(1f / 60f, frame);
                sinceLast += 1f / 60f;
                if (_sink.Played.Count == before) continue;
                string cue = _sink.Played[_sink.Played.Count - 1];
                fired++;
                Assert.AreNotEqual(previous, cue, "the same room event fired twice in a row");
                Assert.GreaterOrEqual(sinceLast, AmbienceDirector.OneShotMinSeconds - 0.2f, "two room events too close together");
                Assert.LessOrEqual(sinceLast, AmbienceDirector.OneShotMaxSeconds + 0.2f, "the room went quiet for longer than authored");
                previous = cue;
                sinceLast = 0f;
            }
            Assert.Greater(fired, 8, "the arena produced almost no sparse events over five and a half minutes");
            for (int i = 0; i < _sink.Played.Count; i++)
                CollectionAssert.Contains(AmbienceDirector.ArenaOneShots, _sink.Played[i]);
        }

        [Test]
        public void TheHubDoesNotRattleTheHoundsChain()
        {
            _director.EnterScene(false, 0L);
            _sink.Clear();
            for (int frame = 0; frame < 12000; frame++) _director.Step(1f / 60f, frame);
            Assert.Greater(_sink.Played.Count, 0);
            for (int i = 0; i < _sink.Played.Count; i++)
                Assert.AreNotEqual(AmbienceDirector.ChainShift, _sink.Played[i], "the chain belongs to Morrowfang, not to the cloister");
        }

        [Test]
        public void PauseStopsScheduling_AndLoadSpikesDoNotFlushTheQueue()
        {
            _director.EnterScene(true, 0L);
            _sink.Clear();
            _director.SetSuspended(true);
            for (int frame = 0; frame < 6000; frame++) _director.Step(1f / 60f, frame);
            Assert.IsEmpty(_sink.Played, "the room kept scheduling events while paused");

            _director.SetSuspended(false);
            float before = _director.SecondsToNextOneShot;
            _director.Step(5f, 0L);                              // a five-second hitch
            Assert.GreaterOrEqual(_director.SecondsToNextOneShot, 0f);
            Assert.LessOrEqual(_sink.Played.Count, 1, "one hitch must not fire a queue of room events");
            Assert.Greater(before, 0f);
        }

        [Test]
        public void LeavingAScene_TakesEverythingWithIt()
        {
            _director.EnterScene(true, 0L);
            _director.BossEngaged(10L);
            _sink.Clear();
            _director.LeaveScene();
            Assert.IsNull(_director.Bed);
            Assert.IsNull(_director.Theme);
            CollectionAssert.Contains(_sink.FadedOut, AmbienceDirector.ArenaBed);
            CollectionAssert.Contains(_sink.FadedOut, AmbienceDirector.MusicPhaseOne);

            _sink.Clear();
            for (int frame = 0; frame < 6000; frame++) _director.Step(1f / 60f, frame);
            Assert.IsEmpty(_sink.Played, "a scene that is gone must not keep making noises");
        }
    }
}
