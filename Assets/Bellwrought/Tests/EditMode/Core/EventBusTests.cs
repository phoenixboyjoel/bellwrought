// Bellwrought.Tests.EditMode — EventBus subscribe/dispose/re-entrancy/HandlerCount (SHARED_CONTRACTS §6; event-bus card).
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    [Category("Contract")]
    public sealed class EventBusTests
    {
        private EventBus _bus;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
        }

        [TearDown]
        public void TearDown()
        {
            _bus.Dispose();
        }

        private static HitStopRequested Stop(long tick, float seconds) => new HitStopRequested(tick, seconds, 1);
        private static ControlLock Lock(long tick) => new ControlLock(tick, ControlLockReason.Pause);

        [Test]
        public void Publish_IsDeferredUntilFlush_AndDeliveredInOrder()
        {
            List<long> ticks = new List<long>();
            using (_bus.Subscribe<HitStopRequested>(e => ticks.Add(e.Tick)))
            {
                _bus.Publish(Stop(1, 0.1f));
                _bus.Publish(Stop(2, 0.1f));
                Assert.AreEqual(0, ticks.Count, "nothing is delivered before Flush");
                Assert.AreEqual(2, _bus.PendingCount);

                _bus.Flush();
                CollectionAssert.AreEqual(new long[] { 1, 2 }, ticks);
                Assert.AreEqual(0, _bus.PendingCount);
                Assert.AreEqual(2, _bus.DispatchedTotal);
            }
        }

        [Test]
        public void Flush_PreservesPublishOrderAcrossEventTypes()
        {
            List<string> log = new List<string>();
            IDisposable a = _bus.Subscribe<HitStopRequested>(e => log.Add("stop" + e.Tick));
            IDisposable b = _bus.Subscribe<ControlLock>(e => log.Add("lock" + e.Tick));
            _bus.Publish(Stop(1, 0.1f));
            _bus.Publish(Lock(2));
            _bus.Publish(Stop(3, 0.1f));
            _bus.Flush();
            CollectionAssert.AreEqual(new[] { "stop1", "lock2", "stop3" }, log);
            a.Dispose();
            b.Dispose();
        }

        [Test]
        public void Dispose_StopsDelivery_AndHandlerCountTracksLeaks()
        {
            int calls = 0;
            Assert.AreEqual(0, _bus.HandlerCount<HitStopRequested>());
            IDisposable sub = _bus.Subscribe<HitStopRequested>(e => calls++);
            IDisposable sub2 = _bus.Subscribe<HitStopRequested>(e => calls++);
            Assert.AreEqual(2, _bus.HandlerCount<HitStopRequested>());
            Assert.AreEqual(2, _bus.TotalHandlerCount);

            _bus.Publish(Stop(1, 0.1f));
            _bus.Flush();
            Assert.AreEqual(2, calls);

            sub.Dispose();
            sub.Dispose(); // double dispose is safe
            Assert.AreEqual(1, _bus.HandlerCount<HitStopRequested>());
            _bus.Publish(Stop(2, 0.1f));
            _bus.Flush();
            Assert.AreEqual(3, calls, "only the live handler ran");

            sub2.Dispose();
            Assert.AreEqual(0, _bus.HandlerCount<HitStopRequested>());
            Assert.AreEqual(0, _bus.TotalHandlerCount);
        }

        [Test]
        public void ReentrantPublish_IsQueuedBehindCurrentEvent_NotRecursed()
        {
            List<string> log = new List<string>();
            int depth = 0, maxDepth = 0;
            IDisposable a = _bus.Subscribe<HitStopRequested>(e =>
            {
                depth++;
                maxDepth = Math.Max(maxDepth, depth);
                log.Add("stop" + e.Tick);
                if (e.Tick == 1) _bus.Publish(Lock(10)); // published while handlers run
                log.Add("stop" + e.Tick + "-end");
                depth--;
            });
            IDisposable b = _bus.Subscribe<ControlLock>(e =>
            {
                depth++;
                maxDepth = Math.Max(maxDepth, depth);
                log.Add("lock" + e.Tick);
                depth--;
            });
            _bus.Publish(Stop(1, 0.1f));
            _bus.Publish(Stop(2, 0.1f));
            _bus.Flush();
            CollectionAssert.AreEqual(new[] { "stop1", "stop1-end", "stop2", "stop2-end", "lock10" }, log);
            Assert.AreEqual(1, maxDepth, "handlers never nest");
            Assert.AreEqual(0, _bus.PendingCount);
            a.Dispose();
            b.Dispose();
        }

        [Test]
        public void NestedFlushFromHandler_IsNoOp()
        {
            int calls = 0;
            IDisposable a = _bus.Subscribe<HitStopRequested>(e =>
            {
                calls++;
                Assert.IsTrue(_bus.IsFlushing);
                _bus.Flush(); // must not re-enter
            });
            _bus.Publish(Stop(1, 0.1f));
            _bus.Publish(Stop(2, 0.1f));
            _bus.Flush();
            Assert.AreEqual(2, calls);
            a.Dispose();
        }

        [Test]
        public void HandlerException_IsIsolated_OthersStillRun_AndFaultIsReported()
        {
            List<string> faults = new List<string>();
            _bus.FaultSink = (type, handler, ex) => faults.Add(type.Name + ":" + ex.Message);
            int good = 0;
            IDisposable bad = _bus.Subscribe<HitStopRequested>(e => throw new InvalidOperationException("boom"));
            IDisposable ok = _bus.Subscribe<HitStopRequested>(e => good++);
            _bus.Publish(Stop(1, 0.1f));
            _bus.Flush();
            Assert.AreEqual(1, good, "the handler after the faulting one still ran");
            Assert.AreEqual(1, _bus.HandlerFaults);
            CollectionAssert.AreEqual(new[] { "HitStopRequested:boom" }, faults);
            bad.Dispose();
            ok.Dispose();
        }

        [Test]
        public void DisposeDuringDispatch_IsSafe_AndSkipsDisposedHandler()
        {
            List<string> log = new List<string>();
            IDisposable self = null;
            IDisposable other = null;
            self = _bus.Subscribe<HitStopRequested>(e => { log.Add("self"); self.Dispose(); other.Dispose(); });
            other = _bus.Subscribe<HitStopRequested>(e => log.Add("other"));
            IDisposable last = _bus.Subscribe<HitStopRequested>(e => log.Add("last"));

            _bus.Publish(Stop(1, 0.1f));
            _bus.Flush();
            CollectionAssert.AreEqual(new[] { "self", "last" }, log, "a handler disposed mid-dispatch is skipped; the rest still run");
            Assert.AreEqual(1, _bus.HandlerCount<HitStopRequested>());

            log.Clear();
            _bus.Publish(Stop(2, 0.1f));
            _bus.Flush();
            CollectionAssert.AreEqual(new[] { "last" }, log);
            last.Dispose();
        }

        [Test]
        public void SubscribeDuringDispatch_WaitsForNextEvent()
        {
            List<string> log = new List<string>();
            IDisposable late = null;
            IDisposable first = _bus.Subscribe<HitStopRequested>(e =>
            {
                log.Add("first" + e.Tick);
                if (late == null) late = _bus.Subscribe<HitStopRequested>(x => log.Add("late" + x.Tick));
            });
            _bus.Publish(Stop(1, 0.1f));
            _bus.Flush();
            CollectionAssert.AreEqual(new[] { "first1" }, log, "snapshot iteration: a handler added mid-dispatch is not invoked for the current event");
            _bus.Publish(Stop(2, 0.1f));
            _bus.Flush();
            CollectionAssert.AreEqual(new[] { "first1", "first2", "late2" }, log);
            first.Dispose();
            late.Dispose();
        }

        [Test]
        public void Reset_DropsHandlersAndPending_AndOldHandlesAreInert()
        {
            int calls = 0;
            IDisposable sub = _bus.Subscribe<HitStopRequested>(e => calls++);
            _bus.Publish(Stop(1, 0.1f));
            _bus.Reset();
            Assert.AreEqual(0, _bus.PendingCount);
            Assert.AreEqual(0, _bus.HandlerCount<HitStopRequested>());
            _bus.Publish(Stop(2, 0.1f));
            _bus.Flush();
            Assert.AreEqual(0, calls);
            sub.Dispose(); // inert, must not throw or corrupt counts
            Assert.AreEqual(0, _bus.HandlerCount<HitStopRequested>());
        }

        [Test]
        public void SeparateBuses_DoNotShareHandlersOrQueues()
        {
            using (EventBus other = new EventBus())
            {
                int mine = 0, theirs = 0;
                IDisposable a = _bus.Subscribe<HitStopRequested>(e => mine++);
                IDisposable b = other.Subscribe<HitStopRequested>(e => theirs++);
                _bus.Publish(Stop(1, 0.1f));
                _bus.Flush();
                other.Flush();
                Assert.AreEqual(1, mine);
                Assert.AreEqual(0, theirs);
                Assert.AreEqual(1, other.HandlerCount<HitStopRequested>());
                a.Dispose();
                b.Dispose();
            }
        }

        [Test]
        public void Subscribe_NullHandler_Throws_AndDisposedBusRefuses()
        {
            Assert.Throws<ArgumentNullException>(() => _bus.Subscribe<HitStopRequested>(null));
            EventBus dead = new EventBus();
            dead.Dispose();
            Assert.Throws<ObjectDisposedException>(() => dead.Subscribe<HitStopRequested>(e => { }));
        }

        [Test]
        public void Publish_CarriesStructPayloadByValue()
        {
            Vector3 seen = Vector3.zero;
            IDisposable a = _bus.Subscribe<CameraImpulseRequested>(e => seen = e.Direction);
            _bus.Publish(new CameraImpulseRequested(4, 0.2f, new Vector3(1f, 2f, 3f), 0));
            _bus.Flush();
            Assert.AreEqual(new Vector3(1f, 2f, 3f), seen);
            a.Dispose();
        }
    }
}
