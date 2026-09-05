// Bellwrought.Presentation — cue id → clips/bus/bounds (spec §24.3/§24.4: variants, authored pitch/gain bounds, voice limits).
// Generated from Assets/Bellwrought/Audio/Generated/manifest.json by Scripts/UI/Editor/AudioLibraryGenerator.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [Serializable]
    public sealed class AudioCueEntry
    {
        public string id = "";
        public AudioBus bus = AudioBus.Impacts;
        public AudioClip[] clips = new AudioClip[0];
        public float gainDb = 0f;
        public float gainJitterDb = 2f;
        public float pitchJitterSemitones = 1f;
        public int maxVoices = 3;
        /// <summary>Minimum ticks between two plays of this cue (0 = none).</summary>
        public int cooldownTicks = 1;
        public bool loop = false;

        public bool HasClips
        {
            get
            {
                if (clips == null) return false;
                for (int i = 0; i < clips.Length; i++) if (clips[i] != null) return true;
                return false;
            }
        }
    }

    public sealed class AudioCueLibrary : ScriptableObject
    {
        [SerializeField] private AudioCueEntry[] cues = new AudioCueEntry[0];

        private Dictionary<string, int> _index;

        public int Count => cues.Length;
        public AudioCueEntry Get(int i) => cues[i];

        public bool TryGetIndex(string id, out int index)
        {
            if (_index == null) BuildIndex();
            if (id == null) { index = -1; return false; }
            return _index.TryGetValue(id, out index);
        }

        public bool TryGet(string id, out AudioCueEntry entry)
        {
            int i;
            if (TryGetIndex(id, out i)) { entry = cues[i]; return true; }
            entry = null;
            return false;
        }

        public void SetEntries(AudioCueEntry[] entries)
        {
            cues = entries ?? new AudioCueEntry[0];
            _index = null;
        }

        private void BuildIndex()
        {
            _index = new Dictionary<string, int>(cues.Length * 2 + 1, StringComparer.Ordinal);
            for (int i = 0; i < cues.Length; i++)
            {
                if (cues[i] == null || string.IsNullOrEmpty(cues[i].id)) continue;
                _index[cues[i].id] = i; // last wins; duplicates are a generator error reported at generation time
            }
        }
    }
}
