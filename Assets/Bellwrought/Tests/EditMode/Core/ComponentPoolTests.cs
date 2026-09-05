// Bellwrought.Tests.EditMode — ComponentPool rent/release/prewarm reset (studio card unity/perf-object-pool-generic).
using System.Collections.Generic;
using Bellwrought.Core;
using Bellwrought.Tests.Fixtures;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    public sealed class ComponentPoolTests
    {
        private readonly List<GameObject> _cleanup = new List<GameObject>();
        private PoolProbe _prefab;
        private Transform _park;

        [SetUp]
        public void SetUp()
        {
            GameObject prefabGo = new GameObject("PoolProbePrefab");
            prefabGo.SetActive(false);
            _prefab = prefabGo.AddComponent<PoolProbe>();
            _cleanup.Add(prefabGo);
            GameObject park = new GameObject("PoolPark");
            _park = park.transform;
            _cleanup.Add(park);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _cleanup.Count; i++)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
        }

        private ComponentPool<PoolProbe> NewPool(int prewarm, int max)
        {
            return new ComponentPool<PoolProbe>(_prefab, prewarm, max, _park);
        }

        [Test]
        public void Prewarm_CreatesInactiveParkedInstances()
        {
            ComponentPool<PoolProbe> pool = NewPool(3, 8);
            Assert.AreEqual(3, pool.CreatedCount);
            Assert.AreEqual(3, pool.FreeCount);
            Assert.AreEqual(0, pool.LiveCount);
            Assert.AreEqual(3, _park.childCount, "prewarmed instances are parked under the park root");
            for (int i = 0; i < _park.childCount; i++) Assert.IsFalse(_park.GetChild(i).gameObject.activeSelf);
            pool.Clear();
            Assert.AreEqual(0, pool.CreatedCount);
            Assert.AreEqual(0, _park.childCount);
        }

        [Test]
        public void Rent_ActivatesPositionsAndCallsOnRented_Release_ParksAndCallsOnReleased()
        {
            ComponentPool<PoolProbe> pool = NewPool(1, 8);
            PoolProbe p = pool.Rent(new Vector3(1f, 2f, 3f), Quaternion.identity);
            Assert.IsNotNull(p);
            Assert.IsTrue(p.gameObject.activeSelf);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), p.transform.position);
            Assert.AreEqual(1, p.RentedCount);
            Assert.AreEqual(1, pool.LiveCount);
            Assert.AreEqual(0, pool.FreeCount);

            p.Payload = 42;
            pool.Release(p);
            Assert.AreEqual(1, p.ReleasedCount);
            Assert.IsFalse(p.gameObject.activeSelf);
            Assert.AreSame(_park, p.transform.parent);
            Assert.AreEqual(0, pool.LiveCount);
            Assert.AreEqual(1, pool.FreeCount);

            PoolProbe again = pool.Rent(Vector3.zero, Quaternion.identity);
            Assert.AreSame(p, again, "the parked instance is reused, not re-instantiated");
            Assert.AreEqual(0, again.Payload, "OnRented reset the previous life's state");
            Assert.AreEqual(2, again.RentedCount);
            Assert.AreEqual(1, pool.CreatedCount);
            pool.Clear();
        }

        [Test]
        public void Release_Null_And_DoubleRelease_AreSafe()
        {
            ComponentPool<PoolProbe> pool = NewPool(0, 4);
            pool.Release(null);
            PoolProbe p = pool.Rent(Vector3.zero, Quaternion.identity);
            pool.Release(p);
            pool.Release(p);
            Assert.AreEqual(1, pool.FreeCount, "double release must not push the instance twice");
            Assert.AreEqual(1, pool.CreatedCount);
            pool.Clear();
        }

        [Test]
        public void Rent_RespectsHardCap_ReturnsNullWhenExhausted()
        {
            ComponentPool<PoolProbe> pool = NewPool(0, 2);
            PoolProbe a = pool.Rent(Vector3.zero, Quaternion.identity);
            PoolProbe b = pool.Rent(Vector3.zero, Quaternion.identity);
            PoolProbe c = pool.Rent(Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(a);
            Assert.IsNotNull(b);
            Assert.IsNull(c, "capped pool hands out null instead of growing");
            Assert.AreEqual(2, pool.CreatedCount);
            pool.Release(a);
            Assert.IsNotNull(pool.Rent(Vector3.zero, Quaternion.identity));
            pool.Clear();
        }

        [Test]
        public void Rent_WithParent_ReparentsAndReleaseReturnsToPark()
        {
            ComponentPool<PoolProbe> pool = NewPool(1, 4);
            GameObject holder = new GameObject("Holder");
            _cleanup.Add(holder);
            PoolProbe p = pool.Rent(Vector3.zero, Quaternion.identity, holder.transform);
            Assert.AreSame(holder.transform, p.transform.parent);
            pool.Release(p);
            Assert.AreSame(_park, p.transform.parent);
            pool.Clear();
        }

        [Test]
        public void Rent_SkipsDestroyedInstances()
        {
            ComponentPool<PoolProbe> pool = NewPool(2, 4);
            PoolProbe a = pool.Rent(Vector3.zero, Quaternion.identity);
            pool.Release(a);
            Object.DestroyImmediate(a.gameObject); // simulate an external destroy (scene unload)
            PoolProbe b = pool.Rent(Vector3.zero, Quaternion.identity);
            Assert.IsNotNull(b);
            Assert.IsTrue(b != null && b.gameObject != null, "a fake-null instance is never handed out");
            pool.Clear();
        }

        [Test]
        public void Constructor_NullPrefab_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() => new ComponentPool<PoolProbe>(null, 0, 4, _park));
        }
    }
}
