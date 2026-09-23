// Bellwrought.Presentation — one ComponentPool<VfxCue> per VfxKind (studio card unity/perf-object-pool-generic via
// Bellwrought.Core.ComponentPool). Spawns are zero-alloc after prewarm; ResetAll releases every live cue (P28).
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class VfxPoolService : MonoBehaviour
    {
        public const float ReducedFlashScale = 0.25f;
        public const float ReducedEffectsScale = 0.4f;

        [SerializeField] private VfxLibrary library;
        [SerializeField] private AccessibilityService accessibility;
        [SerializeField] private Transform parkRoot;

        private readonly ComponentPool<VfxCue>[] _pools = new ComponentPool<VfxCue>[VfxKinds.Count];
        private readonly List<VfxCue> _live = new List<VfxCue>(64);
        private readonly PresentationCueLog _log = new PresentationCueLog(512);
        private bool _initialized;
        private long _spawnFailures;

        public PresentationCueLog Log => _log;
        /// <summary>The bound library. Read-only seam so the floor cue can borrow the shared additive line material (J2).</summary>
        public VfxLibrary Library => library;
        /// <summary>The accessibility profile the pool scales cues with; the floor cue reads the same one (J2).</summary>
        public AccessibilityService Accessibility => accessibility;
        public int TotalLive => _live.Count;
        public long SpawnFailures => _spawnFailures;
        public bool IsInitialized => _initialized;

        private void Awake()
        {
            Initialize(library);
        }

        /// <summary>Builds the pools from a library (idempotent for the same library; tests pass their own).</summary>
        public void Initialize(VfxLibrary lib)
        {
            if (_initialized && ReferenceEquals(lib, library)) return;
            Clear();
            library = lib;
            _initialized = true;
            if (library == null) return;
            if (parkRoot == null)
            {
                GameObject park = new GameObject("VfxPark");
                park.transform.SetParent(transform, false);
                parkRoot = park.transform;
            }
            for (int i = 0; i < library.Count; i++)
            {
                VfxLibraryEntry e = library.Get(i);
                int k = (int)e.kind;
                if (e.prefab == null || k < 0 || k >= _pools.Length || _pools[k] != null) continue;
                _pools[k] = new ComponentPool<VfxCue>(e.prefab, e.prewarm < 0 ? 0 : e.prewarm, e.maxSize < 1 ? 8 : e.maxSize, parkRoot);
            }
        }

        public void Clear()
        {
            ResetAll();
            for (int i = 0; i < _pools.Length; i++)
            {
                if (_pools[i] != null) { _pools[i].Clear(); _pools[i] = null; }
            }
            _initialized = false;
        }

        public bool HasPool(VfxKind kind)
        {
            int k = (int)kind;
            return k >= 0 && k < _pools.Length && _pools[k] != null;
        }

        /// <summary>Rents and plays a cue. Returns null when the kind has no pool or the pool is capped.</summary>
        public VfxCue Spawn(VfxKind kind, Vector3 position, Vector3 facing, float intensity01, long tick)
        {
            int k = (int)kind;
            if (k < 0 || k >= _pools.Length || _pools[k] == null) { _spawnFailures++; return null; }
            VfxCue cue = _pools[k].Rent(position, Quaternion.identity);
            if (cue == null) { _spawnFailures++; return null; }
            AccessibilitySettings s = accessibility != null ? accessibility.Current : null;
            float flash = s != null && s.reducedFlash ? ReducedFlashScale : 1f;
            float count = s != null && s.reducedEffects ? ReducedEffectsScale : 1f;
            cue.Play(position, facing, intensity01, flash, count);
            _live.Add(cue);
            _log.Add(tick, CueStamp.KindVfx, VfxKinds.Name(kind), position);
            return cue;
        }

        private void Update()
        {
            // Unity time by contract: effects continue through hit-stop and freeze on pause (timeScale 0).
            Step(Time.deltaTime);
        }

        public void Step(float deltaSeconds)
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                VfxCue cue = _live[i];
                if (cue == null) { _live.RemoveAt(i); continue; }
                if (cue.Advance(deltaSeconds)) Release(i);
            }
        }

        private void Release(int liveIndex)
        {
            VfxCue cue = _live[liveIndex];
            _live.RemoveAt(liveIndex);
            if (cue == null) return;
            ComponentPool<VfxCue> pool = _pools[(int)cue.Kind];
            if (pool != null) pool.Release(cue);
        }

        /// <summary>Releases every live cue (retry / scenario reset).</summary>
        public void ResetAll()
        {
            for (int i = _live.Count - 1; i >= 0; i--) Release(i);
        }

        public int LiveCount(VfxKind kind) { ComponentPool<VfxCue> p = PoolOf(kind); return p != null ? p.LiveCount : 0; }
        public int FreeCount(VfxKind kind) { ComponentPool<VfxCue> p = PoolOf(kind); return p != null ? p.FreeCount : 0; }
        public int CreatedCount(VfxKind kind) { ComponentPool<VfxCue> p = PoolOf(kind); return p != null ? p.CreatedCount : 0; }

        private ComponentPool<VfxCue> PoolOf(VfxKind kind)
        {
            int k = (int)kind;
            return k >= 0 && k < _pools.Length ? _pools[k] : null;
        }

        public void Bind(VfxLibrary lib, AccessibilityService service)
        {
            library = lib;
            accessibility = service;
        }
    }
}
