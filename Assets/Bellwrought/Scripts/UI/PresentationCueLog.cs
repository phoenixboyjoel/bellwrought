// Bellwrought.Presentation — ring buffer of presentation cue stamps (audio/VFX) so QA (Bellwrought.Capture) can compare
// cue ticks with contact ticks (A6 §2.4 AUDIO_DRIFT / VFX_DRIFT) without the presentation layer knowing about capture.
using UnityEngine;

namespace Bellwrought.Presentation
{
    public readonly struct CueStamp
    {
        public const byte KindAudio = 0;
        public const byte KindVfx = 1;

        public readonly long Tick;
        public readonly byte Kind;
        /// <summary>Cue id (audio) or VfxKind name (VFX). Always a pre-existing string reference; never built per event.</summary>
        public readonly string CueId;
        public readonly Vector3 Position;

        public CueStamp(long tick, byte kind, string cueId, Vector3 position)
        {
            Tick = tick; Kind = kind; CueId = cueId; Position = position;
        }
    }

    /// <summary>Fixed-capacity ring; adding never allocates after construction.</summary>
    public sealed class PresentationCueLog
    {
        private readonly CueStamp[] _ring;
        private int _count;
        private int _head; // index of the oldest entry

        public PresentationCueLog(int capacity = 512)
        {
            _ring = new CueStamp[capacity < 8 ? 8 : capacity];
        }

        public int Capacity => _ring.Length;
        public int Count => _count;
        public long TotalAdded { get; private set; }

        public void Add(long tick, byte kind, string cueId, Vector3 position)
        {
            int index = (_head + _count) % _ring.Length;
            if (_count == _ring.Length)
            {
                index = _head;
                _head = (_head + 1) % _ring.Length;
            }
            else
            {
                _count++;
            }
            _ring[index] = new CueStamp(tick, kind, cueId, position);
            TotalAdded++;
        }

        /// <summary>Oldest first: 0 .. Count-1.</summary>
        public CueStamp Get(int i)
        {
            return _ring[(_head + i) % _ring.Length];
        }

        /// <summary>Copies stamps with fromTick ≤ Tick ≤ toTick into <paramref name="into"/>; returns the count written.</summary>
        public int CopyRange(long fromTick, long toTick, CueStamp[] into)
        {
            int written = 0;
            for (int i = 0; i < _count && written < into.Length; i++)
            {
                CueStamp s = Get(i);
                if (s.Tick < fromTick || s.Tick > toTick) continue;
                into[written++] = s;
            }
            return written;
        }

        public void Clear()
        {
            _count = 0;
            _head = 0;
        }
    }
}
