// Bellwrought.Combat — A3 §4.3 validation rules V-1..V-20 plus the catalog cross-checks the data generator and the
// EditMode tests run (SHARED_CONTRACTS §4). Failure strings carry the id and the rule number so a red test names the row.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Bellwrought.Combat
{
    public static class AttackValidator
    {
        // Non-first segments allow snake_case: boss attack ids are `boss.pN.snake_case` (Bellwrought.Bosses.IdRules,
        // whose hand-rolled check has always allowed underscores). This regex forbade them, so every boss attack id was
        // rejected and no boss AttackDefinition asset could be generated. Player ids are unaffected - underscores are a
        // superset of what vigil.light1 or maul.art.leap need.
        public static readonly Regex IdPattern = new Regex("^[a-z]+(\\.[a-z0-9_]+)+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        /// <summary>V-8 global minimum hurtbox radius (Dame Avel wrist, A3 proposed 0.12 m).</summary>
        public const float MinHurtboxRadiusGlobal = 0.12f;
        public const float SweepCoverageFactor = 1.6f;
        /// <summary>Half a tick: catalog seconds (0.62) and clip lengths (37 ticks = 0.61667 s) meet on the 60 Hz grid, not at 1 ms.</summary>
        public const float ClipLengthToleranceSeconds = 0.5f / Sim.TickHz;

        /// <summary>Per-definition rules that need no imported clip (V-4..V-20). Returns the number of problems added.</summary>
        public static int Validate(AttackDefinition d, WeaponDefinition weapon, CombatRulesDefinition rules, List<string> problems)
        {
            int before = problems.Count;
            string id = d.Id;
            if (string.IsNullOrEmpty(id) || !IdPattern.IsMatch(id))
                problems.Add(id + ": V-18 bad id (regex ^[a-z]+\\.[a-z0-9]+(\\.[a-z0-9]+)*$)");
            AttackTicks t = d.Ticks;
            bool hasWindows = d.ActiveWindowCount > 0;
            if (d.RecoveryEnd <= 0f) problems.Add(id + ": V-4 recoveryEnd must be > 0");
            if (d.WindUpEnd < 0f || d.TrackingStart < 0f || d.TrackingEnd < 0f) problems.Add(id + ": V-4 negative timeline value");
            if (d.WindUpEnd > d.RecoveryEnd + 1e-4f) problems.Add(id + ": V-4 windUpEnd after recoveryEnd");
            if (d.ExpectedClipLength > 0f && d.RecoveryEnd > d.ExpectedClipLength + ClipLengthToleranceSeconds)
                problems.Add(id + ": V-4 recoveryEnd " + d.RecoveryEnd + " exceeds clip length " + d.ExpectedClipLength);
            for (int i = 0; i < d.ActiveWindowCount; i++)
            {
                HitWindow w = d.ActiveWindow(i);
                if (w.start < 0f || w.end <= w.start) problems.Add(id + ": V-4 active window " + i + " is empty or negative");
                if (w.end > d.RecoveryEnd + 1e-4f) problems.Add(id + ": V-4 active window " + i + " ends after recoveryEnd");
                if (w.damageScale <= 0f || w.breakScale <= 0f) problems.Add(id + ": V-4 active window " + i + " has a non-positive scale");
                for (int j = 0; j < i; j++)
                {
                    HitWindow p = d.ActiveWindow(j);
                    bool overlap = w.start < p.end && p.start < w.end;
                    if (overlap && !w.newInstance && !p.newInstance && w.shapeSetIndex == p.shapeSetIndex)
                        problems.Add(id + ": V-5 active windows " + j + " and " + i + " overlap without newInstance");
                    if (p.start > w.start) problems.Add(id + ": V-5 active windows not ordered (" + j + " starts after " + i + ")");
                }
            }
            if (hasWindows)
            {
                // V-5 (root reading of the spec tables): the wind-up ends at or before the first active tick; the spec's
                // "Wind-up 0.16 / Active 0.21–0.32" rows keep both numbers, so equality is not required.
                if (t.WindUpEnd > d.ActiveStartTick(0))
                    problems.Add(id + ": V-5 windUpEnd (" + t.WindUpEnd + " ticks) after first active start (" + d.ActiveStartTick(0) + " ticks)");
            }
            if (hasWindows && !d.SweepTracking && t.TrackingEnd > d.ActiveStartTick(0))
                problems.Add(id + ": V-6 tracking runs into the active window");
            if (hasWindows)
            {
                if (d.HitShapes == null || d.HitShapes.IsEmpty) problems.Add(id + ": V-7 hit shape track missing for an attack with active windows");
                else
                {
                    if (d.HitShapes.SampleCount < t.LastActiveEnd) problems.Add(id + ": V-7 hit shape track shorter than the last active tick (" + d.HitShapes.SampleCount + " < " + t.LastActiveEnd + ")");
                    string problem;
                    if (!d.HitShapes.Validate(t.FirstActiveStart, t.LastActiveEnd, out problem)) problems.Add(id + ": V-7 " + problem);
                    for (int i = 0; i < d.ActiveWindowCount; i++)
                    {
                        int set = d.ActiveWindow(i).shapeSetIndex;
                        bool found = false;
                        for (int c = 0; c < d.HitShapes.ChainLength; c++) if (d.HitShapes.ShapeSetOf(c) == set) { found = true; break; }
                        if (!found) problems.Add(id + ": V-7 active window " + i + " references shape set " + set + " which no capsule carries");
                    }
                }
                if (d.MaxSweepStepMetres <= 0f) problems.Add(id + ": V-8 maxSweepStepMetres must be > 0");
                else if (weapon != null && weapon.ChainLength > 0)
                {
                    float limit = SweepCoverageFactor * (weapon.MinChainRadius() + MinHurtboxRadiusGlobal);
                    if (d.MaxSweepStepMetres > limit + 1e-4f)
                        problems.Add(id + ": V-8 maxSweepStepMetres " + d.MaxSweepStepMetres + " > " + limit.ToString("0.###") + " may skip thin hurtboxes");
                }
            }
            if (d.Category != AttackCategory.Dodge && d.InvulnerabilityWindowCount > 0)
                problems.Add(id + ": V-9 only the Dodge definition may grant invulnerability");
            if (d.Category == AttackCategory.Dodge && d.InvulnerabilityWindowCount == 0)
                problems.Add(id + ": V-9 the Dodge definition must carry its invulnerability window");
            if (d.DodgeOnly && (d.Guardable || d.Deflectable != DeflectableBy.None))
                problems.Add(id + ": V-10 dodgeOnly implies !guardable && deflectable None");
            if (d.Deflectable != DeflectableBy.None && !d.Guardable)
                problems.Add(id + ": V-10 deflectable implies guardable");
            if (d.PiercesPostHitProtection && rules != null && d.HealthDamageFor(1f) > rules.TrueComboDamageCap)
                problems.Add(id + ": V-11 piercesPostHitProtection on an attack above the true-combo cap");
            // V-12, corrected in Wave F (lane F4, F-7). The rule used to ALSO refuse any entryBlend past trackingStart,
            // which made a positive entryBlend unauthorable on 28 of the 34 player rows: every one of them tracks from
            // tick 0, so trackingStart is 0 and any blend at all "ends after" it. That is why the field shipped as 0
            // everywhere and one hard-coded 0.045 s cross-fade served all 33 attacks. It is also a category error - the
            // tracking window steers the ROOT YAW, the entry blend interpolates the POSE, and they are independent.
            // What the blend can actually corrupt is the contact pose, so the active-window clause is the whole rule:
            // the cross-fade must be finished before the first hitbox opens.
            if (hasWindows && d.EntryBlend > d.ActiveWindow(0).start + 1e-4f)
                problems.Add(id + ": V-12 entryBlend overlaps the first active window");
            for (int i = 0; i < d.CancelWindowCount; i++)
            {
                CancelWindow c = d.CancelWindowAt(i);
                float recoveryBound = d.RecoveryEndMax > d.RecoveryEnd ? d.RecoveryEndMax : d.RecoveryEnd; // charged: late recovery of a full charge is cancelable too (fix wave 2)
                if (c.start < 0f || c.end > recoveryBound + 1e-4f || c.end < c.start) problems.Add(id + ": V-13 cancel window " + i + " outside [0, recoveryEnd(Max)]");
                if (hasWindows && (c.allowed & CancelMask.Dodge) != 0 && c.start < d.ActiveWindow(d.ActiveWindowCount - 1).end - 1e-4f)
                    problems.Add(id + ": V-13 dodge cancel opens inside an active window");
            }
            if (d.Owner == AttackOwner.Player && hasWindows)
            {
                bool costOnParent = d.Category == AttackCategory.ArtPart2 || d.Category == AttackCategory.ArtPart3 || d.Category == AttackCategory.ArtStrike ||
                                    d.Category == AttackCategory.ArtLand || d.Category == AttackCategory.ChargedHeavy;
                if (!costOnParent && d.StaminaCost <= 0f && d.TollCost <= 0f) problems.Add(id + ": V-14 player move without a stamina (or Toll) cost");
            }
            if (d.Owner == AttackOwner.Boss)
            {
                if (d.Guardable && d.GuardPressure <= 0f) problems.Add(id + ": V-15 guardable boss attack without guard pressure");
                if (!d.Guardable && d.GuardPressure != 0f) problems.Add(id + ": V-15 unguardable attack carries guard pressure (warn)");
                if (string.IsNullOrEmpty(d.AccessibilityCueId)) problems.Add(id + ": A4 boss attack needs an accessibilityCueId");
            }
            if (d.IsCharged)
            {
                if (d.HealthDamageMax < d.HealthDamage || d.BreakDamageMax < d.BreakDamage) problems.Add(id + ": V-16 charge damage range inverted");
                if (d.ChargeThreshold >= d.FullCharge) problems.Add(id + ": V-16 chargeThreshold must be < fullCharge");
                if (d.RecoveryEndMax < d.RecoveryEnd) problems.Add(id + ": V-16 recoveryEndMax < recoveryEnd");
            }
            if (d.Category == AttackCategory.Heavy && SweepDegrees(d) >= 150f && !d.OnePerTargetPerInstance)
                problems.Add(id + ": V-17 wide heavy sweep must be once per target per instance");
            for (int i = 0; i < d.AudioCueCount; i++) if (d.AudioCue(i).time > d.RecoveryEnd + 1e-4f) problems.Add(id + ": V-19 audio cue after recovery");
            for (int i = 0; i < d.VfxCueCount; i++) if (d.VfxCue(i).time > d.RecoveryEnd + 1e-4f) problems.Add(id + ": V-19 vfx cue after recovery");
            if (d.HitStopSeconds > Sim.MaxHitStopSeconds + 1e-5f) problems.Add(id + ": V-20 hitStop " + d.HitStopSeconds + " over the " + Sim.MaxHitStopSeconds + " cap");
            if (rules != null && d.CameraImpulse > rules.ImpulseCap(d.ImpulseCategory) + 1e-5f)
                problems.Add(id + ": V-20 camera impulse " + d.CameraImpulse + " over the §24.8 cap for category " + d.ImpulseCategory);
            if (d.HealthDamage < 0f || d.BreakDamage < 0f || d.GuardPressure < 0f || d.StaminaCost < 0f) problems.Add(id + ": negative outcome number");
            return problems.Count - before;
        }

        /// <summary>V-1/V-2 against an imported clip. A renamed or shortened clip fails (spec §10.3).</summary>
        public static int ValidateClip(AttackDefinition d, string importedClipName, float importedLength, string importedHash, List<string> problems)
        {
            int before = problems.Count;
            if (!string.Equals(d.ClipName, importedClipName, StringComparison.Ordinal))
                problems.Add(d.Id + ": V-2 clip renamed: authored '" + d.ClipName + "', imported '" + importedClipName + "' — events may have moved, re-bake");
            if (Math.Abs(d.ExpectedClipLength - importedLength) > ClipLengthToleranceSeconds)
                problems.Add(d.Id + ": V-1 clip length changed: authored " + d.ExpectedClipLength.ToString("0.###") + ", imported " + importedLength.ToString("0.###") + " — re-bake or re-author");
            if (!string.IsNullOrEmpty(d.ExpectedClipHash) && !string.Equals(d.ExpectedClipHash, importedHash, StringComparison.Ordinal))
                problems.Add(d.Id + ": V-2 clip hash changed (re-imported/re-authored) — events may have moved, re-bake");
            if (d.RecoveryEnd > importedLength + ClipLengthToleranceSeconds)
                problems.Add(d.Id + ": V-4 recoveryEnd " + d.RecoveryEnd + " lies outside the imported clip (" + importedLength + ")");
            return problems.Count - before;
        }

        /// <summary>FNV-1a hex digest of (name, length ms, frame rate, curve count) — the V-2 clip identity.</summary>
        public static string ComputeClipHash(string clipName, float length, float frameRate, int curveCount)
        {
            string s = (clipName ?? "") + "|" + ((int)Math.Round(length * 1000.0)).ToString() + "|" + ((int)Math.Round(frameRate)).ToString() + "|" + curveCount.ToString();
            uint h = 2166136261u;
            for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619u; }
            return h.ToString("x8");
        }

        /// <summary>Total yaw sweep of the placeholder arc (used for V-17 until a baked track supplies a measured sweep).</summary>
        public static float SweepDegrees(AttackDefinition d)
        {
            return Math.Abs(d.Arc.endYaw - d.Arc.startYaw);
        }

        /// <summary>
        /// Catalog cross-checks (the data generator's contract): ids unique and well-formed, weapon bindings complete,
        /// tick sums (wind-up = first active, recovery ≥ last active, combo inside recovery), guard-pressure ranges
        /// (player class table, boss 0–100), and every definition through <see cref="Validate"/>.
        /// </summary>
        public static int ValidateCatalog(CombatCatalog cat, List<string> problems)
        {
            int before = problems.Count;
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            HashSet<int> hashes = new HashSet<int>();
            if (cat.File != null && cat.File.schema != CatalogFile.Schema) problems.Add("catalog: schema '" + cat.File.schema + "' != '" + CatalogFile.Schema + "'");
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                if (!ids.Add(d.Id)) problems.Add(d.Id + ": V-18 duplicate id");
                if (!hashes.Add(d.IdHash)) problems.Add(d.Id + ": id hash collision");
                WeaponDefinition w = cat.WeaponOf(d);
                Validate(d, w, cat.Rules, problems);
                AttackTicks t = d.Ticks;
                if (d.ActiveWindowCount > 0 && t.RecoveryEnd < t.LastActiveEnd) problems.Add(d.Id + ": ticks: recovery (" + t.RecoveryEnd + ") before last active end (" + t.LastActiveEnd + ")");
                if (d.HasComboWindow)
                {
                    if (t.ComboEnd > t.RecoveryEnd) problems.Add(d.Id + ": ticks: combo window ends after recovery");
                    if (d.ActiveWindowCount > 0 && t.ComboStart < d.ActiveStartTick(0)) problems.Add(d.Id + ": ticks: combo window opens before the first active tick");
                }
                if (d.Owner == AttackOwner.Player)
                {
                    if (d.GuardPressure < 0f || d.GuardPressure > 100f) problems.Add(d.Id + ": guard pressure out of range 0–100");
                    if (cat.Rules != null && d.GuardDamageClass != GuardDamageClass.None && Math.Abs(d.GuardPressure - cat.Rules.GuardDamageFor(d.GuardDamageClass)) > 1e-4f)
                        problems.Add(d.Id + ": guard pressure " + d.GuardPressure + " != D-009 class value " + cat.Rules.GuardDamageFor(d.GuardDamageClass) + " for " + d.GuardDamageClass);
                    if (d.Weapon != WeaponId.None && w == null) problems.Add(d.Id + ": weapon '" + d.Weapon + "' has no WeaponDefinition");
                    if (d.Weapon != WeaponId.None && !d.Id.StartsWith(CatalogParse.WeaponToken(d.Weapon) + ".", StringComparison.Ordinal))
                        problems.Add(d.Id + ": id prefix does not match weapon " + CatalogParse.WeaponToken(d.Weapon));
                    if (d.Weapon == WeaponId.None && !d.Id.StartsWith("player.", StringComparison.Ordinal))
                        problems.Add(d.Id + ": shared player rows must be player.*");
                }
                else if (d.GuardPressure < 0f || d.GuardPressure > 100f) problems.Add(d.Id + ": boss guard pressure out of range 0–100");
            }
            for (int i = 0; i < cat.Weapons.Count; i++)
            {
                WeaponDefinition w = cat.Weapons[i];
                string p = w.Id + ": ";
                if (w.WeaponId == WeaponId.None) problems.Add(p + "unknown weapon id");
                if (w.Light1 == null || w.Light2 == null || w.Light3 == null || w.Heavy == null || w.Charged == null || w.DodgeAttack == null || w.GuardCounter == null || w.Utility == null)
                    problems.Add(p + "core move binding incomplete (light1..3, heavy, charged, dodgeAttack, guardCounter, utility)");
                if (w.ArtPartCount == 0) problems.Add(p + "weapon art parts missing");
                for (int a = 0; a < w.ArtPartCount; a++) if (w.ArtPart(a) == null) problems.Add(p + "art part " + a + " unresolved");
                if (w.ChainLength == 0) problems.Add(p + "capsule chain empty");
                if (w.MoveSpeedMultiplier <= 0f || w.DodgeDistanceMultiplier <= 0f || w.GuardStability <= 0f || w.BreakMultiplier <= 0f) problems.Add(p + "multiplier must be > 0");
                if (w.CounterWindowSeconds <= 0f) problems.Add(p + "counter window must be > 0");
                if (w.Light1 != null && !w.Light1.HasComboWindow) problems.Add(p + "light1 needs a combo window");
                if (w.Light2 != null && !w.Light2.HasComboWindow) problems.Add(p + "light2 needs a combo window");
                if (w.Light3 != null && w.Light3.HasComboWindow) problems.Add(p + "light3 must not chain");
                if (w.Heavy != null && w.Heavy.BranchAt <= 0f) problems.Add(p + "heavy needs branchAt (charge decision tick)");
                if (w.Heavy != null && w.Heavy.BranchAt > w.Heavy.WindUpEnd + 1e-4f) problems.Add(p + "heavy branchAt after windUpEnd");
                if (w.Charged != null && !w.Charged.IsCharged) problems.Add(p + "charged move lacks damageMax/breakDamageMax");
                if (w.Charged != null && w.Charged.ChargeThreshold <= 0f) problems.Add(p + "charged move lacks chargeThreshold");
            }
            if (cat.Dodge == null) problems.Add("catalog: player.dodge row missing");
            if (cat.Phial == null) problems.Add("catalog: player.phial row missing");
            if (cat.Weapons.Count != 3) problems.Add("catalog: expected 3 weapons, found " + cat.Weapons.Count);
            if (cat.Rules != null)
            {
                if (cat.Rules.GuardArcDegrees <= 0f || cat.Rules.GuardReduction <= 0f || cat.Rules.GuardReduction >= 1f) problems.Add("rules: guard arc/reduction out of range");
                if (cat.Rules.PerfectWindowTicks <= 0 || cat.Rules.PerfectGraceTicks < 0) problems.Add("rules: perfect window/grace out of range");
            }
            if (cat.Player != null)
            {
                if (cat.Player.MaxHealth <= 0f || cat.Player.MaxStamina <= 0f || cat.Player.MaxToll <= 0f) problems.Add("player: max values must be > 0");
                if (cat.Player.DodgeIFrameEndTick <= cat.Player.DodgeIFrameStartTick) problems.Add("player: dodge i-frame window empty");
                if (cat.Player.DodgeDurationTicks < cat.Player.DodgeLateCancelTick) problems.Add("player: dodge late cancel after dodge end");
                if (cat.Player.DodgeAttackEarliestTick < cat.Player.DodgeIFrameEndTick) problems.Add("player: dodge attack may start inside i-frames (spec: no overlap)");
                if (cat.Player.PhialApplyTick >= cat.Player.PhialDurationTicks) problems.Add("player: phial application after the drink ends");
            }
            return problems.Count - before;
        }
    }
}
