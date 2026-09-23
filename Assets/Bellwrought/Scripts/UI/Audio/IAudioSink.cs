// Bellwrought.Presentation — the slice of AudioRouter that a director needs, so a director can be tested without a scene.
//
// AudioRouter is a MonoBehaviour and every AudioSource it owns is a real GameObject, which makes it a PlayMode-only
// object. AmbienceDirector is pure scheduling logic — when the bed starts, when the theme enters, when the one-shots
// fire — and that logic is exactly the part worth pinning in EditMode. Hence this interface: AudioRouter implements
// it, tests implement a recording stub, and the director never sees Unity.
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>Everything a presentation director may ask of the mixer. Implemented by <see cref="AudioRouter"/>.</summary>
    public interface IAudioSink
    {
        /// <summary>One-shot at a world position; false when the cue is unknown, voice-limited or on cooldown.</summary>
        bool Play(string cueId, Vector3 worldPos, float intensity01, long tick);

        /// <summary>One-shot with no panning (UI, or anything that belongs to the whole room).</summary>
        bool PlayUi(string cueId, long tick);

        /// <summary>Starts a looping cue, fading in over real seconds; 0 = a hard threshold entry.</summary>
        bool PlayLoop(string cueId, float fadeInSeconds, long tick);

        /// <summary>Fades a looping cue out over real seconds and then stops it; 0 = immediate.</summary>
        void FadeOutCue(string cueId, float seconds);

        /// <summary>True when the cue has a live voice that is not already fading out.</summary>
        bool IsCuePlaying(string cueId);

        /// <summary>Sidechain-style duck of a whole bus (spec: sparingly; ≤ 4 dB).</summary>
        void Duck(AudioBus bus, float db, float seconds);
    }
}
