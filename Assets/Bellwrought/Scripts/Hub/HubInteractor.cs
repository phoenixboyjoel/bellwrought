// Bellwrought.Hub — turns proximity plus the Interact action into a station press, using the seams that already exist:
// PlayerStateMachine.InteractAllowed (B2's hub hook, "Hub prompts flip this") and PlayerState.Interact. The interactor
// never reads Input System state and never mutates combat truth; it only raises the flag, watches for the state entry
// the player's own state machine produces, runs the station, and hands control back with EndInteract().
// It is an ISimulationStep in the BossBrains phase, so it runs on the 60 Hz tick right after PlayerState — the flag it
// sets is read on the next tick (one tick, 16.7 ms, of prompt latency) and the entry it observes is this tick's.
using System;
using Bellwrought.Core;
using Bellwrought.Player;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class HubInteractor : MonoBehaviour, ISimulationStep
    {
        /// <summary>How long the player stands in PlayerState.Interact before control returns (0.30 s at 60 Hz).</summary>
        public const int InteractHoldTicks = 18;

        [SerializeField] private HubStation[] stations = new HubStation[0];

        private SimulationDriver _driver;
        private PlayerController _player;
        private HubStation _focused;
        private bool _interacting;
        private long _releaseTick;
        private bool _registered;

        /// <summary>Raised when the station under the prompt changes (null = none). Plaques and any future HUD listen.</summary>
        public event Action<HubStation> FocusChanged;

        public HubStation Focused => _focused;
        public int StationCount => stations != null ? stations.Length : 0;
        public HubStation StationAt(int i) => stations != null && i >= 0 && i < stations.Length ? stations[i] : null;

        /// <summary>Editor generator: the stations this interactor arbitrates between.</summary>
        public void Configure(HubStation[] all)
        {
            stations = all ?? new HubStation[0];
        }

        /// <summary>HubSceneRoot: bind the driver and the player. Safe to call again after a rebind.</summary>
        public void Bind(SimulationDriver driver, PlayerController player)
        {
            Unbind();
            _driver = driver;
            _player = player;
            if (_driver != null)
            {
                _driver.Register(SimulationPhase.BossBrains, this);
                _registered = true;
            }
        }

        public void Unbind()
        {
            if (_registered && _driver != null) _driver.Unregister(SimulationPhase.BossBrains, this);
            _registered = false;
            _driver = null;
        }

        private void OnDisable()
        {
            ClearAllowance();
            Unbind();
        }

        public void Tick(long tick)
        {
            PlayerStateMachine machine = _player != null && _player.Core != null ? _player.Core.StateMachine : null;
            if (machine == null) { SetFocus(null); return; }

            // Finish an interaction in progress before choosing a new focus, so walking away mid-press is not a state leak.
            if (_interacting)
            {
                if (machine.State != PlayerState.Interact) _interacting = false;
                else if (tick >= _releaseTick) { machine.EndInteract(); _interacting = false; }
                else { machine.InteractAllowed = false; return; }
            }

            Vector3 position = _player.Core.Motor.Position;
            HubStation best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < stations.Length; i++)
            {
                HubStation s = stations[i];
                if (s == null || !s.isActiveAndEnabled) continue;
                float d = s.PlanarDistanceTo(position);
                if (d > s.InteractRadius || d >= bestDistance) continue;
                best = s;
                bestDistance = d;
            }
            SetFocus(best);

            bool allowed = best != null && best.CanInteract;
            machine.InteractAllowed = allowed;

            // The state machine consumed the buffered Interact this tick (TickLocomotion runs in the PlayerState phase).
            if (allowed && machine.State == PlayerState.Interact && !_interacting)
            {
                _interacting = true;
                _releaseTick = tick + InteractHoldTicks;
                machine.InteractAllowed = false;
                best.Interact();
            }
        }

        private void SetFocus(HubStation station)
        {
            if (ReferenceEquals(_focused, station)) return;
            StationPlaque previous = _focused != null ? _focused.GetComponentInChildren<StationPlaque>(true) : null;
            if (previous != null) previous.SetFocused(false);
            _focused = station;
            StationPlaque next = _focused != null ? _focused.GetComponentInChildren<StationPlaque>(true) : null;
            if (next != null) next.SetFocused(true);
            Action<HubStation> handler = FocusChanged;
            if (handler != null) handler(_focused);
        }

        private void ClearAllowance()
        {
            if (_player != null && _player.Core != null) _player.Core.StateMachine.InteractAllowed = false;
            _interacting = false;
        }
    }
}
