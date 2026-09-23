// Bellwrought.Capture — the 22 named scenarios (spec §26.4; A6 §3.2) as built-in ScenarioDefinitions plus JSON loading.
// Boss scenarios carry their boss/scene intent so E26 can validate names now; the boss data that makes them meaningful
// arrives with Wave C. F1 runs the three player-*-full-kit scenarios in CaptureStage against the Practice Effigy.
using System;
using System.IO;
using UnityEngine;

namespace Bellwrought.Capture
{
    public static class ScenarioCatalog
    {
        public const string CaptureStageScene = "CaptureStage";
        public const string CombatLabScene = "CombatLab";

        public static readonly string[] Names =
        {
            "player-vigil-full-kit", "player-maul-full-kit", "player-glaive-full-kit",
            "player-lab-soak-10min",
            "morrowfang-phase1-all-attacks", "morrowfang-phase2-all-attacks",
            "morrowfang-contact-vigil", "morrowfang-contact-maul", "morrowfang-contact-glaive",
            "avel-combo-branches", "avel-input-reading-audit",
            "behemoth-edge-charge", "behemoth-crown-break",
            "pair-token-stress", "pair-orra-survivor", "pair-pell-survivor",
            "veyr-projectile-peak", "veyr-true-mirror",
            "odran-phase1", "odran-chain-edge", "odran-phase3-final-toll",
            "retry-50-cycle", "memory-30-minute", "ui-720p", "ui-ultrawide", "controller-full-path",
        };

        public static readonly string[] CommonInvariants =
        {
            "HealthNeverBelowZero", "TickMonotonic", "OneHitPerInstance", "StaminaInRange", "TollInRange", "NoTeleport", "HitStopDrift",
        };

        public static readonly string[] AllCameras = { "gameplay", "side", "front34", "hitbox", "root" };

        /// <summary>
        /// Toll the three player-*-full-kit scenarios START with. THIS IS SEEDED, NOT EARNED, and the capture is not
        /// evidence that the Toll economy reaches 100 on its own.
        ///
        /// Against a frozen Practice Effigy the only Toll rules that can fire are BALANCE §4's "full light chain without
        /// damage" (+8), "causing Break" (+20) and "attack ≤1.0 s after a clean dodge" (+6): perfect guard and close call
        /// need an effigy that attacks, and the kit performs one of each of the other three. That is 34 points, which is
        /// what cycle 2 measured (vigil 28 = 8 + 20, maul 20 = Break only, glaive 8 = chain only — the missing rules are
        /// exactly the ones whose attacks did not connect). Earning 100 honestly would need roughly nine more clean
        /// light chains, each with a stamina wait of 1.5–2.5 s, which would add 35–45 s to a ~25 s move-list capture and
        /// turn it into a Toll farm.
        ///
        /// 66 is chosen so that 66 + 8 + 20 + 6 lands exactly on the 100 cap: every gain still publishes a TollChanged
        /// with its real source, the meter is visibly climbing on film, and the Art is affordable at the end. The Art row
        /// additionally carries a Toll GATE (TimelineGateKind.Toll): if the meter is short the press is dropped and the
        /// run is flagged, so a seeded meter can never be mistaken for a fired Art that was not paid for.
        /// </summary>
        public const float SeededArtToll = 66f;

        public static bool IsKnown(string name)
        {
            return Array.IndexOf(Names, name) >= 0;
        }

        /// <summary>Resolves a scenario by name, or by path to a JSON file (ScenarioDefinition via JsonUtility).</summary>
        public static bool TryGet(string nameOrPath, out ScenarioDefinition definition, out string problem)
        {
            problem = null;
            definition = null;
            if (string.IsNullOrEmpty(nameOrPath)) { problem = "empty scenario name"; return false; }
            if (nameOrPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                if (!File.Exists(nameOrPath)) { problem = "scenario file not found: " + nameOrPath; return false; }
                try
                {
                    definition = JsonUtility.FromJson<ScenarioDefinition>(File.ReadAllText(nameOrPath));
                }
                catch (Exception ex)
                {
                    problem = "scenario JSON invalid: " + ex.Message;
                    return false;
                }
                if (definition == null || string.IsNullOrEmpty(definition.name)) { problem = "scenario JSON has no name"; return false; }
                return Validate(definition, out problem);
            }
            definition = BuiltIn(nameOrPath);
            if (definition == null) { problem = "unknown scenario: " + nameOrPath; return false; }
            return Validate(definition, out problem);
        }

        public static bool Validate(ScenarioDefinition d, out string problem)
        {
            problem = null;
            if (d == null) { problem = "null definition"; return false; }
            if (string.IsNullOrEmpty(d.name)) { problem = "name missing"; return false; }
            if (d.durationTicks < 0) { problem = "durationTicks negative"; return false; }
            if (d.player == null || d.boss == null || d.placement == null || d.input == null || d.capture == null) { problem = "definition block missing"; return false; }
            if (d.forcedAttacks != null)
            {
                for (int i = 0; i < d.forcedAttacks.Length; i++)
                {
                    if (d.forcedAttacks[i] == null || string.IsNullOrEmpty(d.forcedAttacks[i].id)) { problem = "forced attack " + i + " has no id"; return false; }
                    if (d.forcedAttacks[i].atTick < 0) { problem = "forced attack " + i + " atTick negative"; return false; }
                }
            }
            return true;
        }

