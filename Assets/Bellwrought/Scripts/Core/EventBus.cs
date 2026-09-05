// Bellwrought.Core — typed presentation event bus (SHARED_CONTRACTS §6; studio card patterns/arch-event-bus).
// pfs: patterns/arch-event-bus @ 2026-07-19  (C#/Unity adaptation: deferred per-tick flush, static generic channels)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>
    /// Publish/subscribe for the immutable <see cref="ICombatEvent"/> structs declared in Contracts/CombatEvents.cs.
    /// Card semantics: <see cref="Subscribe{T}"/> returns an <see cref="IDisposable"/> the owner must keep and dispose;
    /// dispatch iterates a snapshot (handlers added mid-dispatch wait for the next event, handlers disposed mid-dispatch
    /// are skipped); a publish issued from inside a handler is queued behind the event being delivered, never recursed;
    /// one throwing handler is logged (type + handler identity) and the others still run.
    /// <para>
    /// Delivery is deferred: <see cref="Publish{T}"/> enqueues, <see cref="Flush"/> delivers everything in publish order
    /// across all event types. The driver flushes at the end of every tick and once per rendered frame (so off-tick
    /// publishes such as SceneFlow reach presentation while the clock is paused). Storage is a static generic
    /// <c>Channel&lt;T&gt;</c> per event type indexed by bus id: no reflection, no boxing, no dictionary lookups, and no
    /// allocation once the lists have grown to their working size.
    /// </para>
    /// </summary>
    public sealed class EventBus : IPresentationEventSource, IPresentationEventPublisher, IDisposable
    {
        private static int s_nextBusId;

        private readonly int _busId;
        private readonly List<IEventChannel> _channels = new List<IEventChannel>(48);
        private readonly List<PendingRef> _order = new List<PendingRef>(256);
        private bool _flushing;
        private bool _disposed;

        /// <summary>Optional test/diagnostics hook. When set it receives handler faults instead of Debug.LogWarning.</summary>
        public Action<Type, Delegate, Exception> FaultSink;

        public EventBus()
        {
            _busId = s_nextBusId++;
        }

        /// <summary>Events queued and not yet flushed.</summary>
        public int PendingCount => _order.Count;
        /// <summary>Events delivered since construction (each event counts once regardless of handler count).</summary>
        public long DispatchedTotal { get; private set; }
        /// <summary>Handler exceptions caught since construction.</summary>
        public int HandlerFaults { get; private set; }
        public bool IsFlushing => _flushing;

        /// <inheritdoc />
        public IDisposable Subscribe<T>(Action<T> handler) where T : struct, ICombatEvent
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            ThrowIfDisposed();
            return Channel<T>.For(this).Subscribe(handler);
        }

        /// <inheritdoc />
        public int HandlerCount<T>() where T : struct, ICombatEvent
        {
            Channel<T> ch = Channel<T>.Peek(this);
            return ch == null ? 0 : ch.HandlerCount;
        }

        /// <inheritdoc />
        public void Publish<T>(in T evt) where T : struct, ICombatEvent
        {
            ThrowIfDisposed();
            Channel<T> ch = Channel<T>.For(this);
            int index = ch.Enqueue(in evt);
            _order.Add(new PendingRef(ch, index));
        }

        /// <summary>
        /// Delivers every pending event in publish order. Events published by handlers during the flush are appended
        /// and delivered in the same pass (queued re-entrancy). A nested Flush call from a handler is a no-op.
        /// </summary>
        public void Flush()
        {
            if (_flushing || _order.Count == 0) return;
            _flushing = true;
            try
            {
                int i = 0;
                while (i < _order.Count)
                {
                    PendingRef p = _order[i];
                    p.Channel.DispatchAt(p.Index, this);
                    DispatchedTotal++;
                    i++;
                }
                _order.Clear();
                for (int c = 0; c < _channels.Count; c++) _channels[c].ClearPending();
            }
            finally
            {
                _flushing = false;
            }
        }

        /// <summary>Drops queued events without delivering them (scenario reset).</summary>
        public void DiscardPending()
        {
            if (_flushing) return;
            _order.Clear();
            for (int c = 0; c < _channels.Count; c++) _channels[c].ClearPending();
        }

        /// <summary>Removes every handler and every pending event. Existing subscription handles become inert.</summary>
        public void Reset()
        {
            _order.Clear();
            for (int c = 0; c < _channels.Count; c++) _channels[c].Reset();
        }

        /// <summary>Releases the static channel slots owned by this bus (tests create many buses).</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _order.Clear();
            for (int c = 0; c < _channels.Count; c++) _channels[c].Detach();
            _channels.Clear();
        }

        /// <summary>Total live handlers across every event type this bus has touched (leak checks, A6 §6.5).</summary>
        public int TotalHandlerCount
        {
            get
            {
                int n = 0;
                for (int c = 0; c < _channels.Count; c++) n += _channels[c].HandlerCount;
                return n;
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(EventBus));
        }

        internal void ReportFault(Type eventType, Delegate handler, Exception ex)
        {
            HandlerFaults++;
            Action<Type, Delegate, Exception> sink = FaultSink;
            if (sink != null)
            {
                try { sink(eventType, handler, ex); } catch { /* a faulting sink must not take the bus down */ }
                return;
            }
            string target = handler.Target != null ? handler.Target.GetType().Name : "static";
            string method = handler.Method != null ? handler.Method.Name : "?";
            Debug.LogWarning("[EventBus] handler " + target + "." + method + " for " + eventType.Name + " threw: " + ex);
        }

        // ---------------------------------------------------------------- internals

        private interface IEventChannel
        {
            int HandlerCount { get; }
            void DispatchAt(int index, EventBus bus);
            void ClearPending();
            void Reset();
            void Detach();
        }

        private readonly struct PendingRef
        {
            public readonly IEventChannel Channel;
            public readonly int Index;
            public PendingRef(IEventChannel channel, int index)
            {
                Channel = channel;
                Index = index;
            }
        }

        /// <summary>Per-event-type storage. One instance per (event type, bus).</summary>
        private sealed class Channel<T> : IEventChannel where T : struct, ICombatEvent
        {
            private static Channel<T>[] s_byBus = new Channel<T>[4];

            public static Channel<T> For(EventBus bus)
            {
                int id = bus._busId;
                if (id >= s_byBus.Length)
                {
                    int size = s_byBus.Length;
                    while (size <= id) size *= 2;
                    Array.Resize(ref s_byBus, size);
                }
                Channel<T> ch = s_byBus[id];
                if (ch == null)
                {
                    ch = new Channel<T>(id);
                    s_byBus[id] = ch;
                    bus._channels.Add(ch);
                }
                return ch;
            }

            public static Channel<T> Peek(EventBus bus)
            {
                int id = bus._busId;
                return id < s_byBus.Length ? s_byBus[id] : null;
            }

            private readonly int _busId;
            private readonly List<Action<T>> _handlers = new List<Action<T>>(8);
            private readonly List<int> _ids = new List<int>(8);
            private readonly List<T> _pending = new List<T>(32);
            private int _nextId = 1;
            private int _liveCount;
            private int _dispatchDepth;
            private bool _hasHoles;

            private Channel(int busId)
            {
                _busId = busId;
            }

            public int HandlerCount => _liveCount;

            public Subscription Subscribe(Action<T> handler)
            {
                int id = _nextId++;
                _handlers.Add(handler);
                _ids.Add(id);
                _liveCount++;
                return new Subscription(this, id);
            }

            public int Enqueue(in T evt)
            {
                _pending.Add(evt);
                return _pending.Count - 1;
            }

            public void DispatchAt(int index, EventBus bus)
            {
                T evt = _pending[index];
                Dispatch(in evt, bus);
            }

            private void Dispatch(in T evt, EventBus bus)
            {
                _dispatchDepth++;
                int count = _handlers.Count; // snapshot: handlers subscribed during dispatch are beyond this index
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        Action<T> h = _handlers[i];
                        if (h == null) continue; // disposed during dispatch
                        try
                        {
                            h(evt);
                        }
                        catch (Exception ex)
                        {
                            bus.ReportFault(typeof(T), h, ex);
                        }
                    }
                }
                finally
                {
                    _dispatchDepth--;
                    if (_dispatchDepth == 0 && _hasHoles) Compact();
                }
            }

            internal void Remove(int id)
            {
                int index = _ids.IndexOf(id);
                if (index < 0) return;
                _liveCount--;
                if (_dispatchDepth > 0)
                {
                    _handlers[index] = null; // keep indices stable while a dispatch is iterating
                    _ids[index] = 0;
                    _hasHoles = true;
                }
                else
                {
                    _handlers.RemoveAt(index);
                    _ids.RemoveAt(index);
                }
            }

            private void Compact()
            {
                int write = 0;
                for (int read = 0; read < _handlers.Count; read++)
                {
                    if (_handlers[read] == null) continue;
                    _handlers[write] = _handlers[read];
                    _ids[write] = _ids[read];
                    write++;
                }
                _handlers.RemoveRange(write, _handlers.Count - write);
                _ids.RemoveRange(write, _ids.Count - write);
                _hasHoles = false;
            }

            public void ClearPending()
            {
                _pending.Clear();
            }

            public void Reset()
            {
                _pending.Clear();
                if (_dispatchDepth > 0)
                {
                    for (int i = 0; i < _handlers.Count; i++) { _handlers[i] = null; _ids[i] = 0; }
                    _hasHoles = true;
                }
                else
                {
                    _handlers.Clear();
                    _ids.Clear();
                }
                _liveCount = 0;
            }

            public void Detach()
            {
                Reset();
                if (_busId < s_byBus.Length && ReferenceEquals(s_byBus[_busId], this)) s_byBus[_busId] = null;
            }

            /// <summary>The handle a subscriber must hold. Disposing twice is safe.</summary>
            public sealed class Subscription : IDisposable
            {
                private Channel<T> _channel;
                private readonly int _id;

                internal Subscription(Channel<T> channel, int id)
                {
                    _channel = channel;
                    _id = id;
                }

                public bool IsAlive => _channel != null;

                public void Dispose()
                {
                    Channel<T> ch = _channel;
                    if (ch == null) return;
                    _channel = null;
                    ch.Remove(_id);
                }
            }
        }
    }
}
