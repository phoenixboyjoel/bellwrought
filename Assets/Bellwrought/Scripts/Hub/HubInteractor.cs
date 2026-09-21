// Bellwrought.Hub — turns proximity plus the Interact action into a station press, using the seams that already exist:
// PlayerStateMachine.InteractAllowed (B2's hub hook, "Hub prompts flip this") and PlayerState.Interact. The interactor
// never reads Input System state and never mutates combat truth; it only raises the flag, watches for the state entry
// the player's own state machine produces, runs the station, and hands control back with EndInteract().
// It is an ISimulationStep in the BossBrains phase, so it runs on the 60 Hz tick right after PlayerState — the flag it
// sets is read on the next tick (one tick, 16.7 ms, of prompt latency) and the entry it observes is this tick's.
using System;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class HubInteractor : MonoBehaviour, ISimulationStep
    {
        /// <summary>How long the player stands in PlayerState.Interact before control returns (0.30 s at 60 Hz).</summary>
        public const int InteractHoldTicks = 18;

        /// <summary>
        /// Half-angle of the selection cone, as a dot product against the player facing: 0.5 = 60 degrees either side.
        /// Before Wave D there was no facing test at all and the nearest reach point won outright, which is why a session
        /// log reads "[Hub] return plinth -&gt; Morrowfang" while the player believed they were pressing a Warden Door
        /// (Docs/WaveD/PLAYABLE_SPEC.md D-1). Starting value: wide enough that walking up to a station selects it, tight
        /// enough that a station beside or behind you never answers.
        /// </summary>
        public const float FacingDot = 0.5f;

        [SerializeField] private HubStation[] stations = new HubStation[0];
        [SerializeField, Tooltip("Bottom-right HUD prompt that names the focused station. Optional: the hub scene carries no HUD yet and the station plaque is the fallback.")]
        private PromptGlyphSlot prompt;

        private SimulationDriver _driver;
        private PlayerController _player;
        private HubStation _focused;
        private bool _interacting;
        private long _releaseTick;
        private bool _registered;
        private bool _promptSearched;
        private Action _onFocusedChanged;

        /// <summary>Raised when the station under the prompt changes (null = none). Plaques and any future HUD listen.</summary>
        public event Action<HubStation> FocusChanged;

        public HubStation Focused => _focused;
        /// <summary>Name of the station that would answer Interact right now, or "". This is what the prompt shows.</summary>
        public string FocusedTitle => _focused != null ? _focused.Title : "";
        public int StationCount => stations != null ? stations.Length : 0;
        public HubStation StationAt(int i) => stations != null && i >= 0 && i < stations.Length ? stations[i] : null;

        /// <summary>Editor generator: the stations this interactor arbitrates between.</summary>
        public void Configure(HubStation[] all)
        {
            stations = all ?? new HubStation[0];
        }

        /// <summary>Scene generator / tests: the HUD slot that names the focused station. Null falls back to the plaque alone.</summary>
        public void ConfigurePrompt(PromptGlyphSlot slot)
        {
            prompt = slot;
            _promptSearched = true;
            ApplyPrompt();
        }

        /// <summary>HubSceneRoot: bind the driver and the player. Safe to call again after a rebind.</summary>
        public void Bind(SimulationDriver driver, PlayerController player)
        {
            Unbind();
            _driver = driver;
            _player = player;
            if (_onFocusedChanged == null) _onFocusedChanged = ApplyPrompt;
            ResolvePrompt();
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

            // Selection is now "in range AND looked at". Both terms are pure functions of tick-owned simulation state --
            // the motor position and yaw, and the station authored reach point and prop position -- so the choice is the
            // same on every machine and in every replay. Nothing here reads a render transform or any wall clock.
            Vector3 position = _player.Core.Motor.Position;
            Vector3 facing = _player.Core.Motor.Forward;
            HubStation best = null;
            float bestFacing = float.MinValue;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < stations.Length; i++)
            {
                HubStation s = stations[i];
                if (s == null || !s.isActiveAndEnabled) continue;
                float d = s.PlanarDistanceTo(position);
                if (d > s.InteractRadius) continue;
                float facingDot = FacingTowards(facing, position, s);
                if (facingDot < FacingDot) continue;
                // Most-looked-at wins; a tie on angle falls back to the nearer reach point, then to array order. The
                // ordering is total and index-stable, so two stations cannot trade places between ticks at one position.
                if (facingDot > bestFacing + 1e-4f || (facingDot > bestFacing - 1e-4f && d < bestDistance))
                {
                    best = s;
                    bestFacing = facingDot;
                    bestDistance = d;
                }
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
                // Name the station in the log at the moment of the press: a bare "[Hub] return plinth -> Morrowfang" is
                // exactly what made the old mis-selection impossible to read back from a session log.
                DevLog.Log("Hub", "interact -> " + best.Title);
                best.Interact();
            }
        }

        /// <summary>
        /// Cosine of the planar angle between the player facing and the station <b>prop</b> -- the thing you look at, not
        /// the reach point you stand on, which sits 1.8 m in front of a Warden Door and would give a near-zero vector.
        /// Returns 1 when the two are effectively co-located, so standing inside a prop never locks you out.
        /// </summary>
        public static float FacingTowards(Vector3 facing, Vector3 playerPosition, HubStation station)
        {
            if (station == null) return -1f;
            Vector3 to = station.transform.position - playerPosition;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f) return 1f;
            Vector3 f = facing;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-6f) return 1f; // no facing yet (first tick): range alone decides
            return Vector3.Dot(f.normalized, to.normalized);
        }

        private void SetFocus(HubStation station)
        {
            if (ReferenceEquals(_focused, station)) return;
            StationPlaque previous = _focused != null ? _focused.GetComponentInChildren<StationPlaque>(true) : null;
            if (previous != null) previous.SetFocused(false);
            if (_focused != null && _onFocusedChanged != null) _focused.Changed -= _onFocusedChanged;
            _focused = station;
            if (_focused != null && _onFocusedChanged != null) _focused.Changed += _onFocusedChanged;
            StationPlaque next = _focused != null ? _focused.GetComponentInChildren<StationPlaque>(true) : null;
            if (next != null) next.SetFocused(true);
            ApplyPrompt();
            Action<HubStation> handler = FocusChanged;
            if (handler != null) handler(_focused);
        }

        /// <summary>Searched once, at Bind. Never runs per tick.</summary>
        private void ResolvePrompt()
        {
            if (prompt != null || _promptSearched) return;
            _promptSearched = true;
            prompt = FindFirstObjectByType<PromptGlyphSlot>(FindObjectsInactive.Include);
        }

        /// <summary>
        /// "[E]  The Return Plinth - Return to the Cloister". Naming the station is the visible half of the D-1 fix: a
        /// range test alone never told the player which of sixteen stations was about to answer.
        /// </summary>
        private void ApplyPrompt()
        {
            PromptGlyphSlot slot = prompt;
            if (slot == null) return;
            if (_focused == null) { slot.Hide(); return; }
            string title = _focused.Title;
            string line = _focused.PromptLine;
            slot.Show(PlayerAction.Interact, string.IsNullOrEmpty(line) ? title : title + "  " + line);
        }

        private void ClearAllowance()
        {
            if (_player != null && _player.Core != null) _player.Core.StateMachine.InteractAllowed = false;
            _interacting = false;
            SetFocus(null);
        }
    }
}
