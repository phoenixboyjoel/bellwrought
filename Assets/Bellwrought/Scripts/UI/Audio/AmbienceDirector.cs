// Bellwrought.Presentation — when the room is heard and when the theme enters (Wave H / H3, SOULSLIKE_SPEC §5, §7).
//
// WHAT THIS FIXES. AUDIT_atmosphere.md §7: "Ambient bed: 0 cues. Music: 0 cues. The Music and Ambience buses exist and
// are mixed in all eight snapshots; nothing is routed to them ... during a fight the arena is silent except when
// something is struck, swung, dodged, guarded or telegraphed. Between exchanges there is no sound at all."
// The mix table, the voice pools, the pause low-pass and the snapshot blends were all built in Wave B and have been
// waiting since for something to play and for something to decide WHEN.
//
// WHAT IT DELIBERATELY DOES NOT DO. RESEARCH_atmosphere.md §6 is a design constraint, not a gap to fill:
//   * §6.1, Yui Tanimura on the record: music outside boss battles "would get in the way of the actual strategizing".
//     So the hub gets a bed and NO music, and nothing here can start a theme outside an encounter.
//   * §6.2: the bed is one continuous broadband noise plus "two or three sparse diegetic one-shots on long randomised
//     intervals ... long enough apart that they never form a rhythm". Hence the 13-34 s jittered schedule below and
//     the rule that the same one-shot never fires twice in a row.
//   * §6.3: "Entry is a threshold, not a fade." The theme enters with a fade of exactly zero.
//   * §6.4, on death: "Music stops." Abruptly - 0.3 s, not a decay.
//
// This is a plain class, not a MonoBehaviour, on purpose. The one failure mode this lane cannot afford is shipping a
// component nobody puts in a scene: AUDIT_hit_feedback.md channel 7b found exactly that (PlayerAnimationDriver, GUID
// present in zero scenes). CombatAudioBinder is already placed by the scene generators and bound by ArenaSceneRoot, so
// the director lives inside it and is driven from its event handlers. It talks to IAudioSink so its scheduling can be
// tested in EditMode without a scene.
using UnityEngine;

namespace Bellwrought.Presentation
{
    public sealed class AmbienceDirector
    {
        // ---- cue ids (must match Tools/audio/synth_sfx.py; AudioLibraryGenerator warns on any the manifest lacks)
        public const string ArenaBed = "ambience.arena.morrowfang";
        public const string HubBed = "ambience.hub.cloister";
        public const string BellDistant = "ambience.cue.bell_distant";
        public const string StoneSettle = "ambience.cue.stone_settle";
        public const string ChainShift = "ambience.cue.chain_shift";
        public const string MusicPhaseOne = "music.morrowfang.phase_one";
        public const string MusicPhaseTwo = "music.morrowfang.phase_two";

        /// <summary>The room's own sparse events. The chain belongs to the hound, so the hub does not get it.</summary>
        public static readonly string[] ArenaOneShots = { BellDistant, StoneSettle, ChainShift };
        public static readonly string[] HubOneShots = { BellDistant, StoneSettle };

        // ---- timings, in REAL seconds (the bed and the theme are mix moves; they continue through hit-stop by
        //      contract, exactly as AudioRouter's own snapshot blends do — SHARED_CONTRACTS §2).
        public const float BedFadeInSeconds = 2.5f;
        public const float BedFadeOutSeconds = 1.2f;
        public const float ThemeEnterSeconds = 0f;      // §6.3: a threshold, not a fade
        public const float ThemeCrossfadeSeconds = 0.9f;
        public const float ThemeVictorySeconds = 2.4f;  // the boss is down: let it go, do not cut it
        public const float ThemeDeathSeconds = 0.3f;    // §6.4: "Music stops."
        public const float OneShotMinSeconds = 13f;
        public const float OneShotMaxSeconds = 34f;

        private IAudioSink _sink;
        private XorShift128 _rng = new XorShift128(0x9E3779B9u);
        private string _bed;
        private string[] _oneShots = System.Array.Empty<string>();
        private string _theme;
        private string _lastOneShot;
        private float _untilNextOneShot;
        private bool _suspended;
        private bool _encounterOver;
        /// <summary>
        /// Whether the room we are in is a fight. Wave H, root: `BossEngaged` gated only on "no theme already playing",
        /// so a stray boss event in the cloister started the hound's theme in the hub — which
        /// `AmbienceDirectorTests.TheHubIsNeverScored` catches and which the lane's offline port of the same logic did
        /// not. The scene is the authority on whether music may play at all, so the flag is kept rather than inferred
        /// from `_bed`: the bed can legitimately be mid-fade while the answer must already be "no".
        /// </summary>
        private bool _combat;

        public string Bed => _bed;
        public string Theme => _theme;
        /// <summary>Real seconds until the next sparse one-shot; 0 when nothing is scheduled.</summary>
        public float SecondsToNextOneShot => _untilNextOneShot;
        public bool Suspended => _suspended;

        public void Bind(IAudioSink sink)
        {
            _sink = sink;
        }

        /// <summary>Replay determinism: the same attempt seed hears the same sparse events at the same moments.</summary>
        public void Reseed(uint seed)
        {
            _rng.Reseed(seed == 0u ? 0x9E3779B9u : seed);
        }