        public static ScenarioDefinition BuiltIn(string name)
        {
            switch (name)
            {
                case "player-vigil-full-kit": return PlayerFullKit(name, "vigil_blade", 1u);
                case "player-maul-full-kit": return PlayerFullKit(name, "grave_maul", 2u);
                case "player-glaive-full-kit": return PlayerFullKit(name, "thorn_glaive", 3u);
                case "player-lab-soak-10min": return PlayerLabSoak(name, "vigil_blade", 36000, 4u);
                case "morrowfang-phase1-all-attacks": return Boss(name, "Bosses/Morrowfang", "morrowfang", 1, 1234u, 3600, true);
                case "morrowfang-phase2-all-attacks": return Boss(name, "Bosses/Morrowfang", "morrowfang", 2, 1234u, 3600, true);
                case "morrowfang-contact-vigil": return MorrowfangContact(name, "vigil_blade", 101u);
                case "morrowfang-contact-maul": return MorrowfangContact(name, "grave_maul", 102u);
                case "morrowfang-contact-glaive": return MorrowfangContact(name, "thorn_glaive", 103u);
                case "avel-combo-branches": return Boss(name, "Bosses/DameAvel", "avel", 1, 7u, 3600, false);
                case "avel-input-reading-audit": return Boss(name, "Bosses/DameAvel", "avel", 1, 0u, 3600, false);
                case "behemoth-edge-charge": return Boss(name, "Bosses/RootCrownedBehemoth", "behemoth", 1, 7u, 1800, false);
                case "behemoth-crown-break": return Boss(name, "Bosses/RootCrownedBehemoth", "behemoth", 1, 7u, 1800, false);
                case "pair-token-stress": return Boss(name, "Bosses/MourningPair", "pair", 1, 11u, 3600, false);
                case "pair-orra-survivor": return Boss(name, "Bosses/MourningPair", "orra", 2, 11u, 2400, false);
                case "pair-pell-survivor": return Boss(name, "Bosses/MourningPair", "pell", 2, 11u, 2400, false);
                case "veyr-projectile-peak": return Boss(name, "Bosses/CardinalVeyr", "veyr", 2, 21u, 1200, false);
                case "veyr-true-mirror": return Boss(name, "Bosses/CardinalVeyr", "veyr", 1, 21u, 1800, false);
                case "odran-phase1": return Boss(name, "Bosses/Odran", "odran", 1, 31u, 2400, false);
                case "odran-chain-edge": return Boss(name, "Bosses/Odran", "odran", 2, 31u, 2400, false);
                case "odran-phase3-final-toll": return Boss(name, "Bosses/Odran", "odran", 3, 31u, 2400, false);
                case "retry-50-cycle": return Boss(name, "Bosses/Morrowfang", "morrowfang", 1, 1u, 0, false);
                case "memory-30-minute": return Loop(name, 108000);
                case "ui-720p": return Ui(name, 1280, 720);
                case "ui-ultrawide": return Ui(name, 3440, 1440);
                case "controller-full-path": return Loop(name, 0);
                default: return null;
            }
        }

        private static ScenarioDefinition PlayerFullKit(string name, string weapon, uint seed)
        {
            ScenarioDefinition d = new ScenarioDefinition();
            d.name = name;
            d.seed = seed;
            d.scene = CaptureStageScene;
            d.player.weapon = weapon;
            // Fix wave 2 (critic defect 11) started the kit at Toll 0 so the gain rules were observable; the three runs
            // then ended at 28 / 20 / 8 against a cost of 100 and pressed the Art anyway, which only produced a refusal
            // sound. Fix wave 3 (B9) seeds the meter to SeededArtToll instead — read that constant before quoting the
            // Art in any capture: it is seeded, and the earned part is at most 34.
            d.player.toll = SeededArtToll;
            d.boss.id = "practice_effigy";
            d.boss.aiFreeze = true;
            d.placement.player.arenaPos = "center";
            d.placement.player.facingDeg = 0f;
            d.placement.boss.arenaPos = "center";
            d.input.kind = "script";
            d.input.file = "fullkit";
            d.invariants = CommonInvariants;
            d.durationTicks = ScriptedInputSource.FullKitDurationTicks(WeaponFromToken(weapon));
            d.capture.cameras = AllCameras;
            d.capture.contactAnalysis = true;
            return d;
        }

