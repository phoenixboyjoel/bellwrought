// pfs: unity/perf-object-pool-generic @ 2026-07-02
// SPDX-FileCopyrightText: 2026 Phoenix Feather Studios
// SPDX-License-Identifier: MIT
// Bellwrought adaptations to the card (only these): namespace Bellwrought.Core; Clear() uses DestroyImmediate
// outside Play mode so EditMode tests can tear pools down without "Destroy may not be called from edit mode".
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>Optional reset contract for pooled prefabs.</summary>
    public interface IPoolable
    {
        void OnRented();
        void OnReleased();
    }

    /// <summary>
    /// Pool of one prefab, typed on <typeparamref name="T"/>. IL2CPP-safe:
    /// no reflection, no Reflection.Emit, no Activator.CreateInstance.
    /// </summary>
    public sealed class ComponentPool<T> where T : Component
    {
        readonly T _prefab;
        readonly Transform _parkRoot;
        readonly int _maxSize;
        readonly Stack<T> _free;
        readonly List<T> _all;

        public int FreeCount => _free.Count;
        public int LiveCount => _all.Count - _free.Count;
        public int CreatedCount => _all.Count;
        public int MaxSize => _maxSize;

        public ComponentPool(T prefab, int prewarm = 0, int maxSize = 512, Transform parkRoot = null)
        {
            if (prefab == null)
            {
                throw new System.ArgumentNullException(nameof(prefab));
            }

            _prefab = prefab;
            _maxSize = Mathf.Max(1, maxSize);
            _parkRoot = parkRoot;
            _free = new Stack<T>(Mathf.Min(prewarm, _maxSize));
            _all = new List<T>(Mathf.Min(prewarm, _maxSize));
            Prewarm(prewarm);
        }

        /// <summary>Instantiate up front. Call during a loading screen.</summary>
        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T instance = Create();
                if (instance == null)
                {
                    return;
                }

                Park(instance);
            }
        }

        /// <summary>Take an instance. Returns null when capped and empty.</summary>
        public T Rent(Vector3 position, Quaternion rotation, Transform parent = null)
        {
            T instance = null;
            while (_free.Count > 0 && instance == null)
            {
                T candidate = _free.Pop();
                // A destroyed Object is a "fake null": == null is true but the
                // managed reference is not. Drop it and take the next one.
                if (candidate != null)
                {
                    instance = candidate;
                }
                else
                {
                    _all.Remove(candidate);
                }
            }

            if (instance == null)
            {
                instance = Create();
                if (instance == null)
                {
                    return null;
                }
            }

            Transform t = instance.transform;
            if (parent != null || t.parent == _parkRoot)
            {
                t.SetParent(parent, false);
            }

            t.SetPositionAndRotation(position, rotation);
            instance.gameObject.SetActive(true);

            if (instance is IPoolable poolable)
            {
                poolable.OnRented();
            }

            return instance;
        }

        /// <summary>Give an instance back. Safe on null and on double release.</summary>
        public void Release(T instance)
        {
            if (instance == null)
            {
                return;
            }

            if (instance is IPoolable poolable)
            {
                poolable.OnReleased();
            }

            Park(instance);
        }

        /// <summary>Destroy every instance this pool owns.</summary>
        public void Clear()
        {
            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i] != null)
                {
                    if (Application.isPlaying)
                    {
                        Object.Destroy(_all[i].gameObject);
                    }
                    else
                    {
                        Object.DestroyImmediate(_all[i].gameObject);
                    }
                }
            }

            _all.Clear();
            _free.Clear();
        }

        T Create()
        {
            if (_all.Count >= _maxSize)
            {
                return null;
            }

            T instance = Object.Instantiate(_prefab, _parkRoot);
            instance.gameObject.SetActive(false);
            _all.Add(instance);
            return instance;
        }

        void Park(T instance)
        {
            if (_free.Contains(instance))
            {
                return;
            }

            GameObject go = instance.gameObject;
            go.SetActive(false);
            instance.transform.SetParent(_parkRoot, false);
            _free.Push(instance);
        }
    }
}
