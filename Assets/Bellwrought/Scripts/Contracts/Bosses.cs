// Bellwrought.Contracts — boss encounter, phase, practice, and scenario contracts. Root-owned.
using System;
using System.Collections.Generic;

namespace Bellwrought
{
    public interface IBossPhase
    {
        int Index { get; }
        /// <summary>Absolute HP at which this phase is entered (the floor the previous phase clamps to).</summary>
        float EntryAbsoluteHp { get; }
    }

    /// <summary>Boss-side encounter contract (A4 CR-7, A6 #5). Authored by the boss framework; consumed by flow, HUD, practice, QA.</summary>
    public interface IBossEncounter
    {
        string BossId { get; }
        Team Team { get; }
        BossState State { get; }
        int Phase { get; }
        IBossPhase CurrentPhase { get; }
        IReadOnlyList<string> AttackIds { get; }
        /// <summary>Player crossed the arena threshold: Dormant → Intro.</summary>
        void Begin();
        /// <summary>QA/Practice: queue an attack as the next selection. Never bypasses hard safety filters unless the dev-only unsafe flag is set (logged).</summary>
        void ForceAttack(string attackId);
        void SetPhase(int phase, bool playTransition);
        void FreezeAi(bool frozen);
    }

    /// <summary>In-place encounter reset used by Retry (&lt; 5 s, no scene reload).</summary>
    public interface IEncounterReset
    {
        void ResetEncounter(uint attemptSeed);
    }

    public interface ISeedable
    {
        void SetSeed(uint seed);
    }

    public readonly struct PracticeState
    {
        public readonly int Phase;
        public readonly float Health;
        public readonly float Break;
        public readonly string TokenHolder;
        public readonly int LiveProjectiles;
        public PracticeState(int phase, float health, float brk, string tokenHolder, int liveProjectiles)
        {
            Phase = phase; Health = health; Break = brk; TokenHolder = tokenHolder; LiveProjectiles = liveProjectiles;
        }
    }

    /// <summary>Practice / deterministic scenario hooks (A4 §12, A6 §3). Practice attempts never write clears.</summary>
    public interface IPracticeScenario
    {
        void Load(ScenarioDefinition definition);
        void SetSeed(uint seed);
        void SetBossPosition(string anchorId);
        void SetPlayerPosition(string anchorId);
        /// <summary>Boss idles in Acquire; only forced attacks run.</summary>
        void SuppressAutonomy(bool on);
        /// <summary>Re-initialise from data; pools reset; no scene reload; &lt; 3 s.</summary>
        void Reset();
        PracticeState Query();
    }

    // ---- ScenarioDefinition (A6 §3.1). JsonUtility-compatible: public fields, [Serializable] nested classes. ----

    [Serializable]
    public sealed class ScenarioDefinition
    {
        public string name = "";
        public uint seed = 1;
        public string scene = "";
        public ScenarioPlayer player = new ScenarioPlayer();
        public ScenarioBoss boss = new ScenarioBoss();
        public ScenarioPlacement placement = new ScenarioPlacement();
        public ScenarioForcedAttack[] forcedAttacks = Array.Empty<ScenarioForcedAttack>();
        public ScenarioInput input = new ScenarioInput();
        public string[] invariants = Array.Empty<string>();
        public int durationTicks = 900;
        public ScenarioCapture capture = new ScenarioCapture();
    }

    [Serializable]
    public sealed class ScenarioPlayer
    {
        public string weapon = "vigil_blade";
        public float health = 100f;
        public float stamina = 100f;
        public float toll = 0f;
        public int phials = 3;
        public string difficulty = "Standard";
        public bool invulnerable = false;
    }

    [Serializable]
    public sealed class ScenarioBoss
    {
        public string id = "";
        public int phase = 1;
        /// <summary>-1 = phase entry health.</summary>
        public float health = -1f;
        public float breakMeter = 0f;
        public bool aiFreeze = false;
    }

    [Serializable]
    public sealed class ScenarioPlacement
    {
        public ScenarioActorPlacement player = new ScenarioActorPlacement();
        public ScenarioActorPlacement boss = new ScenarioActorPlacement();
    }

    [Serializable]
    public sealed class ScenarioActorPlacement
    {
        /// <summary>center | edge.north|east|south|west | corner.ne|nw|se|sw (resolved through the arena's ArenaLayout).</summary>
        public string arenaPos = "center";
        public float facingDeg = 0f;
    }

    [Serializable]
    public sealed class ScenarioForcedAttack
    {
        public string id = "";
        public int atTick = 0;
    }

    [Serializable]
    public sealed class ScenarioInput
    {
        /// <summary>none | script | record</summary>
        public string kind = "none";
        public string file = "";
    }

    [Serializable]
    public sealed class ScenarioCapture
    {
        public string[] cameras = Array.Empty<string>();
        public bool contactAnalysis = false;
    }
}
