// Bellwrought.Diagnostics — one EventLedger + audit ring shared by the F1 overlay, F2 menu and F8 Frame Lab (DEV only).
// Consumers read during Tick; the hub clears the per-tick lists afterwards. IMGUI allocations are acceptable here:
// this assembly is compiled out of QACapture and Release (defineConstraints BELLWROUGHT_DEV).
using System;
using System.Collections.Generic;
using System.Globalization;
using Bellwrought.Capture;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Diagnostics
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-400)]
    public sealed class DiagnosticsHub : MonoBehaviour
    {
        public const int AuditCapacity = 64;

        [SerializeField] private PresentationContext context;

        private EventLedger _ledger;
        private readonly List<string> _audit = new List<string>(AuditCapacity);
        private readonly List<string> _resourceEvents = new List<string>(24);
        private ICombatClock _clock;
        private bool _subscribed;
        private float _lastGuardPressure;
        private long _lastGuardPressureTick = -1;
        private long _lastContactTick = -1;
        private long _lastOutcomeTick = -1;
        private long _lastBranchSelectedTick = -1;
        private long _lastTellTick = -1;
        private int _lastBossAttackHash;

        public PresentationContext Context => context;
        public EventLedger Ledger => _ledger;
        public IReadOnlyList<string> Audit => _audit;
        public IReadOnlyList<string> ResourceEvents => _resourceEvents;
        public float LastGuardPressure => _lastGuardPressure;
        public long LastGuardPressureTick => _lastGuardPressureTick;
        public long LastContactTick => _lastContactTick;
        public long LastOutcomeTick => _lastOutcomeTick;
        public long LastBranchSelectedTick => _lastBranchSelectedTick;
        public long LastTellTick => _lastTellTick;
        public int LastBossAttackHash => _lastBossAttackHash;
        public bool IsReady => _ledger != null;

        /// <summary>Raised once per tick after the ledger filled and before it is cleared.</summary>
        public event Action<long> Tick;

        private void OnEnable()
        {
            TryAttach();
        }

        private void Update()
        {
            if (_ledger == null) TryAttach();
        }

        private void TryAttach()
        {
            if (_ledger != null || context == null || !context.HasDriver) return;
            _ledger = new EventLedger(context.Events, context.PlayerId, context.TargetId, context.TargetDisplayName);
            // Hold the clock we actually subscribed to. Reaching back through the context at unsubscribe time fails once
            // the driver is gone, which is exactly when a scene unloads.
            _clock = context.Clock;
            _clock.OnTick += OnTick;
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (_subscribed && _clock != null) _clock.OnTick -= OnTick;
            _clock = null;
            _subscribed = false;
            if (_ledger != null) { _ledger.Dispose(); _ledger = null; }
        }

        private void OnTick(long tick)
        {
            EventLedger l = _ledger;
            if (l == null) return;   // an orphaned tick after teardown must be silent, not an exception per frame
            for (int i = 0; i < l.Guards.Count; i++) { _lastGuardPressure = l.Guards[i].StaminaDamage; _lastGuardPressureTick = tick; }
            if (l.Contacts.Count > 0) _lastContactTick = tick;
            if (l.Landed.Count > 0 || l.Guards.Count > 0 || l.Perfects.Count > 0) _lastOutcomeTick = tick;
            for (int i = 0; i < l.Telegraphs.Count; i++)
            {
                TelegraphStarted t = l.Telegraphs[i];
                _lastBranchSelectedTick = t.BranchSelectedTick;
                _lastTellTick = tick;
                _lastBossAttackHash = t.AttackIdHash;
                Log(tick, "tell " + t.AttackIdHash.ToString("x8") + " branch@" + t.BranchSelectedTick + " cue " + t.CueId + " tag " + t.Tag + " sev " + t.Severity);
            }
            for (int i = 0; i < l.BossStates.Count; i++) Log(tick, "boss " + l.BossStates[i].From + " -> " + l.BossStates[i].To + (l.BossStates[i].To == BossState.Stagger ? " (" + l.BossStates[i].Stagger + ")" : ""));
            for (int i = 0; i < l.Breaks.Count; i++) Log(tick, "BREAK punish " + l.Breaks[i].PunishSeconds.ToString("0.00", CultureInfo.InvariantCulture) + " s");
            for (int i = 0; i < l.Rejected.Count; i++) Log(tick, "reject " + l.Rejected[i].Instance + " -> " + l.NameOf(l.Rejected[i].Target) + " " + l.Rejected[i].Reason);
            for (int i = 0; i < l.Deaths.Count; i++) Log(tick, "DIED " + l.NameOf(l.Deaths[i].Victim) + " by " + l.NameOf(l.Deaths[i].Killer));
            for (int i = 0; i < l.PhaseStarts.Count; i++) Log(tick, "phase " + l.PhaseStarts[i].Phase + " transition start");
            for (int i = 0; i < l.Staminas.Count; i++) if (l.Staminas[i].Source != StaminaSource.Regen) Resource(tick, "stamina " + l.Staminas[i].Previous.ToString("0", CultureInfo.InvariantCulture) + "->" + l.Staminas[i].Current.ToString("0", CultureInfo.InvariantCulture) + " " + l.Staminas[i].Source);
            for (int i = 0; i < l.Tolls.Count; i++) if (l.Tolls[i].Source != TollSource.Decay) Resource(tick, "toll " + l.Tolls[i].Previous.ToString("0", CultureInfo.InvariantCulture) + "->" + l.Tolls[i].Current.ToString("0", CultureInfo.InvariantCulture) + " " + l.Tolls[i].Source + (l.Tolls[i].ThresholdCrossed > 0 ? " T" + l.Tolls[i].ThresholdCrossed : ""));
            for (int i = 0; i < l.Refused.Count; i++) Resource(tick, "refused " + l.Refused[i].Action + " " + l.Refused[i].Reason);
            Action<long> handler = Tick;
            if (handler != null) handler(tick);
            l.EndTick(tick);
        }

        private void Log(long tick, string line)
        {
            if (_audit.Count >= AuditCapacity) _audit.RemoveAt(0);
            _audit.Add("t" + tick + " " + line);
        }

        private void Resource(long tick, string line)
        {
            if (_resourceEvents.Count >= 24) _resourceEvents.RemoveAt(0);
            _resourceEvents.Add("t" + tick + " " + line);
        }

        public void Bind(PresentationContext ctx)
        {
            context = ctx;
        }
    }
}
