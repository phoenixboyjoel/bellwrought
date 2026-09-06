// Bellwrought.Presentation.Editor — [ContentGenerator(200)]: one pooled VfxCue prefab per VfxKind (Art/VFX/Prefabs/vfx_<kind>.prefab),
// the shared unlit particle/line materials, and Art/VFX/VfxLibrary.asset (kind → prefab, prewarm, max). Shapes follow A5 §6.1 /
// D-016: small, readable, no screen-space element, nothing below y = 0.05 m over the feet, rings are thin lines, flash layers are
// flagged so reduced-flash scales them (VfxCue.systemIsFlash). Placeholder art: primitives + default particle billboards.
using System.Collections.Generic;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Presentation.Editor
{
    public static class VfxPrefabGenerator
    {
        private struct Spec
        {
            public VfxKind Kind;
            public float Lifetime;
            public Color Tint;
            public int Burst;
            public float Speed;
            public float Size;
            public float ParticleLife;
            public bool Flash;
            public bool Ring;
            public float RingStart;
            public float RingEnd;
            public int RingMissing;
            public int Prewarm;
            public int Max;
        }

        // Colours from the A5 palette bands: contact pale iron, perfect guard cyan, break brass, toll ember, telegraph cue core ≥ 0.75.
        private static readonly Color PaleIron = new Color(0.79f, 0.82f, 0.85f, 1f);
        private static readonly Color Cyan = new Color(0.85f, 0.98f, 1f, 1f);
        private static readonly Color Brass = new Color(0.78f, 0.62f, 0.30f, 1f);
        private static readonly Color Ember = new Color(0.56f, 0.23f, 0.16f, 1f);
        private static readonly Color Bone = new Color(0.85f, 0.80f, 0.70f, 1f);
        private static readonly Color CueCore = new Color(0.96f, 0.93f, 0.84f, 1f);
        private static readonly Color Dust = new Color(0.55f, 0.50f, 0.44f, 1f);

        private static Spec[] Specs()
        {
            return new[]
            {
                S(VfxKind.ContactLight, 0.25f, PaleIron, 10, 2.5f, 0.06f, 0.20f, true, false, 0f, 0f, 0, 8, 24),
                S(VfxKind.ContactHeavy, 0.35f, PaleIron, 18, 3.5f, 0.08f, 0.28f, true, false, 0f, 0f, 0, 4, 12),
                S(VfxKind.GuardImpact, 0.12f, PaleIron, 12, 3.0f, 0.05f, 0.12f, true, false, 0f, 0f, 0, 4, 12),
                S(VfxKind.PerfectGuardRing, 0.25f, Cyan, 0, 0f, 0f, 0f, false, true, 0.6f, 1.1f, 0, 2, 6),
                S(VfxKind.BreakBurst, 0.6f, Brass, 24, 2.0f, 0.10f, 0.55f, false, true, 0.4f, 1.6f, 0, 2, 4),
                S(VfxKind.TollThreshold, 0.5f, Ember, 0, 0f, 0f, 0f, false, true, 0.5f, 0.75f, 0, 2, 4),
                S(VfxKind.DodgeDust, 0.4f, Dust, 8, 1.2f, 0.12f, 0.35f, false, false, 0f, 0f, 0, 4, 8),
                S(VfxKind.PhialHeal, 0.5f, Bone, 6, 0.6f, 0.06f, 0.45f, false, false, 0f, 0f, 0, 1, 3),
                S(VfxKind.ArtCue, 0.6f, Bone, 8, 1.0f, 0.07f, 0.45f, true, true, 0.5f, 0.9f, 0, 1, 3),
                S(VfxKind.ChargedCue, 0.5f, PaleIron, 0, 0f, 0f, 0f, false, true, 0.4f, 0.9f, 0, 1, 3),
                S(VfxKind.TelegraphRing, 0.6f, CueCore, 0, 0f, 0f, 0f, false, true, 0.8f, 1.6f, 0, 4, 12),
                S(VfxKind.TelegraphBrokenRing, 0.6f, CueCore, 0, 0f, 0f, 0f, false, true, 0.8f, 1.6f, 3, 4, 12),
                // Held on the broken boss for the whole punish window: a brass ring with three segments missing, the
                // same broken-ring language as the undeflectable tell. Lifetime covers the longest window in BALANCE
                // (2.4 s) plus slack; CombatVfxBinder ends it on BreakEnded.
                S(VfxKind.BreakRing, 3.2f, Brass, 0, 0f, 0f, 0f, false, true, 1.05f, 1.25f, 3, 1, 2),
            };
        }

        /// <summary>Height every ring line sits at so it never z-fights the arena floor (A5 §6.1 keeps FX above 0.05 m).</summary>
        public const float RingClearanceMetres = 0.06f;

        private static Spec S(VfxKind kind, float life, Color tint, int burst, float speed, float size, float plife, bool flash, bool ring, float r0, float r1, int missing, int prewarm, int max)
        {
            Spec s = new Spec
            {
                Kind = kind, Lifetime = life, Tint = tint, Burst = burst, Speed = speed, Size = size, ParticleLife = plife, Flash = flash,
                Ring = ring, RingStart = r0, RingEnd = r1, RingMissing = missing, Prewarm = prewarm, Max = max,
            };
            return s;
        }

        [ContentGenerator(200, Name = "VfxPrefabs")]
        public static void Generate(ContentContext ctx)
        {
            PresentationEditorPaths.EnsureFolder(PresentationEditorPaths.VfxFolder);
            PresentationEditorPaths.EnsureFolder(PresentationEditorPaths.VfxMaterialFolder);
            PresentationEditorPaths.EnsureFolder(PresentationEditorPaths.VfxPrefabFolder);

            Shader particleShader = PresentationEditorPaths.FindShader(ctx, "VfxPrefabs", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", "Sprites/Default");
            bool created;
            Material particleMat = PresentationEditorPaths.LoadOrCreateMaterial(PresentationEditorPaths.VfxParticleMaterialPath, particleShader, out created);
            if (particleMat != null) { ConfigureAdditive(particleMat); if (created) ctx.Add(PresentationEditorPaths.VfxParticleMaterialPath, "vfx particle material"); }
            Material lineMat = PresentationEditorPaths.LoadOrCreateMaterial(PresentationEditorPaths.VfxLineMaterialPath, particleShader, out created);
            if (lineMat != null) { ConfigureAdditive(lineMat); if (created) ctx.Add(PresentationEditorPaths.VfxLineMaterialPath, "vfx line material"); }

            Spec[] specs = Specs();
            List<VfxLibraryEntry> entries = new List<VfxLibraryEntry>(specs.Length);
            for (int i = 0; i < specs.Length; i++)
            {
                Spec s = specs[i];
                string path = PresentationEditorPaths.VfxPrefabFolder + "/vfx_" + VfxKinds.Name(s.Kind) + ".prefab";
                GameObject root = new GameObject("vfx_" + VfxKinds.Name(s.Kind));
                try
                {
                    VfxCue cue = root.AddComponent<VfxCue>();
                    cue.ConfigureKind(s.Kind, s.Lifetime, s.Tint);
                    List<ParticleSystem> systems = new List<ParticleSystem>(2);
                    List<bool> flashFlags = new List<bool>(2);
                    if (s.Burst > 0)
                    {
                        systems.Add(MakeBurst(root.transform, "Burst", s, particleMat, false));
                        flashFlags.Add(false);
                        if (s.Flash)
                        {
                            systems.Add(MakeBurst(root.transform, "Flash", s, particleMat, true));
                            flashFlags.Add(true);
                        }
                    }
                    cue.ConfigureSystems(systems.ToArray(), flashFlags.ToArray());
                    if (s.Ring)
                    {
                        GameObject ringGo = new GameObject("Ring");
                        ringGo.transform.SetParent(root.transform, false);
                        // Critic defect (VFX): rings rendered as ~120 deg arcs because the line z-fought the floor top at
                        // y = 0. Lift every ring clear of it; 0.06 m is the same clearance the burst systems already use.
                        ringGo.transform.localPosition = new Vector3(0f, RingClearanceMetres, 0f);
                        LineRenderer line = ringGo.AddComponent<LineRenderer>();
                        line.useWorldSpace = false;
                        line.loop = true;
                        line.widthMultiplier = 0.03f;
                        line.numCornerVertices = 2;
                        line.positionCount = 0;
                        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        line.receiveShadows = false;
                        line.startColor = s.Tint;
                        line.endColor = s.Tint;
                        if (lineMat != null) line.sharedMaterial = lineMat;
                        cue.ConfigureRing(line, s.RingStart, s.RingEnd, 48, s.RingMissing);
                    }
                    bool ok;
                    GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
                    if (!ok || saved == null) { ctx.Error("VfxPrefabs: SaveAsPrefabAsset failed for " + path); continue; }
                    VfxCue savedCue = saved.GetComponent<VfxCue>();
                    entries.Add(new VfxLibraryEntry { kind = s.Kind, prefab = savedCue, prewarm = s.Prewarm, maxSize = s.Max });
                    ctx.Add(path, "vfx prefab " + VfxKinds.Name(s.Kind) + " (" + systems.Count + " system(s)" + (s.Ring ? ", ring" : "") + ")");
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }

            VfxLibrary library = PresentationEditorPaths.LoadOrCreateAsset<VfxLibrary>(PresentationEditorPaths.VfxLibraryPath, out created);
            library.SetEntries(entries.ToArray());
            EditorUtility.SetDirty(library);
            ctx.Add(PresentationEditorPaths.VfxLibraryPath, (created ? "created" : "updated") + " vfx library (" + entries.Count + " kinds)");
        }

        private static ParticleSystem MakeBurst(Transform parent, string name, Spec s, Material mat, bool flash)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.06f, 0f); // never below y = 0.05 m over the feet (A5 §6.1)
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = flash ? 0.08f : s.ParticleLife;
            main.startSpeed = flash ? 0f : s.Speed;
            main.startSize = flash ? s.Size * 4f : s.Size;
            main.startColor = flash ? new Color(s.Tint.r, s.Tint.g, s.Tint.b, 0.6f) : s.Tint;
            main.gravityModifier = flash ? 0f : 0.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = flash ? 4 : s.Burst * 2 + 4;
            main.stopAction = ParticleSystemStopAction.None;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, flash ? 1 : s.Burst) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = flash ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            shape.radius = flash ? 0.01f : 0.05f;
            shape.angle = 35f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (mat != null) r.sharedMaterial = mat;
            return ps;
        }

        /// <summary>URP particle-unlit as an additive transparent (raw property setup; the shader GUI keywords are re-derived by URP on import).</summary>
        private static void ConfigureAdditive(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }
    }
}
