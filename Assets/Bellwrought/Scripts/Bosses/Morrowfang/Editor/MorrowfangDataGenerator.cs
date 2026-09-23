// Bellwrought.Bosses.Morrowfang.Editor — Morrowfang's data as code (D-017). Discovered by ContentCommands.Regenerate:
//   order 110  MorrowfangData  → Data/Bosses/Morrowfang/{Morrowfang,MorrowfangPhaseOne,MorrowfangPhaseTwo}.asset
//                                + Data/Bosses/Morrowfang/Branches/*.asset (one per authored branch)
//                                + Data/Bosses/Morrowfang/morrowfang-attacks.json (the Combat catalog rows)
//                                + Data/Bosses/Morrowfang/Attacks/*.asset  (ONLY when the Combat id rule accepts boss ids)
//
// Assets are created once and updated in place afterwards, so GUIDs survive and a later fix wave keeps its own fields.
// Everything is written from MorrowfangAttackTable through MorrowfangDataBuilder, which is the same path the EditMode
// tests validate, so a passing test is a statement about these assets.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Combat;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    public static class MorrowfangDataGenerator
    {
        public const string AttacksJsonPath = MorrowfangIds.DataFolder + "/morrowfang-attacks.json";
        public const string BalanceAssetPath = "Assets/Bellwrought/Data/Bosses/BossBalance.asset";

        [ContentGenerator(110, Name = "MorrowfangData")]
        public static void Generate(ContentContext ctx)
        {
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.DataFolder);
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.BranchFolder);

            // ---- branches
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            Dictionary<string, BranchDefinition> byId = new Dictionary<string, BranchDefinition>(rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                string path = MorrowfangIds.BranchFolder + "/" + MorrowfangDataBuilder.BranchAssetName(rows[i].BranchId) + ".asset";
                bool created;
                BranchDefinition d = MorrowfangEditorPaths.LoadOrCreate<BranchDefinition>(path, out created);
                MorrowfangDataBuilder.ApplyBranch(d, rows[i]);
                EditorUtility.SetDirty(d);
                byId[rows[i].BranchId] = d;
                ctx.Add(path, (created ? "created" : "updated") + " (" + rows[i].Steps.Length + " step(s), " + rows[i].Tags + ")");
            }

            // ---- phases
            bool phaseOneCreated, phaseTwoCreated;
            PhaseDefinition phaseOne = MorrowfangEditorPaths.LoadOrCreate<PhaseDefinition>(MorrowfangIds.PhaseOneAssetPath, out phaseOneCreated);
            PhaseDefinition phaseTwo = MorrowfangEditorPaths.LoadOrCreate<PhaseDefinition>(MorrowfangIds.PhaseTwoAssetPath, out phaseTwoCreated);
            MorrowfangDataBuilder.ApplyPhaseOne(phaseOne, MorrowfangDataBuilder.Pool(byId, MorrowfangAttackTable.PhaseOnePool), byId[MorrowfangIds.ChainPounce]);
            MorrowfangDataBuilder.ApplyPhaseTwo(phaseTwo, MorrowfangDataBuilder.Pool(byId, MorrowfangAttackTable.PhaseTwoPool), byId[MorrowfangIds.TwinPounce], byId[MorrowfangIds.FirstTollFrenzy]);
            EditorUtility.SetDirty(phaseOne);
            EditorUtility.SetDirty(phaseTwo);
            ctx.Add(MorrowfangIds.PhaseOneAssetPath, (phaseOneCreated ? "created" : "updated") + " (" + MorrowfangAttackTable.PhaseOnePool.Length + " branches, exit at " + MorrowfangTuning.PhaseTwoEntryHealth + " HP)");
            ctx.Add(MorrowfangIds.PhaseTwoAssetPath, (phaseTwoCreated ? "created" : "updated") + " (" + MorrowfangAttackTable.PhaseTwoPool.Length + " branches, culmination at " + MorrowfangTuning.CulminationHealth + " HP)");

            // ---- boss
            bool bossCreated;
            BossDefinition boss = MorrowfangEditorPaths.LoadOrCreate<BossDefinition>(MorrowfangIds.BossAssetPath, out bossCreated);
            BossBalanceDefinition balance = AssetDatabase.LoadAssetAtPath<BossBalanceDefinition>(BalanceAssetPath);
            if (balance == null) ctx.Warn("MorrowfangData: " + BalanceAssetPath + " not found; the boss will fall back to BALANCE defaults (PracticeEffigyData at order 100 creates it)");
            MorrowfangDataBuilder.ApplyBoss(boss, phaseOne, phaseTwo, balance);
            EditorUtility.SetDirty(boss);
            ctx.Add(MorrowfangIds.BossAssetPath, (bossCreated ? "created" : "updated") + " (" + MorrowfangTuning.MaxHealth + " HP, Break " + MorrowfangTuning.BreakThreshold + ", " + boss.hurtboxes.Length + " hurtboxes)");

            // ---- validate through the framework's own validator; a problem here is a data bug, not a warning
            List<string> problems = new List<string>();
            boss.Validate(problems);
            for (int i = 0; i < problems.Count; i++) ctx.Error("MorrowfangData: " + problems[i]);

            // ---- Combat rows
            WriteAttackCatalog(ctx);

            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Every Morrowfang attack as a Combat catalog row, written as JSON in the schema AttackDefinition.Apply consumes.
        ///
        /// The .asset files are NOT generated, and deliberately so. ONE blocker owns that now:
        ///   V-7 requires a HitShapeTrack for any attack with active windows, and Morrowfang has no clips to bake from
        ///   yet (the art agent owns them). A synthesised track written to disk would be a placeholder presented as done,
        ///   and the shipping validator would wave it through as finished data. That refusal stands.
        ///
        /// The SECOND blocker this comment used to claim is gone, and saying otherwise cost a Wave D lane its time:
        /// AttackValidator.IdPattern is ^[a-z]+(\.[a-z0-9_]+)+$ and has allowed underscores since 4b29e5c. Verified
        /// against AttackValidator.cs:15 and SHARED_CONTRACTS §4 on 2026-09-20; all 20 Morrowfang step ids match it, so
        /// the V-18 count this method used to warn about is now structurally zero and the warning has been deleted rather
        /// than left standing for a condition that can no longer occur.
        ///
        /// Runtime is not blocked by either: MorrowfangAttackDefinitions builds the same rows in memory from the same
        /// table, with per-shape synthesized placeholder geometry, so the fight works while the assets stay unwritten.
        /// </summary>
        private static void WriteAttackCatalog(ContentContext ctx)
        {
            CatalogFile file = new CatalogFile { schema = CatalogFile.Schema, source = "Docs/MASTER_PROMPT.txt §16.5–§16.7; Docs/BALANCE.md §7.1; Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangAttackTable.cs" };
            List<CatalogAttack> attacks = new List<CatalogAttack>(24);
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            for (int i = 0; i < rows.Length; i++)
                for (int s = 0; s < rows[i].Steps.Length; s++)
                    attacks.Add(RowFor(rows[i], rows[i].Steps[s]));
            file.attacks = attacks.ToArray();

            string json = JsonUtility.ToJson(file, true);
            string full = Path.Combine(Application.dataPath, AttacksJsonPath.Substring("Assets/".Length).Replace('/', Path.DirectorySeparatorChar));
            bool existed = File.Exists(full);
            File.WriteAllText(full, json);
            AssetDatabase.ImportAsset(AttacksJsonPath);
            ctx.Add(AttacksJsonPath, (existed ? "updated" : "created") + " (" + attacks.Count + " boss attack rows)");

            ctx.Warn("MorrowfangData: boss AttackDefinition assets need a baked HitShapeTrack (V-7) and Morrowfang has no clips yet; "
                + "boss hit geometry is a per-attack SYNTHESIZED placeholder built at runtime by MorrowfangAttackDefinitions (D-7) "
                + "and nothing is written to disk that a validator could mistake for finished data. See shared-contract request 2.");
        }

        private static CatalogAttack RowFor(MorrowfangBranch branch, MorrowfangStep step)
        {
            CatalogAttack a = new CatalogAttack
            {
                id = step.AttackId,
                name = step.AttackId,
                debugName = step.AttackId.ToUpperInvariant(),
                owner = "Boss",
                bossId = MorrowfangIds.BossId,
                weapon = "",
                category = "Boss",
                clip = ClipNameFor(step.AttackId),
                windUpEnd = step.TellSeconds,
                trackingStart = 0f,
                trackingEnd = Mathf.Max(0f, step.TellSeconds - step.Tracking.LockLeadSecondsBeforeTellEnd),
                correctionCap = step.Tracking.ActiveCorrectionCapDegrees,
                sweepTracking = step.Tracking.SweepAroundBody,
                recoveryEnd = step.TellSeconds + step.ActiveEndSeconds + Mathf.Max(step.RecoverySeconds, 0.02f),
                turnRate = step.Tracking.AcquisitionDegreesPerSecond,
                damage = step.Damage,
                breakDamage = 0f,                              // bosses deal no Break to the player (D-009: no player Break meter)
                guardPressure = step.GuardPressure,
                perfectGuardBreak = step.PerfectGuardBreak,
                interruptClass = step.InterruptClass.ToString(),
                damageClass = step.DamageClass.ToString(),
                punishClass = branch.Punish.ToString(),
                deflectable = step.Deflectable.ToString(),
                unguardable = !step.Guardable,
                accessibilityCue = step.AccessibilityCueId,
                notes = branch.Purpose + " | tell: " + branch.TellReads + " | recovery: " + step.RecoveryReads,
            };
            // Wave F (F-5). The export used to leave knockback, hitStop, impulse and impulseCategory at their struct
            // defaults, so every row in this file read `knockback {0,0}, hitStop 0, impulse 0` while the SAME table
            // compiled non-zero values into the fight through MorrowfangAttackDefinitions. A read-only audit took the
            // file at its word and concluded the boss could not knock the player back at all. It could; the CONTRACT
            // EXPORT was the thing that was empty. It carries the real derived numbers now, from the same
            // ImpactProfile the runtime uses, so the two can no longer disagree.
            ImpactProfile impact = ImpactProfile.ForStep(step.GuardPressure, step.InterruptClass, step.DamageClass);
            a.knockback = new CatalogKnockback
            {
                metres = impact.KnockbackMetres,
                seconds = impact.KnockbackSeconds,
                direction = KnockbackDirection.AwayFromAttacker.ToString(),
            };
            a.hitStop = impact.HitStopSeconds;
            a.impulse = impact.CameraImpulse;
            a.impulseCategory = impact.ImpulseCategory;
            a.active = new[]
            {
                new CatalogWindow
                {
                    start = step.TellSeconds + step.ActiveStartSeconds,
                    end = step.TellSeconds + step.ActiveEndSeconds,
                    shapeSet = 0, damageScale = 1f, breakScale = 1f, newInstance = false, skipIfParentHit = false,
                },
            };
            // WAVE H / H4. This block used to read `forward = DistanceMetres` for every kind. DistanceMetres is
            // authored ONLY for Lunge, Rush and Retreat, so a Pounce (4.5-11 m) and an Arc (3.5 m radius over 225
            // degrees) both exported 0.00 metres of travel - and root nearly reported "a pounce that travels zero
            // metres" from this file. Wave F fixed the same export silently zeroing knockback, hitStop and impulse.
            // MorrowfangMotion.PlanarDisplacement now decomposes every MorrowfangMotionKind exactly; see its comment.
            float lateral, forward;
            step.Motion.PlanarDisplacement(out lateral, out forward);
            a.motion = new CatalogMotion
            {
                forward = forward,
                lateral = lateral,
                start = step.TellSeconds + step.Motion.StartSecondsAfterTell,
                end = step.TellSeconds + step.Motion.EndSecondsAfterTell,
            };
            // The kind, and whatever the linear pair cannot carry, go in the arc block rather than being lost: a reader
            // that sees `arc.kind == "pounce"` knows `motion.forward` is the leap's FLOOR and that the band is here.
            a.arc = new CatalogArc
            {
                kind = step.Motion.Kind.ToString().ToLowerInvariant(),
                startYaw = 0f,
                endYaw = step.Motion.Kind == MorrowfangMotionKind.Arc ? step.Motion.ArcDegrees : 0f,
                radialMetres = step.Motion.Kind == MorrowfangMotionKind.Arc ? step.Motion.ArcRadiusMetres
                    : (step.Motion.Kind == MorrowfangMotionKind.Pounce ? step.Motion.MaxTargetMetres : 0f),
            };
            List<CatalogCue> audio = new List<CatalogCue>(2);
            if (!string.IsNullOrEmpty(step.AudioCueId)) audio.Add(new CatalogCue { time = 0f, cue = step.AudioCueId });
            a.audio = audio.ToArray();
            List<CatalogCue> vfx = new List<CatalogCue>(2);
            if (!string.IsNullOrEmpty(step.VfxCueId)) vfx.Add(new CatalogCue { time = 0f, cue = step.VfxCueId });
            if (!string.IsNullOrEmpty(step.FloorCueId) && step.FloorCueId != step.VfxCueId) vfx.Add(new CatalogCue { time = 0f, cue = step.FloorCueId });
            a.vfx = vfx.ToArray();
            List<string> tags = new List<string> { "morrowfang", "p" + branch.Phase };
            if (step.ProjectileCount > 0) tags.Add("projectiles:" + step.ProjectileCount);
            if (step.Motion.StaggersOnWall) tags.Add("wall-stagger");
            // Machine-readable motion truth, so a grep answers "how far does this step actually move the boss".
            tags.Add("motion:" + step.Motion.Kind.ToString().ToLowerInvariant());
            tags.Add("travel:" + step.Motion.PathLengthMetres.ToString("0.00") + "m");
            if (step.Motion.TravelIsARange)
                tags.Add("travel-band:" + step.Motion.MinTargetMetres.ToString("0.00") + "-" + step.Motion.MaxTargetMetres.ToString("0.00") + "m");
            if (step.Motion.Kind == MorrowfangMotionKind.Arc)
                tags.Add("arc:" + step.Motion.ArcDegrees.ToString("0") + "deg@" + step.Motion.ArcRadiusMetres.ToString("0.00") + "m");
            if (step.PreMotion != null)
            {
                // The frenzy's backward retreat lives in PreMotion, runs inside an authored gap, and had no
                // representation in this file at all - a 2.5 m displacement the export did not mention.
                tags.Add("premotion:" + step.PreMotion.Kind.ToString().ToLowerInvariant()
                    + ":" + step.PreMotion.PathLengthMetres.ToString("0.00") + "m@"
                    + step.PreMotion.StartSecondsAfterTell.ToString("0.00") + ".." + step.PreMotion.EndSecondsAfterTell.ToString("0.00") + "s");
            }
            if (step.Tracking.LeadsTargetByWindUpDrift) tags.Add("leads-wind-up-drift");
            if (branch.TellStride) tags.Add("tell-stride:stop-" + branch.TellStrideStopMetres.ToString("0.00") + "m");
            tags.Add("rest-odds:" + branch.RestOdds);
            a.qaTags = tags.ToArray();
            return a;
        }

        /// <summary>
        /// The clip name each attack expects, per SHARED_CONTRACTS §13's naming rule (subject `morrowfang`, lowercase
        /// snake). This is the RIG/CLIP CONTRACT the art agent builds against; nothing else in this fight names clips.
        /// </summary>
        public static string ClipNameFor(string attackId)
        {
            int first = attackId.IndexOf('.');
            int second = first < 0 ? -1 : attackId.IndexOf('.', first + 1);
            string leaf = second < 0 ? attackId : attackId.Substring(second + 1);
            return MorrowfangIds.BossId + "_" + leaf;
        }
    }
}