        /// <summary>A scene is live. <paramref name="combat"/> picks the arena bed over the hub's.</summary>
        public void EnterScene(bool combat, long tick)
        {
            string want = combat ? ArenaBed : HubBed;
            _oneShots = combat ? ArenaOneShots : HubOneShots;
            _combat = combat;
            _encounterOver = false;
            if (!string.Equals(_bed, want, System.StringComparison.Ordinal))
            {
                if (_bed != null && _sink != null) _sink.FadeOutCue(_bed, BedFadeOutSeconds);
                _bed = want;
            }
            if (_sink != null) _sink.PlayLoop(_bed, BedFadeInSeconds, tick);
            ScheduleOneShot();
            // Leaving an arena for the hub must not carry the hound's theme with it.
            if (!combat) StopTheme(ThemeDeathSeconds);
        }

        /// <summary>The scene is going away: everything the director owns leaves with it.</summary>
        public void LeaveScene()
        {
            if (_sink != null)
            {
                if (_bed != null) _sink.FadeOutCue(_bed, BedFadeOutSeconds);
                StopTheme(BedFadeOutSeconds);
            }
            _bed = null;
            _untilNextOneShot = 0f;
        }

        /// <summary>
        /// The fight has started. Called from the first boss state that is neither Dormant nor Intro, which is the
        /// gameplay equivalent of DS3's "the fight starts when the player advances into the arena, not at the fog
        /// wall mesh" (RESEARCH_atmosphere.md §6.3). Idempotent: later states do not restart the theme.
        /// </summary>
        public void BossEngaged(long tick)
        {
            if (!_combat || _encounterOver || _theme != null || _sink == null) return;
            _theme = MusicPhaseOne;
            _sink.PlayLoop(_theme, ThemeEnterSeconds, tick);
        }

        /// <summary>Phase two: crossfade, because the fight has not stopped and a hard cut here would read as a bug.</summary>
        public void PhaseTwo(long tick)
        {
            // `!_combat` for the same reason as BossEngaged: with no theme playing this would otherwise start the
            // phase-two loop outright in a room that is not a fight. Guarding only the entry point would leave the
            // hole open one step further in.
            if (!_combat || _encounterOver || _sink == null) return;
            if (string.Equals(_theme, MusicPhaseTwo, System.StringComparison.Ordinal)) return;
            if (_theme != null) _sink.FadeOutCue(_theme, ThemeCrossfadeSeconds);
            _theme = MusicPhaseTwo;
            _sink.PlayLoop(_theme, ThemeCrossfadeSeconds, tick);
        }

        /// <summary>The boss is dead. The theme goes, the room stays.</summary>
        public void BossDied()
        {
            _encounterOver = true;
            StopTheme(ThemeVictorySeconds);
        }

        /// <summary>The player is dead. §6.4: the music stops, and it stops fast.</summary>
        public void PlayerDied()
        {
            _encounterOver = true;
            StopTheme(ThemeDeathSeconds);
        }

        /// <summary>A retry puts the encounter back on the table without reloading the scene.</summary>
        public void EncounterReset()
        {
            _encounterOver = false;
        }

        /// <summary>Paused: stop scheduling. The Pause snapshot already low-passes and ducks what is playing.</summary>
        public void SetSuspended(bool suspended)
        {
            _suspended = suspended;
        }

        /// <summary>Drive from a real-time callback (the binder's LateUpdate). Only the sparse one-shots need a clock.</summary>
        public void Step(float realDeltaSeconds, long tick)
        {
            if (_sink == null || _bed == null || _suspended || _oneShots.Length == 0) return;
            if (realDeltaSeconds > 0.25f) realDeltaSeconds = 0.25f;   // a load spike must not fire the whole queue
            _untilNextOneShot -= realDeltaSeconds;
            if (_untilNextOneShot > 0f) return;
            ScheduleOneShot();
            string cue = PickOneShot();
            if (cue != null) _sink.Play(cue, Vector3.zero, 0.85f, tick);
        }

        private void ScheduleOneShot()
        {
            _untilNextOneShot = OneShotMinSeconds + _rng.NextFloat01() * (OneShotMaxSeconds - OneShotMinSeconds);
        }

        /// <summary>
        /// Never the same event twice running: two bells in a row is the one pattern the ear will latch onto, and
        /// §6.2's whole rule is that these must never form one. Drawn from the set with the previous one removed rather
        /// than by rejection sampling, so a scheduled event can never be skipped — a skipped event would silently
        /// double the gap and put a hole in the room.
        /// </summary>
        private string PickOneShot()
        {
            if (_oneShots.Length == 0) return null;
            if (_oneShots.Length == 1) { _lastOneShot = _oneShots[0]; return _oneShots[0]; }
            int candidates = 0;
            for (int i = 0; i < _oneShots.Length; i++)
                if (!string.Equals(_oneShots[i], _lastOneShot, System.StringComparison.Ordinal)) candidates++;
            if (candidates == 0) candidates = _oneShots.Length;     // first draw of the scene
            int pick = _rng.NextInt(0, candidates);
            for (int i = 0; i < _oneShots.Length; i++)
            {
                if (candidates != _oneShots.Length && string.Equals(_oneShots[i], _lastOneShot, System.StringComparison.Ordinal)) continue;
                if (pick-- > 0) continue;
                _lastOneShot = _oneShots[i];
                return _oneShots[i];
            }
            return _oneShots[0];
        }

        private void StopTheme(float seconds)
        {
            if (_theme == null) return;
            if (_sink != null) _sink.FadeOutCue(_theme, seconds);
            _theme = null;
        }
    }
}
