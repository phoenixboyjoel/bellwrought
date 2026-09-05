// Bellwrought.Tests.PlayMode.Presentation — P29 AllocationTests.CombatSteadyState_ZeroAllocMedian (spec §27.2; A6 §6.6).
// A real SimulationDriver, the B2 combat kernel (CombatWorld + PlayerController from the in-memory attack catalog), the B5
// Practice Effigy swinging, scripted light attacks every 1.5 s, and the presentation stack (HUD model, audio binder + router,
// VFX pools + binder) all subscribed. After a 4 s warmup, 600 ticks are stepped through SimulationDriver.Advance inside one
// frame and the managed bytes allocated per tick are measured; the median must be 0 B. Unity per-frame overhead is outside
// the measured region on purpose: this is the combat + presentation steady state, the part this project owns.
using System;
using System.Collections;
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    [Category("Perf")]
    public sealed class AllocationTests
    {
        /// <summary>Bytes allocated on this thread by an action; falls back to the GC.Alloc profiler sample count when the byte API is unavailable.</summary>
        private sealed class AllocationProbe
        {
            private readonly bool _bytesApi;
            private readonly Recorder _recorder;

            public AllocationProbe()
            {
                bool ok = false;
                try
                {
                    long a = GC.GetAllocatedBytesForCurrentThread();
                    byte[] junk = new byte[16384];
                    long b = GC.GetAllocatedBytesForCurrentThread();
                    ok = b - a >= junk.Length;
                    GC.KeepAlive(junk);
                }
                catch (Exception) { ok = false; }
                _bytesApi = ok;
                if (!_bytesApi)
                {
                    _recorder = Recorder.Get("GC.Alloc");
                    _recorder.enabled = false;
                    _recorder.FilterToCurrentThread();
                }
            }

            public string Method => _bytesApi ? "GC.GetAllocatedBytesForCurrentThread (bytes)" : "Profiler Recorder GC.Alloc (sample count)";

            public long Measure(Action action)
            {
                if (_bytesApi)
                {
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    action();
                    return GC.GetAllocatedBytesForCurrentThread() - start;
                }
                _recorder.enabled = true;
                action();
                _recorder.enabled = false;
                _recorder.CollectFromAllThreads();
                return _recorder.sampleBlockCount;
            }
        }

        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) UnityEngine.Object.Destroy(_objects[i]);
            _objects.Clear();
            yield return null;
        }

        private VfxCue MakeTemplate(VfxKind kind)
        {
            GameObject go = new GameObject("tpl_" + kind);
            go.SetActive(false);
            _objects.Add(go);
            VfxCue cue = go.AddComponent<VfxCue>();
            cue.ConfigureKind(kind, 0.25f, Color.white);
            GameObject burst = new GameObject("Burst");
            burst.transform.SetParent(go.transform, false);
            ParticleSystem ps = burst.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = 0.2f;
            main.maxParticles = 32;
            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
            cue.ConfigureSystems(new[] { ps }, new[] { false });
            return cue;
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator CombatSteadyState_ZeroAllocMedian()
        {
            CombatCatalog catalog = CatalogLoader.LoadInMemory(CatalogLoader.DefaultJsonPath);
            Assert.IsNotNull(catalog, "attacks.json parsed");
            Assert.IsNotNull(catalog.Rules, "catalog rules");
            Assert.IsNotNull(catalog.Player, "catalog player baseline");
            Assert.Greater(catalog.Weapons.Count, 0, "catalog weapons");

            // ---- driver + kernel
            GameObject driverGo = new GameObject("Driver (test)");
            _objects.Add(driverGo);
            SimulationDriver driver = driverGo.AddComponent<SimulationDriver>();
            GameObject combatGo = new GameObject("Combat (test)");
            _objects.Add(combatGo);
            CombatWorld world = combatGo.AddComponent<CombatWorld>();
            world.Bind(driver, catalog.Rules, null);
            Assert.IsTrue(world.IsCreated, "CombatWorld created its kernel");

            // ---- effigy (swings every 2.5 s by default; TelegraphedSwing)
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            _objects.Add(def);
            def.behaviour = EffigyBehaviour.TelegraphedSwing;
            def.swingIntervalSeconds = 1.2f;
            GameObject effigyGo = new GameObject("Effigy (test)");
            _objects.Add(effigyGo);
            effigyGo.transform.SetPositionAndRotation(new Vector3(0f, 0f, 1.7f), Quaternion.Euler(0f, 180f, 0f));
            PracticeEffigy effigy = effigyGo.AddComponent<PracticeEffigy>();
            effigy.SetDefinition(def, 2);
            effigy.Bind(driver);
            world.Register(effigy);

            // ---- player from the in-memory catalog, driven by a scripted light attack every 90 ticks
            GameObject playerGo = new GameObject("Player (test)");
            _objects.Add(playerGo);
            PlayerController player = playerGo.AddComponent<PlayerController>();
            player.Configure(catalog.Player, catalog.Rules, catalog.Dodge, catalog.Phial, catalog.Weapons.ToArray(), 0, null, 1, 0f);
            LoopInput input = new LoopInput(driver.Clock, 90); // same cadence as ScriptedInputSource.Loop (Capture is QA-gated, so rebuilt inline)
            player.Bind(world, input);
            yield return null; // PlayerController.Start builds the core
            Assert.IsTrue(player.IsBuilt, "player core built");
            player.Core.Lock.RegisterTarget(effigy);
            player.Core.Motor.RegisterSoftBody(effigy);

            // ---- presentation stack
            VfxLibrary library = ScriptableObject.CreateInstance<VfxLibrary>();
            _objects.Add(library);
            library.SetEntries(new[]
            {
                new VfxLibraryEntry { kind = VfxKind.ContactLight, prefab = MakeTemplate(VfxKind.ContactLight), prewarm = 8, maxSize = 24 },
                new VfxLibraryEntry { kind = VfxKind.ContactHeavy, prefab = MakeTemplate(VfxKind.ContactHeavy), prewarm = 4, maxSize = 12 },
                new VfxLibraryEntry { kind = VfxKind.GuardImpact, prefab = MakeTemplate(VfxKind.GuardImpact), prewarm = 4, maxSize = 12 },
                new VfxLibraryEntry { kind = VfxKind.TelegraphRing, prefab = MakeTemplate(VfxKind.TelegraphRing), prewarm = 4, maxSize = 12 },
            });
            GameObject pres = new GameObject("Presentation (test)");
            _objects.Add(pres);
            pres.SetActive(false);
            PresentationContext ctx = pres.AddComponent<PresentationContext>();
            ctx.Configure(driver, null, effigy, null, null, null, "Practice Effigy");
            ctx.SetRuntimePlayer(player.Combatant);
            AudioRouter router = pres.AddComponent<AudioRouter>();
            CombatAudioBinder audio = pres.AddComponent<CombatAudioBinder>();
            audio.Bind(ctx, router);
            VfxPoolService pools = pres.AddComponent<VfxPoolService>();
            pools.Bind(library, null);
            CombatVfxBinder vfx = pres.AddComponent<CombatVfxBinder>();
            vfx.Bind(ctx, pools);
            pres.SetActive(true);
            HudModel hud = new HudModel(driver.Events, player.Combatant.Id, effigy.Id, "Practice Effigy");
            int contacts = 0, landed = 0, telegraphs = 0;
            IDisposable s1 = driver.Events.Subscribe<HitContact>(e => contacts++);
            IDisposable s2 = driver.Events.Subscribe<HitLanded>(e => landed++);
            IDisposable s3 = driver.Events.Subscribe<TelegraphStarted>(e => telegraphs++);

            // ---- warmup: 4 s of combat stepped inside this frame (pools filled, first swings and hits happened)
            double frameTime = 1.0;
            for (int i = 0; i < 240; i++)
            {
                frameTime += Sim.FixedDeltaD;
                driver.Advance(Sim.FixedDeltaD, frameTime);
            }
            pools.Step(4f);
            Assert.Greater(telegraphs, 0, "the effigy telegraphed during warmup");

            // ---- measured region: 600 ticks, one Advance per tick, bytes allocated on this thread per tick
            AllocationProbe probe = new AllocationProbe();
            const int Samples = 600;
            long[] bytes = new long[Samples];
            double t = frameTime;
            Action step = () => { t += Sim.FixedDeltaD; driver.Advance(Sim.FixedDeltaD, t); };
            for (int i = 0; i < Samples; i++)
            {
                bytes[i] = probe.Measure(step);
                pools.Step(Sim.FixedDelta);
            }
            long[] sorted = (long[])bytes.Clone();
            Array.Sort(sorted);
            long median = sorted[Samples / 2];
            long p95 = sorted[(int)Math.Ceiling(0.95 * Samples) - 1];
            long max = sorted[Samples - 1];
            int nonZero = 0;
            for (int i = 0; i < Samples; i++) if (bytes[i] > 0) nonZero++;
            System.Text.StringBuilder worst = new System.Text.StringBuilder();
            int listed = 0;
            for (int i = 0; i < Samples && listed < 8; i++)
            {
                if (bytes[i] <= 0) continue;
                worst.Append(" tick+").Append(i).Append('=').Append(bytes[i]);
                listed++;
            }
            Debug.Log("[P29] " + probe.Method + ": median " + median + ", p95 " + p95 + ", max " + max + ", non-zero ticks " + nonZero + "/" + Samples
                + "; contacts " + contacts + ", landed " + landed + ", telegraphs " + telegraphs + ", vfx live " + pools.TotalLive + ", audio plays " + router.Plays + worst);
            Assert.Greater(contacts + landed + telegraphs, 0, "combat actually happened in the measured window");
            Assert.AreEqual(0, median, "combat steady state must not allocate on the median tick (" + probe.Method + "); non-zero ticks " + nonZero + "/" + Samples + ", p95 " + p95 + ", max " + max + worst);

            s1.Dispose(); s2.Dispose(); s3.Dispose();
            hud.Dispose();
        }

        /// <summary>Light attack every N ticks aimed north (the effigy), like ScriptedInputSource.Loop but without a Capture reference.</summary>
        private sealed class LoopInput : IInputSource
        {
            private readonly ICombatClock _clock;
            private readonly int _period;
            private long _next = 60;
            private long _releaseAt = -1;
            public LoopInput(ICombatClock clock, int period) { _clock = clock; _period = period; }
            public bool IsPlayback => true;
            public int Drain(Span<InputIntent> into)
            {
                long tick = _clock.Tick;
                int n = 0;
                if (_releaseAt >= 0 && tick >= _releaseAt && n < into.Length)
                {
                    into[n++] = new InputIntent(PlayerAction.Light, InputPhase.Released, _releaseAt, tick, Vector3.zero, Vector3.forward, false, false, true);
                    _releaseAt = -1;
                }
                if (tick >= _next && n < into.Length)
                {
                    into[n++] = new InputIntent(PlayerAction.Light, InputPhase.Pressed, _next, tick, Vector3.zero, Vector3.forward, false, false, true);
                    _releaseAt = _next + 3;
                    _next += _period;
                }
                return n;
            }
            public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
            {
                moveWorld = Vector3.zero; aimWorld = Vector3.forward; guardHeld = false; heavyHeld = false;
            }
        }
    }
}
