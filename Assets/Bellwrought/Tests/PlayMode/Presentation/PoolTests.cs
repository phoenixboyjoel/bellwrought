// Bellwrought.Tests.PlayMode.Presentation — P28 PoolTests.PoolsReset (PM_Pools_ResetOnRetry): pooled VFX cues spawn without
// creating beyond the cap, ResetAll returns every live cue to its pool fully reset (no particles, ring cleared, parked
// inactive), re-spawning reuses instances, and finished cues auto-release. Prefabs are built in the test (VfxCue + a burst
// ParticleSystem + a ring LineRenderer), the same shape VfxPrefabGenerator emits.
using System.Collections;
using System.Collections.Generic;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class PoolTests
    {
        private readonly List<Object> _objects = new List<Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) Object.Destroy(_objects[i]);
            _objects.Clear();
            yield return null;
        }

        private VfxCue MakeTemplate(VfxKind kind, float lifetime, bool ring)
        {
            GameObject go = new GameObject("tpl_" + kind);
            go.SetActive(false);
            _objects.Add(go);
            VfxCue cue = go.AddComponent<VfxCue>();
            cue.ConfigureKind(kind, lifetime, Color.white);
            GameObject burst = new GameObject("Burst");
            burst.transform.SetParent(go.transform, false);
            ParticleSystem ps = burst.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.05f;      // short so lifetime-driven release is testable within a few frames (particles simulate on rendered frames)
            main.startLifetime = 0.05f;
            main.startSpeed = 1f;
            main.maxParticles = 32;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
            cue.ConfigureSystems(new[] { ps }, new[] { false });
            if (ring)
            {
                GameObject ringGo = new GameObject("Ring");
                ringGo.transform.SetParent(go.transform, false);
                LineRenderer line = ringGo.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                cue.ConfigureRing(line, 0.5f, 1.0f, 24, 0);
            }
            return cue;
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator PoolsReset()
        {
            VfxCue contact = MakeTemplate(VfxKind.ContactLight, 0.3f, false);
            VfxCue ringCue = MakeTemplate(VfxKind.PerfectGuardRing, 0.25f, true);
            VfxLibrary library = ScriptableObject.CreateInstance<VfxLibrary>();
            _objects.Add(library);
            library.SetEntries(new[]
            {
                new VfxLibraryEntry { kind = VfxKind.ContactLight, prefab = contact, prewarm = 4, maxSize = 8 },
                new VfxLibraryEntry { kind = VfxKind.PerfectGuardRing, prefab = ringCue, prewarm = 2, maxSize = 4 },
            });

            GameObject poolsGo = new GameObject("Pools (test)");
            _objects.Add(poolsGo);
            poolsGo.SetActive(false);
            VfxPoolService pools = poolsGo.AddComponent<VfxPoolService>();
            pools.Bind(library, null);
            poolsGo.SetActive(true); // Awake → Initialize(library) → prewarm
            Assert.IsTrue(pools.IsInitialized);
            Assert.IsTrue(pools.HasPool(VfxKind.ContactLight));
            Assert.IsFalse(pools.HasPool(VfxKind.BreakBurst), "kinds without a prefab have no pool");
            Assert.AreEqual(4, pools.CreatedCount(VfxKind.ContactLight));
            Assert.AreEqual(4, pools.FreeCount(VfxKind.ContactLight));
            Assert.AreEqual(0, pools.LiveCount(VfxKind.ContactLight));
            Assert.AreEqual(0, pools.TotalLive);

            // ---- spawn beyond prewarm, up to the cap
            List<VfxCue> live = new List<VfxCue>();
            for (int i = 0; i < 6; i++) live.Add(pools.Spawn(VfxKind.ContactLight, new Vector3(i, 0.1f, 0f), Vector3.up, 1f, 100 + i));
            for (int i = 0; i < 3; i++) live.Add(pools.Spawn(VfxKind.PerfectGuardRing, new Vector3(0f, 0.1f, i), Vector3.up, 1f, 200 + i));
            for (int i = 0; i < live.Count; i++) Assert.IsNotNull(live[i], "spawn " + i + " succeeded");
            Assert.AreEqual(9, pools.TotalLive);
            Assert.AreEqual(6, pools.LiveCount(VfxKind.ContactLight));
            Assert.AreEqual(6, pools.CreatedCount(VfxKind.ContactLight), "grew from 4 to 6, not beyond");
            Assert.AreEqual(0, pools.FreeCount(VfxKind.ContactLight));
            Assert.AreEqual(3, pools.LiveCount(VfxKind.PerfectGuardRing));
            Assert.AreEqual(9, pools.Log.TotalAdded, "every spawn stamps the cue log");
            Assert.IsTrue(live[6].HasRing);
            Assert.IsTrue(live[0].IsPlaying);
            Assert.IsTrue(live[0].gameObject.activeInHierarchy);
            Assert.AreEqual(VfxKind.ContactLight, live[0].Kind);

            // cap: 8 max for ContactLight → two more succeed, the ninth is refused
            Assert.IsNotNull(pools.Spawn(VfxKind.ContactLight, Vector3.zero, Vector3.up, 1f, 300));
            Assert.IsNotNull(pools.Spawn(VfxKind.ContactLight, Vector3.zero, Vector3.up, 1f, 301));
            long failuresBefore = pools.SpawnFailures;
            Assert.IsNull(pools.Spawn(VfxKind.ContactLight, Vector3.zero, Vector3.up, 1f, 302), "hard cap refuses");
            Assert.AreEqual(failuresBefore + 1, pools.SpawnFailures);
            Assert.AreEqual(8, pools.CreatedCount(VfxKind.ContactLight));
            Assert.IsNull(pools.Spawn(VfxKind.BreakBurst, Vector3.zero, Vector3.up, 1f, 303), "no pool → null");

            yield return null; // let the particle systems emit their burst
            bool anyParticles = false;
            for (int i = 0; i < live.Count; i++) anyParticles |= live[i].ParticleCount() > 0;
            Assert.IsTrue(anyParticles, "at least one burst emitted particles before the reset");

            // ---- retry / scenario reset: everything returns to its pool fully reset
            pools.ResetAll();
            Assert.AreEqual(0, pools.TotalLive);
            Assert.AreEqual(8, pools.FreeCount(VfxKind.ContactLight));
            Assert.AreEqual(8, pools.CreatedCount(VfxKind.ContactLight), "no instance destroyed");
            Assert.AreEqual(3, pools.FreeCount(VfxKind.PerfectGuardRing), "2 prewarmed + 1 created on demand; pools never pre-create up to the cap");
            for (int i = 0; i < live.Count; i++)
            {
                Assert.IsFalse(live[i].IsPlaying, "cue " + i + " stopped");
                Assert.AreEqual(0f, live[i].Age);
                Assert.AreEqual(0, live[i].ParticleCount(), "cue " + i + " has no particles after reset");
                Assert.IsFalse(live[i].AnyParticlesAlive());
                Assert.IsFalse(live[i].gameObject.activeInHierarchy, "cue " + i + " parked inactive");
            }
            LineRenderer parkedRing = live[6].GetComponentInChildren<LineRenderer>(true);
            Assert.AreEqual(0, parkedRing.positionCount, "ring cleared on release");

            // ---- respawn reuses parked instances (no growth) and stale data is gone
            VfxCue again = pools.Spawn(VfxKind.ContactLight, new Vector3(5f, 0.1f, 5f), Vector3.up, 0.5f, 400);
            Assert.IsNotNull(again);
            Assert.AreEqual(8, pools.CreatedCount(VfxKind.ContactLight), "reuse, no new instance");
            Assert.IsTrue(again.IsPlaying);
            Assert.AreEqual(0f, again.Age);
            Assert.AreEqual(new Vector3(5f, 0.1f, 5f), again.transform.position);
            VfxCue ringAgain = pools.Spawn(VfxKind.PerfectGuardRing, Vector3.zero, Vector3.up, 1f, 401);
            Assert.Greater(ringAgain.GetComponentInChildren<LineRenderer>(true).positionCount, 0, "ring rebuilt on play");

            // ---- finished cues auto-release through Step
            for (int i = 0; i < 4000 && pools.TotalLive > 0; i++) { pools.Step(0.1f); yield return null; } // particles advance on rendered frames (batchmode frames are ~1 ms)
            Assert.AreEqual(0, pools.TotalLive, "cues past their lifetime are released by Step");
            Assert.AreEqual(8, pools.FreeCount(VfxKind.ContactLight));
            Assert.AreEqual(3, pools.FreeCount(VfxKind.PerfectGuardRing), "2 prewarmed + 1 created on demand; pools never pre-create up to the cap");

            // ---- Clear tears the pools down; Initialize rebuilds them
            pools.Clear();
            Assert.IsFalse(pools.IsInitialized);
            Assert.IsFalse(pools.HasPool(VfxKind.ContactLight));
            pools.Initialize(library);
            Assert.IsTrue(pools.HasPool(VfxKind.ContactLight));
            Assert.AreEqual(4, pools.CreatedCount(VfxKind.ContactLight), "prewarm again from scratch");
            yield return null;
        }
    }
}