        /// <summary>
        /// Milestone 1 soak (spec 29, Milestone 1 pass: a ten-minute Combat Lab session without exception): the loop script
        /// (a light attack every 90 ticks) against the frozen Practice Effigy in the Capture Stage for <paramref name="ticks"/>
        /// ticks; run through run_performance_capture.ps1 (perf kind, no frame dumps) so PERFORMANCE.md gets the same session.
        /// </summary>
        private static ScenarioDefinition PlayerLabSoak(string name, string weapon, int ticks, uint seed)
        {
            ScenarioDefinition d = new ScenarioDefinition();
            d.name = name;
            d.seed = seed;
            d.scene = CaptureStageScene;
            d.player.weapon = weapon;
            d.boss.id = "practice_effigy";
            d.boss.aiFreeze = true;
            d.placement.player.arenaPos = "center";
            d.placement.player.facingDeg = 0f;
            d.placement.boss.arenaPos = "center";
            d.input.kind = "script";
            d.input.file = "loop";
            d.invariants = CommonInvariants;
            d.durationTicks = ticks;
            d.capture.cameras = AllCameras; // named scenarios carry the five review cameras (E26); the perf kind never dumps frames
            d.capture.contactAnalysis = true; // every named scenario carries the analysis document (E26); the perf wrapper simply does not run the analyzer
            return d;
        }

        /// <summary>
        /// WAVE H (H6). THE CAPTURE 16.10 NEEDS AND THE PROJECT HAS NEVER TAKEN.
        ///
        /// <see cref="Boss"/> hard-codes input.file = "idle", so every Morrowfang capture in this project's history is
        /// the player standing still. That is why the 2026-09-21 boss run recorded ten hits and zero player-side
        /// visible contacts, and why its CONTACT_LATE count was boss-to-player hits no probe could measure. It is not
        /// evidence of a defect and must never be read as one.
        ///
        /// These three are the same arena, the same phase and the same boss, with the player actually attacking
        /// (input.file "bosskit"), one per weapon — MASTER_PROMPT 16.10: "The Golden Boss must be captured live with
        /// all three weapons." The boss is NOT ai-frozen and the player is NOT invulnerable: a contact gate scored
        /// against a frozen target measures a mannequin.
        ///
        /// NoBranchSwitch is deliberately NOT among the invariants. A player who interrupts the boss makes it switch
        /// branches, which is the machine behaving correctly; flagging it here would bury the contact findings under
        /// noise from a rule written for a capture in which nobody hit anything.
        /// </summary>
        private static ScenarioDefinition MorrowfangContact(string name, string weapon, uint seed)
        {
            ScenarioDefinition d = new ScenarioDefinition();
            d.name = name;
            d.seed = seed;
            d.scene = "Bosses/Morrowfang";
            d.player.weapon = weapon;
            d.boss.id = "morrowfang";
            d.boss.phase = 1;
            d.input.kind = "script";
            d.input.file = "bosskit";
            d.invariants = CommonInvariants;
            d.durationTicks = ScriptedInputSource.BossKitDurationTicks;
            d.capture.cameras = AllCameras;
            d.capture.contactAnalysis = true;
            return d;
        }

        private static ScenarioDefinition Boss(string name, string scene, string bossId, int phase, uint seed, int ticks, bool invulnerable)
        {
            ScenarioDefinition d = new ScenarioDefinition();
            d.name = name;
            d.seed = seed;
            d.scene = scene;
            d.player.weapon = "vigil_blade";
            d.player.invulnerable = invulnerable;
            d.boss.id = bossId;
            d.boss.phase = phase;
            d.input.kind = "script";
            d.input.file = "idle";
            d.invariants = Append(CommonInvariants, "NoBranchSwitch");
            d.durationTicks = ticks;
            d.capture.cameras = AllCameras;
            d.capture.contactAnalysis = true;
            return d;
        }

        private static ScenarioDefinition Loop(string name, int ticks)
        {
            ScenarioDefinition d = new ScenarioDefinition();
            d.name = name;
            d.seed = 1u;
            d.scene = CaptureStageScene;
            d.boss.id = "practice_effigy";
            d.input.kind = "script";
            d.input.file = "loop";
            d.invariants = CommonInvariants;
            d.durationTicks = ticks;
            d.capture.cameras = AllCameras; // named scenarios carry the five review cameras (E26); the perf kind never dumps frames
            d.capture.contactAnalysis = true; // every named scenario carries the analysis document (E26); the perf wrapper simply does not run the analyzer
            return d;
        }

        private static ScenarioDefinition Ui(string name, int w, int h)
        {
            ScenarioDefinition d = Loop(name, 1800);
            d.capture.cameras = new string[] { "gameplay" };
            d.capture.contactAnalysis = true; // every named scenario carries the analysis document (E26); the perf wrapper simply does not run the analyzer
            return d;
        }

        private static string[] Append(string[] a, string extra)
        {
            string[] r = new string[a.Length + 1];
            Array.Copy(a, r, a.Length);
            r[a.Length] = extra;
            return r;
        }

        public static WeaponId WeaponFromToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return WeaponId.VigilBlade;
            switch (token.Trim().ToLowerInvariant())
            {
                case "grave_maul": case "maul": return WeaponId.GraveMaul;
                case "thorn_glaive": case "glaive": return WeaponId.ThornGlaive;
                default: return WeaponId.VigilBlade;
            }
        }
    }
}
