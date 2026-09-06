// Bellwrought.Combat.Editor — the Unity half of the hit-shape bake (F1-08, R-027, A3 §5.1, D-006).
//
// It samples each attack clip at 60 Hz on the real rig (player FBX + the equipped weapon FBX parented under Weapon_R
// with an identity local transform, exactly as PlayerPrefabGenerator builds the prefab), reads the weapon sockets
// (wpn_base / wpn_mid / wpn_tip / wpn_hook) in the player root frame — the same frame SimPoseInterpolator moves and
// HitShapeTrack stores — and hands them to Bellwrought.Combat.HitShapeBake, which turns them into the capsules
// HitDetection sweeps. The simulated contact tick and the rendered contact tick then agree because the two sweeps run
// on the same geometry, not because a threshold was widened.
//
// Runs inside the WeaponData content generator (order 100), before the synthesizer fills the gaps, so the generator's
// own report is the answer to "how many tracks are still placeholders". Chosen over a Blender-side export step
// because the thing that must match is what UNITY renders — the imported clip on the imported rig — and because it
// needs no new file in Art/Generated (clips.json stays byte-identical) and no Blender run to re-bake.
//
// Determinism: the bake is a function of the imported clip and the authored chain, never of the FBX file bytes
// (R-021: FBX export is not byte-reproducible). Same clip in, same track out.
//
// Safety: a clip that cannot be sampled, a socket the chain names that is not on the rig, or an attack whose sockets
// do not move across its own active window falls back to the synthesized placeholder and is REPORTED. A silently
// frozen or wrong capsule never ships.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Combat.Editor
{
    public static class HitShapeBaker
    {
        /// <summary>Rig socket the weapon rigs hang from (mirrors Bellwrought.Player.WeaponVisualBinder.SocketName; Combat may not reference Player).</summary>
        public const string WeaponSocketName = "Weapon_R";
        public const string PlayerModelPath = WeaponDataGenerator.PlayerArtRoot + "/unfinished/sk_unfinished.fbx";
        public const string WeaponArtRoot = "Assets/Bellwrought/Art/Generated/Weapons";
        public const string ClipsJsonPath = WeaponDataGenerator.PlayerArtRoot + "/clips.json";

        /// <summary>A baked capsule endpoint must land on its socket exactly; this is float slack, not a tolerance to tune.</summary>
        public const float SocketErrorEpsilon = 1e-4f;
        /// <summary>Total socket travel across an attack's active window below which the sample is treated as "the clip never played".</summary>
        public const float MinActiveTravelMetres = 1e-3f;
        /// <summary>Authored contact tick (clips.json) vs the attack timeline: warn only past this, so the inclusive/exclusive end convention is not 30 warnings.</summary>
        public const int ContactTickWarnTicks = 1;

        /// <summary>What one BakeAll pass did. The generator turns this into its report; nothing here logs on its own.</summary>
        public sealed class Report
        {
            public int Baked;
            public int NoShapes;
            public int Fallback;
            public float MaxSocketError;
            public int ContactMismatches;
            /// <summary>"&lt;attack id&gt;: &lt;reason&gt;" for every attack that fell back to a synthesized placeholder.</summary>
            public readonly List<string> Fallbacks = new List<string>();
            /// <summary>"&lt;attack id&gt;: clips.json says … but the timeline says …" for every contact-tick disagreement.</summary>
            public readonly List<string> ContactNotes = new List<string>();
        }

        /// <summary>One sampling rig: the player FBX under a root that stands in for the runtime player transform, holding one weapon.</summary>
        private sealed class Rig
        {
            public GameObject Root;
            public GameObject Visual;
            public string[] SocketNames = Array.Empty<string>();
            public Transform[] Sockets = Array.Empty<Transform>();
            public string Problem;
        }

        /// <summary>
        /// How the clip is posed onto the rig. AnimationMode is the documented editor path (A3 §5.1); AnimationClip
        /// .SampleAnimation is the fallback for a session where animation mode does not pose anything (batch mode).
        /// The mode is decided once per BakeAll pass by a probe, so every attack in a pass is sampled the same way.
        /// </summary>
        private enum SampleMode : byte { Undecided, AnimationMode, ClipSample, None }

        /// <summary>
        /// Bakes every attack in <paramref name="cat"/> that has a clip and hitting capsules; falls back to
        /// <see cref="HitShapeSynthesizer"/> for the rest. Called by WeaponDataGenerator instead of
        /// CatalogLoader.SynthesizeMissingTracks so the generator's counts are the truth about what shipped.
        /// </summary>
        public static Report BakeAll(CombatCatalog cat, Dictionary<string, WeaponDataGenerator.ClipInfo> clips, ContentContext ctx)
        {
            Report report = new Report();
            if (cat == null) return report;
            Dictionary<string, ClipContactRow> contactRows = ReadClipContacts(ctx);
            Dictionary<string, Rig> rigs = new Dictionary<string, Rig>(StringComparer.Ordinal);
            bool ownsAnimationMode = false;
            SampleMode mode = SampleMode.Undecided;
            try
            {
                try
                {
                    if (!AnimationMode.InAnimationMode())
                    {
                        AnimationMode.StartAnimationMode();
                        ownsAnimationMode = true;
                    }
                }
                catch (Exception ex)
                {
                    // A session that cannot enter animation mode is not a reason to fail the whole content pass:
                    // AnimationClip.SampleAnimation poses the same rig.
                    mode = SampleMode.ClipSample;
                    if (ctx != null) ctx.Warn("HitShapeBaker: animation mode is unavailable (" + ex.Message + "); sampling with AnimationClip.SampleAnimation");
                }
                for (int i = 0; i < cat.Attacks.Count; i++) BakeOne(cat, cat.Attacks[i], clips, contactRows, rigs, report, ctx, ref mode);
            }
            finally
            {
                try
                {
                    if (ownsAnimationMode && AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
                }
                catch (Exception ex)
                {
                    if (ctx != null) ctx.Warn("HitShapeBaker: leaving animation mode threw (" + ex.Message + ")");
                }
                foreach (KeyValuePair<string, Rig> pair in rigs)
                {
                    if (pair.Value != null && pair.Value.Root != null) UnityEngine.Object.DestroyImmediate(pair.Value.Root);
                }
            }
            return report;
        }

        private static void BakeOne(CombatCatalog cat, AttackDefinition def, Dictionary<string, WeaponDataGenerator.ClipInfo> clips,
            Dictionary<string, ClipContactRow> contactRows, Dictionary<string, Rig> rigs, Report report, ContentContext ctx, ref SampleMode mode)
        {
            if (def == null) return;
            WeaponDefinition weapon = cat.WeaponOf(def);

            // Attacks with nothing that can hit (dodge, phial, the two stances): an empty track is the honest answer and
            // is not a fallback. Same rule the synthesizer uses, so behaviour here is unchanged.
            if (HitShapeBake.HasNoShapes(def, weapon))
            {
                def.SetHitShapes(new HitShapeTrack(), def.ExpectedClipLength, def.ExpectedClipHash);
                report.NoShapes++;
                return;
            }

            WeaponDataGenerator.ClipInfo clip;
            if (string.IsNullOrEmpty(def.ClipName) || clips == null || !clips.TryGetValue(def.ClipName, out clip) || clip == null || clip.Clip == null)
            {
                FallBack(def, weapon, report, "clip '" + (def.ClipName ?? "") + "' is not imported under " + WeaponDataGenerator.PlayerArtRoot);
                return;
            }

            Rig rig = GetRig(weapon, rigs, ctx);
            if (rig == null || rig.Problem != null)
            {
                FallBack(def, weapon, report, rig != null ? rig.Problem : "no sampling rig");
                return;
            }

            int sampleCount = HitShapeBake.SampleCountFor(def);
            if (sampleCount <= 0)
            {
                FallBack(def, weapon, report, "attack timeline has no ticks");
                return;
            }

            if (mode == SampleMode.Undecided) mode = ResolveSampleMode(rig, clip.Clip, def, ctx);
            if (mode == SampleMode.None)
            {
                FallBack(def, weapon, report, "no editor clip sampler poses this rig (AnimationMode and AnimationClip.SampleAnimation both left it at rest)");
                return;
            }

            SocketMotion motion = Sample(rig, clip.Clip, sampleCount, mode);
            string problem;
            BakeOutcome outcome;
            HitShapeTrack track = HitShapeBake.Build(def, weapon, motion, clip.Name, out problem, out outcome);
            if (track == null || outcome != BakeOutcome.Baked)
            {
                FallBack(def, weapon, report, problem ?? "bake produced no track");
                return;
            }

            // The sockets must actually move across the window this attack hits in. A rig that never animated (clip
            // sampling unavailable in this editor session) would otherwise bake a frozen weapon that hits nothing —
            // or everything — with no error anywhere.
            float travel = ActiveTravel(track, def);
            if (travel < MinActiveTravelMetres)
            {
                FallBack(def, weapon, report, "clip '" + clip.Name + "' produced " + travel.ToString("0.#####") +
                    " m of socket travel across the active window (the clip did not sample; AnimationMode unavailable?)");
                return;
            }

            float error = HitShapeBake.MaxSocketError(track, weapon, motion);
            if (error > SocketErrorEpsilon)
            {
                FallBack(def, weapon, report, "baked capsules are " + error.ToString("0.#####") + " m off their sockets (bake is wrong; refusing it)");
                return;
            }
            if (error > report.MaxSocketError) report.MaxSocketError = error;

            def.SetHitShapes(track, clip.Length, AttackValidator.ComputeClipHash(clip.Name, clip.Length, clip.FrameRate, clip.CurveCount));
            report.Baked++;
            CrossCheckContactTicks(def, clip.Name, contactRows, report);
        }

        private static void FallBack(AttackDefinition def, WeaponDefinition weapon, Report report, string reason)
        {
            def.SetHitShapes(HitShapeSynthesizer.Synthesize(def, weapon), def.ExpectedClipLength, def.ExpectedClipHash);
            report.Fallback++;
            report.Fallbacks.Add(def.Id + ": " + reason);
        }

        /// <summary>Largest endpoint travel of any capsule between consecutive ticks of the attack's active span.</summary>
        private static float ActiveTravel(HitShapeTrack track, AttackDefinition def)
        {
            AttackTicks t = def.Ticks;
            int from = t.FirstActiveStart > 0 ? t.FirstActiveStart - 1 : 0;
            int to = t.LastActiveEnd;
            if (to <= from) return 0f;
            float total = 0f;
            for (int tick = from; tick < to; tick++)
            {
                for (int c = 0; c < track.ChainLength; c++)
                {
                    Capsule p, n; ContactBand band;
                    if (!track.TryGetLocal(tick, c, out p, out band)) continue;
                    if (!track.TryGetLocal(tick + 1, c, out n, out band)) continue;
                    total += CapsuleMath.MaxEndpointTravel(in p, in n);
                }
            }
            return total;
        }

        /// <summary>Samples the clip at every tick and reads the weapon sockets in the rig root's frame.</summary>
        private static SocketMotion Sample(Rig rig, AnimationClip clip, int sampleCount, SampleMode mode)
        {
            SocketMotion motion = new SocketMotion(rig.SocketNames, sampleCount);
            Transform root = rig.Root.transform;
            float length = clip.length;
            for (int tick = 0; tick < sampleCount; tick++)
            {
                float time = tick * Sim.FixedDelta;
                if (time > length) time = length;      // a state that outlives its clip holds the final pose, as the track does
                Pose(rig, clip, time, mode);
                for (int s = 0; s < rig.Sockets.Length; s++)
                {
                    Transform socket = rig.Sockets[s];
                    if (socket == null) continue;
                    motion.Set(tick, s, root.InverseTransformPoint(socket.position));
                }
            }
            return motion;
        }

        private static void Pose(Rig rig, AnimationClip clip, float time, SampleMode mode)
        {
            if (mode == SampleMode.ClipSample)
            {
                clip.SampleAnimation(rig.Visual, time);
                return;
            }
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(rig.Visual, clip, time);
            AnimationMode.EndSampling();
        }

        /// <summary>
        /// Picks the sampler once per pass by posing one real attack clip at the two ends of its own active window and
        /// checking that a socket actually moved. Without this, a session where the editor sampler poses nothing would
        /// bake a frozen weapon at every tick and nothing would say so.
        /// </summary>
        private static SampleMode ResolveSampleMode(Rig rig, AnimationClip clip, AttackDefinition def, ContentContext ctx)
        {
            AttackTicks t = def.Ticks;
            float a = t.FirstActiveStart * Sim.FixedDelta;
            float b = t.LastActiveEnd * Sim.FixedDelta;
            if (clip.length > 0f)
            {
                if (a > clip.length) a = clip.length;
                if (b > clip.length) b = clip.length;
            }
            if (Moves(rig, clip, a, b, SampleMode.AnimationMode)) return SampleMode.AnimationMode;
            if (Moves(rig, clip, a, b, SampleMode.ClipSample))
            {
                if (ctx != null) ctx.Warn("HitShapeBaker: AnimationMode posed nothing in this session; sampling with AnimationClip.SampleAnimation instead");
                return SampleMode.ClipSample;
            }
            if (ctx != null) ctx.Error("HitShapeBaker: neither AnimationMode nor AnimationClip.SampleAnimation poses '" + clip.name +
                "' on the rig; no attack can be baked and every track falls back to the arc-swept placeholder");
            return SampleMode.None;
        }

        /// <summary>True when posing the clip at two times actually moves a socket. A sampler that throws counts as "no".</summary>
        private static bool Moves(Rig rig, AnimationClip clip, float timeA, float timeB, SampleMode mode)
        {
            try
            {
                Transform root = rig.Root.transform;
                int n = rig.Sockets.Length;
                Vector3[] first = new Vector3[n];
                Pose(rig, clip, timeA, mode);
                for (int s = 0; s < n; s++) first[s] = rig.Sockets[s] != null ? root.InverseTransformPoint(rig.Sockets[s].position) : Vector3.zero;
                Pose(rig, clip, timeB, mode);
                for (int s = 0; s < n; s++)
                {
                    if (rig.Sockets[s] == null) continue;
                    if ((root.InverseTransformPoint(rig.Sockets[s].position) - first[s]).magnitude > MinActiveTravelMetres) return true;
                }
                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>The sampling rig for a weapon, built once per BakeAll pass.</summary>
        private static Rig GetRig(WeaponDefinition weapon, Dictionary<string, Rig> rigs, ContentContext ctx)
        {
            string key = weapon != null ? weapon.Id : "";
            Rig rig;
            if (rigs.TryGetValue(key, out rig)) return rig;
            rig = BuildRig(weapon, ctx);
            rigs[key] = rig;
            return rig;
        }

        private static Rig BuildRig(WeaponDefinition weapon, ContentContext ctx)
        {
            Rig rig = new Rig();
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPath);
            if (model == null)
            {
                rig.Problem = "player art " + PlayerModelPath + " is not imported";
                return rig;
            }
            // The frame the track is stored in: the transform SimPoseInterpolator moves at runtime (position = SimPosition,
            // rotation = yaw only). The FBX sits at an identity local transform under it, exactly as the prefab has it.
            rig.Root = new GameObject("bw_hitshape_bake_root");
            rig.Root.hideFlags = HideFlags.HideAndDontSave;
            rig.Root.transform.position = Vector3.zero;
            rig.Root.transform.rotation = Quaternion.identity;
            rig.Root.transform.localScale = Vector3.one;
            rig.Visual = UnityEngine.Object.Instantiate(model);
            rig.Visual.name = "Visual";
            rig.Visual.transform.SetParent(rig.Root.transform, false);
            // AnimationClip.SampleAnimation needs an Animator on the sampled root; the prefab generator makes the same
            // guarantee for the runtime rig.
            if (rig.Visual.GetComponent<Animator>() == null) rig.Visual.AddComponent<Animator>();

            Transform socketRoot = FindByName(rig.Visual.transform, WeaponSocketName);
            if (socketRoot == null)
            {
                rig.Problem = "the player rig has no '" + WeaponSocketName + "' bone (sk_unfinished.fbx.export.json 'sockets')";
                return rig;
            }
            if (weapon == null || string.IsNullOrEmpty(weapon.ArtSubject))
            {
                rig.Problem = "weapon has no art subject";
                return rig;
            }
            string weaponPath = WeaponArtRoot + "/" + weapon.ArtSubject + "/sk_" + weapon.ArtSubject + ".fbx";
            GameObject weaponModel = AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath);
            if (weaponModel == null)
            {
                rig.Problem = "weapon art " + weaponPath + " is not imported";
                return rig;
            }
            GameObject weaponInstance = UnityEngine.Object.Instantiate(weaponModel);
            weaponInstance.name = "sk_" + weapon.ArtSubject;
            weaponInstance.transform.SetParent(socketRoot, false);
            weaponInstance.transform.localPosition = Vector3.zero;
            weaponInstance.transform.localRotation = Quaternion.identity;
            weaponInstance.transform.localScale = Vector3.one;
            Animator weaponAnimator = weaponInstance.GetComponent<Animator>();
            if (weaponAnimator != null) weaponAnimator.enabled = false;   // the weapon is posed by the hand, never by its own Animator

            // Every socket the chain names, resolved under Weapon_R the way B6's WeaponSocketLocator resolves it at
            // runtime: hierarchy order, first match wins. Only the equipped weapon is on this rig, so it is unambiguous.
            List<string> names = new List<string>(4);
            for (int c = 0; c < weapon.ChainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                if (!string.IsNullOrEmpty(link.fromSocket) && !names.Contains(link.fromSocket)) names.Add(link.fromSocket);
                if (!string.IsNullOrEmpty(link.toSocket) && !names.Contains(link.toSocket)) names.Add(link.toSocket);
            }
            rig.SocketNames = names.ToArray();
            rig.Sockets = new Transform[rig.SocketNames.Length];
            Transform[] all = socketRoot.GetComponentsInChildren<Transform>(true);
            List<string> missing = null;
            for (int s = 0; s < rig.SocketNames.Length; s++)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (!string.Equals(all[i].name, rig.SocketNames[s], StringComparison.Ordinal)) continue;
                    rig.Sockets[s] = all[i];
                    break;
                }
                if (rig.Sockets[s] != null) continue;
                if (missing == null) missing = new List<string>(2);
                missing.Add(rig.SocketNames[s]);
            }
            if (missing != null)
            {
                rig.Problem = "socket(s) " + string.Join(", ", missing.ToArray()) + " are not on " + weaponPath +
                    " under " + WeaponSocketName + " (the chain in attacks.json names them)";
                return rig;
            }
            if (ctx != null && ctx.Verbose) Debug.Log("[Content] HitShapeBaker: sampling rig for " + weapon.Id + " (" + rig.SocketNames.Length + " sockets)");
            return rig;
        }

        private static Transform FindByName(Transform root, string name)
        {
            if (root == null) return null;
            if (string.Equals(root.name, name, StringComparison.Ordinal)) return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (string.Equals(all[i].name, name, StringComparison.Ordinal)) return all[i];
            return null;
        }

        /// <summary>clips.json contact rows by clip name; empty when the art is not delivered.</summary>
        private static Dictionary<string, ClipContactRow> ReadClipContacts(ContentContext ctx)
        {
            if (ctx == null) return new Dictionary<string, ClipContactRow>(StringComparer.Ordinal);
            string path = Path.Combine(ctx.ProjectRoot, ClipsJsonPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) return new Dictionary<string, ClipContactRow>(StringComparer.Ordinal);
            try
            {
                return ClipContactTable.Parse(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                ctx.Warn("HitShapeBaker: " + ClipsJsonPath + " could not be read (" + ex.Message + "); contact ticks were not cross-checked");
                return new Dictionary<string, ClipContactRow>(StringComparer.Ordinal);
            }
        }

        /// <summary>
        /// F1-08 cross-check: the art's authored contact window (clips.json) against the attack timeline the sim runs.
        /// clips.json bounds are inclusive (its own "tickRule"), the timeline's end is exclusive, so a 1-tick difference
        /// on the end is the convention and only larger gaps are reported.
        /// </summary>
        private static void CrossCheckContactTicks(AttackDefinition def, string clipName, Dictionary<string, ClipContactRow> rows, Report report)
        {
            ClipContactRow row;
            if (rows == null || !rows.TryGetValue(clipName, out row) || !row.HasContact) return;
            AttackTicks t = def.Ticks;
            int startDelta = row.ContactTick - t.FirstActiveStart;
            int endDelta = row.ContactEndTick >= 0 ? row.ContactEndTick - t.LastActiveEnd : 0;
            if (startDelta > ContactTickWarnTicks || startDelta < -ContactTickWarnTicks ||
                endDelta > ContactTickWarnTicks || endDelta < -ContactTickWarnTicks)
            {
                report.ContactMismatches++;
                report.ContactNotes.Add(def.Id + ": clips.json contact [" + row.ContactTick + ", " + row.ContactEndTick +
                    "] vs timeline active [" + t.FirstActiveStart + ", " + t.LastActiveEnd + ")");
            }
        }
    }
}
