// Bellwrought.Bosses — the Combat Lab's IPracticeScenario (fix wave 2, critic cycle 1 defect 11: "[QA] no IPracticeScenario
// wired: actors keep their scene placement" in every capture log). Effigy side: resolves ScenarioDefinition placement rows through
// ArenaAnchors (center / edge.* / corner.* + facingDeg) and places the effigy; forwards the player's placement to a placer that the
// scene root wires (Bosses may not reference Player: SHARED_CONTRACTS §9); applies the boss block (health, breakMeter, aiFreeze)
// as the effigy's scenario start state so the runner's ResetEncounter keeps it; Reset() re-applies the last scenario in place.
// Lives on the PracticeEffigy prefab (generator) so LabSceneBuilder can hand it to PresentationContext.Configure(practice: …).
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>Anything that can be teleported to an arena placement (the scene root adapts the player to this).</summary>
    public interface IArenaPlaceable
    {
        void PlaceAt(Vector3 position, float yawDegrees);
    }

    [DisallowMultipleComponent]
    public sealed class PracticeEffigyScenario : MonoBehaviour, IPracticeScenario
    {
        /// <summary>Lab arena: 28 m disc (LabSceneBuilder.ArenaRadius), edge anchors 1.5 m inside the wall, kit spacing 1.7 m (LabSceneBuilder.EffigyStart).</summary>
        public const float DefaultArenaRadius = 14f;
        public const float DefaultEdgeInsetMetres = 1.5f;
        public const float DefaultStandoffMetres = 1.7f;

        [SerializeField] private PracticeEffigy effigy;
        [SerializeField] private Vector3 arenaCenter = Vector3.zero;
        [SerializeField] private float arenaRadius = DefaultArenaRadius;
        [SerializeField, Tooltip("Edge/corner anchors stand this far inside the arena radius.")] private float edgeInsetMetres = DefaultEdgeInsetMetres;
        [SerializeField, Tooltip("When both rows name the same anchor the boss stands this far ahead of the player (kit spacing), facing it.")] private float standoffMetres = DefaultStandoffMetres;

        private IArenaPlaceable _playerPlacer;
        private ScenarioDefinition _lastDefinition;
        private uint _seed = 1u;
        private ResolvedPlacement _lastPlacement;
        private bool _hasPlacement;
        private string _lastNote = "";
        private int _loads;

        public PracticeEffigy Effigy => effigy;
        public float StandoffMetres => standoffMetres;
        public float ArenaRadius => arenaRadius;
        public Vector3 ArenaCenter => arenaCenter;
        public bool HasPlayerPlacer => _playerPlacer != null;
        public ResolvedPlacement LastPlacement => _lastPlacement;
        public bool HasPlacement => _hasPlacement;
        /// <summary>Human-readable note about the last placement (same-anchor rule, unknown anchors); the runner may copy it into its notes.</summary>
        public string LastNote => _lastNote;
        public int Loads => _loads;

        /// <summary>Generator wiring.</summary>
        public void Configure(PracticeEffigy target, Vector3 center, float radius, float edgeInset, float standoff)
        {
            effigy = target;
            arenaCenter = center;
            arenaRadius = radius;
            edgeInsetMetres = edgeInset;
            standoffMetres = standoff;
        }

        /// <summary>Scene root: the player's teleport seam (e.g. PlayerCore.Motor.Teleport). Null clears it; placement rows for the player are then noted, not applied.</summary>
        public void SetPlayerPlacer(IArenaPlaceable placer) { _playerPlacer = placer; }

        /// <summary>Per-scenario kit spacing before Load (a Glaive row wants ≈2.1 m); the serialized default is the Lab's 1.7 m.</summary>
        public void SetStandoff(float metres) { standoffMetres = metres > 0f ? metres : DefaultStandoffMetres; }

        public void SetArena(Vector3 center, float radius, float edgeInset)
        {
            arenaCenter = center;
            arenaRadius = radius;
            edgeInsetMetres = edgeInset;
        }

        private void Awake()
        {
            if (effigy == null) effigy = GetComponent<PracticeEffigy>();
        }

        // ---------------------------------------------------------------- IPracticeScenario

        public void Load(ScenarioDefinition definition)
        {
            if (definition == null) return;
            _lastDefinition = definition;
            _loads++;
            _seed = definition.seed;
            if (effigy != null)
            {
                effigy.SetSeed(_seed);
                if (definition.boss != null)
                {
                    effigy.SetScenarioStart(definition.boss.health, definition.boss.breakMeter);
                    if (definition.boss.aiFreeze) effigy.FreezeAi(true);
                }
            }
            ApplyPlacement(definition.placement);
            if (effigy != null && effigy.IsBound) effigy.ResetEncounter(_seed);
        }

        public void SetSeed(uint seed)
        {
            _seed = seed;
            if (effigy != null) effigy.SetSeed(seed);
        }

        public void SetBossPosition(string anchorId)
        {
            Vector3 p;
            if (!ArenaAnchors.TryResolve(anchorId, arenaCenter, arenaRadius, edgeInsetMetres, out p))
            {
                _lastNote = "unknown boss anchor '" + anchorId + "' (kept)";
                DevLog.Warn("Effigy", "SetBossPosition: " + _lastNote, this);
                return;
            }
            if (effigy != null) effigy.PlaceAt(p, effigy.FacingYawDegrees);
        }

        public void SetPlayerPosition(string anchorId)
        {
            Vector3 p;
            if (!ArenaAnchors.TryResolve(anchorId, arenaCenter, arenaRadius, edgeInsetMetres, out p))
            {
                _lastNote = "unknown player anchor '" + anchorId + "' (kept)";
                DevLog.Warn("Effigy", "SetPlayerPosition: " + _lastNote, this);
                return;
            }
            if (_playerPlacer != null) _playerPlacer.PlaceAt(p, _hasPlacement ? _lastPlacement.PlayerYawDegrees : 0f);
            else _lastNote = "player anchor '" + anchorId + "' resolved but no player placer is wired";
        }

        public void SuppressAutonomy(bool on)
        {
            if (effigy != null) effigy.FreezeAi(on);
        }

        /// <summary>Re-initialise from the last scenario in place: placement re-applied, effigy pools/state reset (&lt; 3 s: it is synchronous).</summary>
        public void Reset()
        {
            if (_lastDefinition != null) ApplyPlacement(_lastDefinition.placement);
            if (effigy != null) effigy.ResetEncounter(_seed);
        }

        public PracticeState Query()
        {
            if (effigy == null) return new PracticeState(1, 0f, 0f, PracticeEffigyDefinition.EncounterId, 0);
            return new PracticeState(1, effigy.Health, effigy.BreakMeter, PracticeEffigyDefinition.EncounterId, 0);
        }

        // ---------------------------------------------------------------- placement

        private void ApplyPlacement(ScenarioPlacement placement)
        {
            string note;
            _lastPlacement = PracticeScenarioPlacement.Resolve(placement, arenaCenter, arenaRadius, edgeInsetMetres, standoffMetres, out note);
            _hasPlacement = true;
            if (effigy != null) effigy.PlaceAt(_lastPlacement.BossPosition, _lastPlacement.BossYawDegrees);
            if (_playerPlacer != null) _playerPlacer.PlaceAt(_lastPlacement.PlayerPosition, _lastPlacement.PlayerYawDegrees);
            else note = string.IsNullOrEmpty(note) ? "no player placer wired: player placement row not applied" : note + "; no player placer wired: player placement row not applied";
            _lastNote = note ?? "";
        }
    }
}
