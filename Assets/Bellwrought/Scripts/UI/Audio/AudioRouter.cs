// Bellwrought.Presentation — code-authored bus routing (spec §24.2 groups + snapshots; A5 §6.2 starting values).
// Decision (recorded in the B6 report): Unity's AudioMixer asset has no public creation API, so buses and snapshots are
// implemented here: pooled AudioSources per bus, per-bus gain = snapshot + user volume + duck, snapshot blends over real
// time (audio tails and mix moves continue through hit-stop by contract; Time.timeScale = 0 during pause still freezes
// sources), a 400 Hz low-pass on Music/Ambience voices in the Pause snapshot, voice limits, cooldowns, and authored
// pitch/gain jitter drawn from a tick-seeded XorShift128 so replays hear the same variants.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class AudioRouter : MonoBehaviour, IAudioSink
    {
        private sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter LowPass;
            public AudioBus Bus;
            public int CueIndex = -1;
            public long StartedTick;
            public float BaseGainDb;
            public bool Loop;
            /// <summary>Per-voice fade in dB on top of everything else; 0 = the voice's own level, -80 = silent.</summary>
            public float FadeDb;
            public float FadeTargetDb;
            public float FadeRateDbPerSecond;
            public bool StopAtSilence;
        }

        [SerializeField] private AudioCueLibrary library;
        [SerializeField] private Transform listener;
        [SerializeField] private AudioSnapshotId initialSnapshot = AudioSnapshotId.Combat;
        [SerializeField] private bool monoMix;
        [SerializeField, Tooltip("Pooled voices per bus in AudioBus order (Master, Music, Ambience, Player, Boss, Weapons, Impacts, Telegraphs, UI).")]
        private int[] voicesPerBus = { 0, 2, 2, 4, 6, 6, 8, 4, 4 };

        private readonly AudioSnapshotTable _table = new AudioSnapshotTable();
        private readonly float[] _busDb = new float[AudioBuses.Count];
        private readonly float[] _busTargetDb = new float[AudioBuses.Count];
        private readonly float[] _userDb = new float[AudioBuses.Count];
        private readonly float[] _duckDb = new float[AudioBuses.Count];
        private readonly float[] _duckRemaining = new float[AudioBuses.Count];
        private Voice[] _voices = new Voice[0];
        private int[] _busVoiceStart = new int[AudioBuses.Count + 1];
        private long[] _lastPlayTick = new long[0];
        private XorShift128 _rng = new XorShift128(1u);
        private AudioSnapshotId _snapshot;
        private float _transitionSeconds = 0.4f;
        private float _lowPassHz = AudioSnapshotTable.NoLowPassHz;
        private float _lowPassTargetHz = AudioSnapshotTable.NoLowPassHz;
        private bool _gainsDirty = true;
        private bool _initialized;
        private long _plays;
        private long _refusedByLimit;
        private long _unknownCues;
        private int _fadingVoices;

        public AudioSnapshotId Snapshot => _snapshot;
        public bool Mono => monoMix;
        public AudioCueLibrary Library => library;
        public long Plays => _plays;
        public long RefusedByLimit => _refusedByLimit;
        public long UnknownCues => _unknownCues;
        public int TotalVoices => _voices.Length;
        public AudioSnapshotTable Table => _table;

        private void Awake()
        {
            Initialize();
        }

        /// <summary>Idempotent; tests call it directly after AddComponent.</summary>
        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            int total = 0;
            for (int b = 0; b < AudioBuses.Count; b++)
            {
                _busVoiceStart[b] = total;
                total += b < voicesPerBus.Length && voicesPerBus[b] > 0 ? voicesPerBus[b] : 0;
            }
            _busVoiceStart[AudioBuses.Count] = total;
            _voices = new Voice[total];
            for (int b = 0; b < AudioBuses.Count; b++)
            {
                for (int v = _busVoiceStart[b]; v < _busVoiceStart[b + 1]; v++)
                {
                    GameObject go = new GameObject("voice_" + ((AudioBus)b) + "_" + (v - _busVoiceStart[b]));
                    go.SetActive(false); // AddComponent on an active object would Awake with playOnAwake=true and leave the voice 'playing'
                    go.transform.SetParent(transform, false);
                    AudioSource src = go.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    src.spatialBlend = 0f; // 2.5D: panning is computed from the camera, never 3D attenuation
                    src.dopplerLevel = 0f;
                    src.rolloffMode = AudioRolloffMode.Linear;
                    Voice voice = new Voice { Source = src, Bus = (AudioBus)b };
                    if (b == (int)AudioBus.Music || b == (int)AudioBus.Ambience)
                    {
                        voice.LowPass = go.AddComponent<AudioLowPassFilter>();
                        voice.LowPass.cutoffFrequency = AudioSnapshotTable.NoLowPassHz;
                        voice.LowPass.enabled = false;
                    }
                    go.SetActive(true);
                    _voices[v] = voice;
                }
            }
            _lastPlayTick = new long[library != null ? library.Count : 0];
            for (int i = 0; i < _lastPlayTick.Length; i++) _lastPlayTick[i] = long.MinValue;
            _snapshot = initialSnapshot;
            for (int b = 0; b < AudioBuses.Count; b++)
            {
                _busDb[b] = _table.Db(_snapshot, (AudioBus)b);
                _busTargetDb[b] = _busDb[b];
                _userDb[b] = 0f;
                _duckDb[b] = 0f;
            }
            _lowPassHz = _lowPassTargetHz = _table.LowPassHz(_snapshot);
            _gainsDirty = true;
        }

        public void SetLibrary(AudioCueLibrary value)
        {
            library = value;
            _lastPlayTick = new long[library != null ? library.Count : 0];
            for (int i = 0; i < _lastPlayTick.Length; i++) _lastPlayTick[i] = long.MinValue;
        }

        public void SetListener(Transform value) { listener = value; }

        // ---------------------------------------------------------------- snapshots and settings

        public void TransitionTo(AudioSnapshotId snapshot)
        {
            TransitionTo(snapshot, _table.TransitionSeconds(snapshot));
        }

        public void TransitionTo(AudioSnapshotId snapshot, float seconds)
        {
            Initialize();
            _snapshot = snapshot;
            _transitionSeconds = seconds < 0f ? 0f : seconds;
            for (int b = 0; b < AudioBuses.Count; b++) _busTargetDb[b] = _table.Db(snapshot, (AudioBus)b);
            _lowPassTargetHz = _table.LowPassHz(snapshot);
            if (_transitionSeconds <= 0f) SnapToTargets();
        }

        /// <summary>Jump without a fade (scene load, tests).</summary>
        public void SnapToTargets()
        {
            for (int b = 0; b < AudioBuses.Count; b++) _busDb[b] = _busTargetDb[b];
            _lowPassHz = _lowPassTargetHz;
            _gainsDirty = true;
            ApplyGains();
        }

        public void SetUserVolume(AudioBus bus, float slider01)
        {
            Initialize();
            _userDb[(int)bus] = AudioMixMath.SliderToDb(slider01);
            _gainsDirty = true;
        }

        public void SetMono(bool mono)
        {
            monoMix = mono;
            _gainsDirty = true;
        }

        /// <summary>Sidechain-style duck: lowers <paramref name="bus"/> by <paramref name="db"/> for <paramref name="seconds"/> (spec: sparingly; ≤ 4 dB).</summary>
        public void Duck(AudioBus bus, float db, float seconds)
        {
            Initialize();
            int b = (int)bus;
            float amount = db > 0f ? -db : db;
            if (amount < _duckDb[b]) _duckDb[b] = amount; // deeper duck wins
            if (seconds > _duckRemaining[b]) _duckRemaining[b] = seconds;
            _gainsDirty = true;
        }

        public float BusGainDb(AudioBus bus) => _busDb[(int)bus];
        public float BusTargetDb(AudioBus bus) => _busTargetDb[(int)bus];
        public float LowPassHz => _lowPassHz;

        // ---------------------------------------------------------------- playback

        /// <summary>Plays a cue at a world position. Returns false when the cue is unknown, voice-limited, or on cooldown.</summary>
        public bool Play(string cueId, Vector3 worldPos, float intensity01, long tick)
        {
            return PlayInternal(cueId, worldPos, intensity01, tick, true, 0f) >= 0;
        }

        /// <summary>UI / non-positional cue.</summary>
        public bool PlayUi(string cueId, long tick)
        {
            return PlayInternal(cueId, Vector3.zero, 1f, tick, false, 0f) >= 0;
        }

        /// <summary>
        /// Starts a looping cue (authored `loop: true` in the manifest) and fades it in over <paramref name="fadeInSeconds"/>
        /// of real time. Wave H: the Music and Ambience buses have been mixed into all eight snapshots since Wave B with
        /// nothing to play through them, and part of the reason is that there was no way to start a bed and no way to stop
        /// one. Pass 0 for the threshold entry a boss theme wants (RESEARCH_atmosphere.md 6.3: "Entry is a threshold, not
        /// a fade ... the transition is abrupt by design - the contrast is the effect").
        /// A cue already playing is not restarted; any fade-out on it is cancelled and it is aimed back at full level, so
        /// a redundant call is harmless and a stop-then-start inside one fade does not double the bed.
        /// </summary>
        public bool PlayLoop(string cueId, float fadeInSeconds, long tick)
        {
            Initialize();
            int cueIndex;
            if (library == null || !library.TryGetIndex(cueId, out cueIndex)) { _unknownCues++; return false; }
            for (int v = 0; v < _voices.Length; v++)
            {
                Voice existing = _voices[v];
                if (existing.CueIndex != cueIndex || !existing.Source.isPlaying) continue;
                SetFade(existing, 0f, fadeInSeconds, false);
                return true;
            }
            return PlayInternal(cueId, Vector3.zero, 1f, tick, false, fadeInSeconds) >= 0;
        }

        /// <summary>Fades every voice playing <paramref name="cueId"/> to silence over real seconds, then stops it.</summary>
        public void FadeOutCue(string cueId, float seconds)
        {
            Initialize();
            int cueIndex;
            if (library == null || !library.TryGetIndex(cueId, out cueIndex)) return;
            for (int v = 0; v < _voices.Length; v++)
            {
                Voice voice = _voices[v];
                if (voice.CueIndex != cueIndex || !voice.Source.isPlaying) continue;
                if (seconds <= 0f) { StopVoice(voice); continue; }
                SetFade(voice, AudioBuses.SilentDb, seconds, true);
            }
        }

        /// <summary>True when a voice is playing this cue and is not already on its way out.</summary>
        public bool IsCuePlaying(string cueId)
        {
            Initialize();
            int cueIndex;
            if (library == null || !library.TryGetIndex(cueId, out cueIndex)) return false;
            for (int v = 0; v < _voices.Length; v++)
            {
                Voice voice = _voices[v];
                if (voice.CueIndex == cueIndex && voice.Source.isPlaying && !voice.StopAtSilence) return true;
            }
            return false;
        }

        private void SetFade(Voice voice, float targetDb, float seconds, bool stopAtSilence)
        {
            bool wasFading = voice.FadeRateDbPerSecond > 0f;
            voice.FadeTargetDb = targetDb;
            voice.StopAtSilence = stopAtSilence;
            voice.FadeRateDbPerSecond = seconds <= 0f ? 0f : 80f / seconds;
            if (seconds <= 0f) voice.FadeDb = targetDb;
            if (voice.FadeRateDbPerSecond > 0f && !wasFading) _fadingVoices++;
            else if (voice.FadeRateDbPerSecond <= 0f && wasFading) _fadingVoices--;
            _gainsDirty = true;
        }

        private void StopVoice(Voice voice)
        {
            if (voice.FadeRateDbPerSecond > 0f) _fadingVoices--;
            voice.Source.Stop();
            voice.CueIndex = -1;
            voice.Loop = false;
            voice.StopAtSilence = false;
            voice.FadeDb = 0f;
            voice.FadeTargetDb = 0f;
            voice.FadeRateDbPerSecond = 0f;
        }

        private int PlayInternal(string cueId, Vector3 worldPos, float intensity01, long tick, bool positional, float fadeInSeconds)
        {
            Initialize();
            int cueIndex;
            if (library == null || !library.TryGetIndex(cueId, out cueIndex))
            {
                _unknownCues++;
                return -1;
            }
            AudioCueEntry cue = library.Get(cueIndex);
            if (cue == null || !cue.HasClips) { _unknownCues++; return -1; }
            if (cueIndex < _lastPlayTick.Length && cue.cooldownTicks > 0 && _lastPlayTick[cueIndex] != long.MinValue && tick - _lastPlayTick[cueIndex] < cue.cooldownTicks)
            {
                _refusedByLimit++;
                return -1;
            }
            int bus = (int)cue.bus;
            if (bus == (int)AudioBus.Master) bus = (int)AudioBus.UI;
            int start = _busVoiceStart[bus], end = _busVoiceStart[bus + 1];
            if (end <= start) { _refusedByLimit++; return -1; }

            // Voice limit per cue, then pick a free voice or steal the oldest on the bus.
            int playingThisCue = 0;
            int free = -1;
            int oldest = start;
            long oldestTick = long.MaxValue;
            for (int v = start; v < end; v++)
            {
                Voice voice = _voices[v];
                bool playing = voice.Source.isPlaying;
                if (playing && voice.CueIndex == cueIndex) playingThisCue++;
                if (!playing && free < 0) free = v;
                if (playing && !voice.Loop && voice.StartedTick < oldestTick) { oldestTick = voice.StartedTick; oldest = v; }
            }
            if (cue.maxVoices > 0 && playingThisCue >= cue.maxVoices) { _refusedByLimit++; return -1; }
            int slot = free >= 0 ? free : oldest;
            Voice target = _voices[slot];
            if (target.Loop && free < 0) { _refusedByLimit++; return -1; }

            _rng.Reseed((uint)(tick * 2654435761L) ^ (uint)(cueIndex * 40503 + 17));
            int clipIndex = PickClip(cue);
            AudioClip clip = cue.clips[clipIndex];
            if (clip == null) { _unknownCues++; return -1; }
            if (target.FadeRateDbPerSecond > 0f) _fadingVoices--;   // the slot is being reused: its old fade dies with it
            target.FadeRateDbPerSecond = 0f;
            target.StopAtSilence = false;
            target.FadeDb = 0f;
            target.FadeTargetDb = 0f;

            float jitterGain = (_rng.NextFloat01() * 2f - 1f) * cue.gainJitterDb;
            float jitterPitch = (_rng.NextFloat01() * 2f - 1f) * cue.pitchJitterSemitones;
            float intensityDb = intensity01 <= 0f ? -6f : Mathf.Lerp(-6f, 0f, intensity01 > 1f ? 1f : intensity01);
            target.CueIndex = cueIndex;
            target.StartedTick = tick;
            target.BaseGainDb = cue.gainDb + jitterGain + intensityDb;
            target.Loop = cue.loop;
            AudioSource src = target.Source;
            src.Stop();
            src.clip = clip;
            src.loop = cue.loop;
            src.pitch = AudioMixMath.SemitonesToPitch(jitterPitch);
            src.panStereo = positional && listener != null ? AudioMixMath.PanFor(listener.position, listener.right, worldPos, monoMix) : 0f;
            if (fadeInSeconds > 0f) { SetFade(target, 0f, fadeInSeconds, false); target.FadeDb = AudioBuses.SilentDb; }
            src.volume = VoiceVolume(target);
            src.Play();
            if (cueIndex < _lastPlayTick.Length) _lastPlayTick[cueIndex] = tick;
            _plays++;
            return slot;
        }

        private int PickClip(AudioCueEntry cue)
        {
            int n = cue.clips.Length;
            if (n <= 1) return 0;
            int pick = _rng.NextInt(0, n);
            for (int tries = 0; tries < n && cue.clips[pick] == null; tries++) pick = (pick + 1) % n;
            return pick;
        }

        public void StopAll()
        {
            for (int v = 0; v < _voices.Length; v++) StopVoice(_voices[v]);
            _fadingVoices = 0;
        }

        public int PlayingVoices(AudioBus bus)
        {
            int b = (int)bus;
            int n = 0;
            for (int v = _busVoiceStart[b]; v < _busVoiceStart[b + 1]; v++) if (_voices[v].Source.isPlaying) n++;
            return n;
        }

        public int PlayingVoicesTotal()
        {
            int n = 0;
            for (int v = 0; v < _voices.Length; v++) if (_voices[v].Source.isPlaying) n++;
            return n;
        }

        // ---------------------------------------------------------------- per frame

        private void Update()
        {
            // Real time on purpose: mix moves and tails continue through hit-stop (SHARED_CONTRACTS §2); pause sets
            // Time.timeScale = 0 which freezes AudioSources themselves, so the Pause snapshot lands via unscaled time.
            Step(Time.unscaledDeltaTime);
        }

        /// <summary>Advances snapshot blends and ducks by <paramref name="deltaSeconds"/>; exposed so tests can drive it.</summary>
        public void Step(float deltaSeconds)
        {
            Initialize();
            if (deltaSeconds < 0f) deltaSeconds = 0f;
            float step = AudioMixMath.StepDb(_transitionSeconds, deltaSeconds);
            for (int b = 0; b < AudioBuses.Count; b++)
            {
                float before = _busDb[b];
                _busDb[b] = AudioMixMath.MoveTowardsDb(_busDb[b], _busTargetDb[b], step);
                if (_busDb[b] != before) _gainsDirty = true;
                if (_duckRemaining[b] > 0f)
                {
                    _duckRemaining[b] -= deltaSeconds;
                    if (_duckRemaining[b] <= 0f) { _duckRemaining[b] = 0f; _duckDb[b] = 0f; _gainsDirty = true; }
                }
            }
            if (_lowPassHz != _lowPassTargetHz)
            {
                float t = _transitionSeconds <= 0f ? 1f : Mathf.Clamp01(deltaSeconds / _transitionSeconds);
                _lowPassHz = Mathf.Lerp(_lowPassHz, _lowPassTargetHz, t);
                if (Mathf.Abs(_lowPassHz - _lowPassTargetHz) < 5f) _lowPassHz = _lowPassTargetHz;
                _gainsDirty = true;
            }
            if (_fadingVoices > 0) StepFades(deltaSeconds);
            if (_gainsDirty) ApplyGains();
        }

        private void StepFades(float deltaSeconds)
        {
            for (int v = 0; v < _voices.Length; v++)
            {
                Voice voice = _voices[v];
                if (voice.FadeRateDbPerSecond <= 0f) continue;
                if (!voice.Source.isPlaying) { SetFade(voice, 0f, 0f, false); continue; }
                voice.FadeDb = AudioMixMath.MoveTowardsDb(voice.FadeDb, voice.FadeTargetDb, voice.FadeRateDbPerSecond * deltaSeconds);
                _gainsDirty = true;
                if (voice.FadeDb != voice.FadeTargetDb) continue;
                if (voice.StopAtSilence && voice.FadeTargetDb <= AudioBuses.SilentDb) StopVoice(voice);
                else SetFade(voice, voice.FadeTargetDb, 0f, false);
            }
        }

        private void ApplyGains()
        {
            _gainsDirty = false;
            bool lowPassOn = _lowPassHz < AudioSnapshotTable.NoLowPassHz - 1f;
            for (int v = 0; v < _voices.Length; v++)
            {
                Voice voice = _voices[v];
                if (voice.Source.isPlaying) voice.Source.volume = VoiceVolume(voice);
                if (voice.LowPass != null)
                {
                    if (voice.LowPass.enabled != lowPassOn) voice.LowPass.enabled = lowPassOn;
                    if (lowPassOn) voice.LowPass.cutoffFrequency = _lowPassHz;
                }
            }
        }

        private float VoiceVolume(Voice voice)
        {
            int b = (int)voice.Bus;
            float db = voice.BaseGainDb + voice.FadeDb + _busDb[b] + _userDb[b] + _duckDb[b] + _busDb[(int)AudioBus.Master] + _userDb[(int)AudioBus.Master];
            return AudioMixMath.DbToLinear(db);
        }
    }
}
