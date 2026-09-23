// Bellwrought.Presentation.Editor — the sky and the distance for both rooms (R-043, Wave E lane E5).
//
// THE PROBLEM, measured by E1 rather than asserted. At D-024a's pose the camera sits 2.24 m above the player's feet
// and the top of the frame is 21.8 deg above horizontal at rest (34-41% of the frame) and 48.8 deg at the look-up
// limit (79-84%). There was nothing up there: the cloister had `RenderSettings.skybox = null` and photographed as flat
// (0.192, 0.302, 0.475); the Courtyard carried Unity's built-in Default-Skybox and photographed as a clear noon sky
// with a sun disc. E1 also measured what a wall would have to be to hide the horizon from the centre of each room —
// 8.8 m in the Courtyard (it is 1.05 m) and 9.2 m in the cloister (it is 3.6 m) — and that at the look-up limit NO
// wall height works at all.
//
// THE DECISION, and why it is a world decision and not a shader setting.
//
// Section 16.3 authors the Courtyard's wall LOW on purpose: "it reads as a boundary, never as a wall you fight
// against", and 22% of the ring is deliberately missing. Raising it to 8.8 m would delete that authored read to solve
// a camera problem, and it would still fail the moment the player looked up. So the answer is a horizon, not a box:
//
//   * The Courtyard of the First Toll stands on a height above a dead bell-city. Over the broken ring you see the
//     city's towers on the horizon — every one of them a bell-house, none of them ringing. That is WHY the wall is low
//     and why it is broken: the boundary is an edge and a view, not a cage, and the thing you are fighting in front of
//     is the reason the whole place is quiet.
//   * The Unrung Cloister is inside that same city — it is one of those buildings, seen from within. Over its 3.6 m
//     wall you see the priory it belongs to: a nearer, taller band of roofline and one broken bell-tower, close enough
//     to read as a building you are standing in rather than a skyline you are looking at.
//
// So the two rooms become one world, and the hub is inside the thing the arena looks out at. Section 11.6's colour
// language ("old brass and sickly amber") is the sky: a slate zenith burning down through brass to a sickly amber
// horizon glow on the key light's bearing. The cloister gets the same sky one stop cooler and dimmer, because it is
// the quiet room and the courtyard is the lit one.
//
// The backdrop is REAL GEOMETRY, not a painted band, because a painted band has no parallax and the camera now orbits
// 360 deg around the player. It is deliberately:
//   * collider-free and on the Default layer — NOT ArenaSolid, which would put 100 m of fake wall in front of
//     `BossPerception.HasLineOfSight` (R-042's gate casts against ArenaSolid) and in front of every motor sweep;
//   * shadow-casting off, so a 90 m ring of towers never enters the shadow cascades;
//   * outside the camera's reachable envelope (max 6.5 m from a pivot inside the room) by more than an order of
//     magnitude, and inside the rig's 200 m far clip;
//   * beyond the outline's 20 m fade, so it never draws a line and never reads as near geometry;
//   * laid out by a deterministic hash, so it is generated content that regenerates identically, never hand-authored.
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Presentation.Editor
{
    /// <summary>Which room's sky and distance to author. The two share a shader and a palette family, not values.</summary>
    public enum SkyRoom
    {
        /// <summary>The Courtyard of the First Toll: on a height, looking out over a dead bell-city.</summary>
        Courtyard = 0,
        /// <summary>The Unrung Cloister: inside the priory, looking up past its own roofline.</summary>
        Cloister = 1,
    }

    public static class SkyGenerator
    {
        public const string ShaderName = "Bellwrought/Skybox";
        /// <summary>Loaded BY PATH, not by name: Shader.Find does not see a shader first imported in the same batch run.</summary>
        public const string ShaderPath = "Assets/Bellwrought/Art/VFX/Shaders/Skybox.shader";
        public const string MaterialFolder = "Assets/Bellwrought/Art/VFX/Sky";
        public const string CourtyardSkyPath = MaterialFolder + "/m_sky_courtyard.mat";
        public const string CloisterSkyPath = MaterialFolder + "/m_sky_cloister.mat";
        public const string CourtyardSilhouettePath = MaterialFolder + "/m_backdrop_courtyard.mat";
        public const string CloisterSilhouettePath = MaterialFolder + "/m_backdrop_cloister.mat";

        // ---- backdrop placement. Both radii are far outside anything the camera can reach (6.5 m from a pivot inside
        // the room) and well inside CameraRigBuilder.FarClip = 200 m.
        /// <summary>The bell-city ring, seen over the Courtyard's 1.05 m broken wall.</summary>
        public const float CourtyardRingRadius = 88f;
        /// <summary>The priory roofline, seen over the cloister's 3.6 m wall. Nearer, so it reads as the building you are in.</summary>
        public const float CloisterRingRadius = 34f;

        // ---- Where the band sits in the frame, derived rather than eyeballed. An object of top height Ht at ring
        // radius R subtends atan((Ht - eye) / R) above the horizon, and the horizon itself sits at the camera's own
        // pitch above frame centre. Working at E1's resting poses:
        //
        //   Courtyard (eye 2.24 m, pitch 7.2 deg down, FOV 58): its own 1.05 m wall at 12.5 m tops out 5.4 deg BELOW
        //   the horizon, so nothing of the room obstructs the band. Rooflines 4.6-7.2 m read 1.5-3.2 deg up (frame
        //   rows ~361-390 of 1080) and towers 10.5-15.0 m read 5.4-8.3 deg (rows ~270-322), against a horizon at row
        //   ~406. So the skyline occupies roughly 130 rows immediately under the sky, which is a distance you can read
        //   without it ever competing with the boss.
        //
        //   Cloister (eye 2.49 m, pitch 9.5 deg down, FOV 60): its 3.6 m wall at 13.45 m tops out 4.7 deg ABOVE the
        //   horizon and the architrave ring runs 10.7-12.8 deg, leaving a 6 deg slot of open sky between them. The
        //   priory band is authored INTO that slot - rooflines 6.2-7.6 m at 34 m read 6.2-8.6 deg - with towers at
        //   8.6-11.0 m (10.3-14.3 deg) rising past the architrave, so the cloister reads as a building inside a city
        //   rather than a lid with a gap in it.
        public const float CourtyardRooflineTopMin = 4.6f;
        public const float CourtyardRooflineTopMax = 7.2f;
        public const float CourtyardTowerTopMin = 10.5f;
        public const float CourtyardTowerTopMax = 15.0f;
        public const float CloisterRooflineTopMin = 6.2f;
        public const float CloisterRooflineTopMax = 7.6f;
        public const float CloisterTowerTopMin = 8.6f;
        public const float CloisterTowerTopMax = 11.0f;
        /// <summary>Every mass is sunk to here, so its base edge is never in frame and the band reads as land, not props.</summary>
        public const float BackdropBaseY = -14f;

        // ---- §11.6 "old brass and sickly amber", as a sky.
        //
        // THESE ARE DISPLAY VALUES, NOT LINEAR ONES, and it is worth writing down because the project is in Linear
        // colour space and it is easy to conclude the opposite. A ShaderLab property declared `Color` carries an
        // is-colour flag, so Unity gamma-to-linear converts whatever `Material.SetColor` hands it before upload and
        // the frame buffer converts back on store. The round trip is exact: `OutlineRendererFeature`'s authored
        // (0.04, 0.035, 0.03) photographs at byte (10, 9, 8) in both rooms, which is how this lane identified the
        // black floor in the first place. So a value here is the sRGB byte / 255 you will measure in a still.
        private static readonly Color CourtyardZenith = new Color(0.050f, 0.054f, 0.072f, 1f);
        private static readonly Color CourtyardHorizon = new Color(0.290f, 0.216f, 0.106f, 1f);
        private static readonly Color CourtyardBelow = new Color(0.030f, 0.026f, 0.022f, 1f);

        // WAVE H (H5). The Courtyard glow was (0.460, 0.285, 0.086) at _Exposure 1 — byte (117, 73, 22), saturation
        // 0.81, linear peak 0.086. It was the brightest thing in the sky and the sky was still DARKER THAN THE GROUND
        // in every one of the 22 stills H-A2 measured. The measured frame had 0 % of pixels above byte 192 and 95 %
        // below byte 94: not dark, NARROW. A frame with no highlight has nothing for its darks to be dark against.
        //
        // The fix is not a grade. Grading cannot invent a value that was never written, and the arena's brightest
        // authored albedo (the wax band, linear 0.475) cannot exceed 1.0 under any light rig — RESEARCH_atmosphere §2.2
        // and AUDIT_atmosphere §1.4 say the same thing from opposite ends. The one element in this room that is ALLOWED
        // to be brighter than white is the sky at the key light's own bearing: DS3 blooms "the sky through a window"
        // and nothing else [CAPTURE]. So the glow becomes a low sun behind haze that is genuinely hot, and it stays
        // exactly as wide as it was narrow — see _GlowTightness / _GlowHeight below.
        //
        // It is also LESS saturated than what it replaces, which is the point rather than a side effect. The measured
        // Dark Souls palette is a saturation HUMP: 15 % in the darks, 37 % in the midtones, 9 % in the highlight
        // (RESEARCH §2.1). Our frame is 96-99 % one orange hue at mean S 0.36 — the midtone is already on target and
        // the highlight does not exist. (1.00, 0.86, 0.62) has S = 0.38 authored and reads S ≈ 0.24 after the tone
        // curve: the brightest thing in the room becomes the least saturated thing in it, which is the shape of the
        // reference palette and the opposite of what an ACES shoulder would do.
        private static readonly Color CourtyardGlow = new Color(1.00f, 0.86f, 0.62f, 1f);

        // The cloister is the quieter room, but "quieter" was first authored five times dimmer than the Courtyard and
        // that is not quiet, it is unlit: the priory band measured byte 11 against a byte-45 sky and barely read at
        // all. Lifted to roughly two thirds of the Courtyard's, which keeps the hub the calmer of the two and lets
        // the distance actually be a distance. Nothing here is a fog or a vignette; it is the sky's own value.
        private static readonly Color CloisterZenith = new Color(0.072f, 0.080f, 0.104f, 1f);
        private static readonly Color CloisterHorizon = new Color(0.315f, 0.246f, 0.140f, 1f);
        private static readonly Color CloisterBelow = new Color(0.030f, 0.027f, 0.024f, 1f);
        private static readonly Color CloisterGlow = new Color(0.360f, 0.228f, 0.076f, 1f);

        /// <summary>
        /// D-016 dark band (Y &lt;= 0.16). A backdrop mass is a SILHOUETTE: it carries no detail, it is never a cue, and
        /// it must stay darker than every wall in the room so the room reads in front of it. Unlit, so no light rig
        /// change can accidentally bring the skyline forward — and so the ring costs nothing to shade.
        /// </summary>
        // Lifted from (0.062) and (0.048): at those values the masses photographed as pure black holes in the sky
        // rather than as shapes with a top edge. They stay far under every wall in either room (the Courtyard's wall
        // slabs photograph around byte 108, the cloister's at 124), so the room still reads in front of them.
        private static readonly Color CourtyardSilhouette = new Color(0.095f, 0.084f, 0.076f, 1f);
        private static readonly Color CloisterSilhouette = new Color(0.085f, 0.078f, 0.074f, 1f);

        // ---- WAVE H (H5): the sky's own exposure, and the fog. See H5_DREAD.md for every number's derivation.
        //
        // _Exposure multiplies the WHOLE sky (gradient + glow) in linear, after Unity's gamma→linear conversion of the
        // authored colours. 1.35 is chosen for one reason: it carries the glow above 1.0 so the Neutral tone curve and
        // the bloom threshold have something to act on, and it lifts the horizon band from byte 74 to byte ~86 so the
        // sky stops being darker than the ground (H-A2 measured the ground 8-16 % BRIGHTER than the sky in every
        // frame — an inversion of the reference, where atmospheric perspective always makes distance the light part).
        // It is not a brightness cheat: ambient is AmbientMode.Flat and authored, so raising the sky changes no
        // surface's irradiance by one photon. The sky is a picture, exactly as this file already argued at §Ambient.
        /// <summary>Linear multiplier on the whole Courtyard sky. Carries the horizon glow above 1.0 for the tone curve and bloom.</summary>
        public const float CourtyardSkyExposure = 1.35f;
        /// <summary>The cloister stays as authored: it is the quiet room and nothing in Wave H measured it.</summary>
        public const float CloisterSkyExposure = 1f;

        // ---- Fog. m_Fog has been 0 in EVERY scene in this project since it was created, sitting on Unity's untouched
        // 50 % grey (AUDIT_atmosphere §1.6), and THIS FILE is what kept it that way: ApplySky wrote
        // `RenderSettings.fog = false` unconditionally at every regenerate.
        //
        // Why it matters more than anything else on the list: the highest-contrast edge in the arena frame is the
        // 88 m backdrop skyline, which renders at a fixed byte 22 against a byte-74 horizon — 5.3 : 1, where nothing
        // in the playable space exceeds 2 : 1. The frame's contrast budget is being spent at the very back, on
        // scenery. Exp² fog spends it on depth instead: it barely touches the fighting plane and almost completely
        // dissolves the skyline.
        //
        // Exp² blend = 1 - exp(-(d·density)²). At density 0.018, measured against this arena's real distances:
        //     12.5 m (arena rim from centre)      4.9 %   — the fight is untouched
        //     25.0 m (wall to opposite wall)     18.3 %   — the far side recedes
        //     50.0 m (shadow distance)           55.5 %
        //     88-93 m (the bell-city ring)       92-93 %  — the skyline becomes haze, not a silhouette
        // RESEARCH §1.3 recommends 0.012 for a ~70 m arena and 0.020 for a claustrophobic one; this room is 25 m with
        // its distance at 88 m, so it wants the tight end. CAVEAT CARRIED FORWARD: the research's own DS3 figure
        // (`Fog-Dist = 22.8`) HAS NO STATED UNIT, so it calibrated nothing here. 0.018 is derived from OUR distances.
        /// <summary>Exp² density for the Courtyard: 0.5 % at melee range, ~5 % at the arena rim, ~92 % at the 88 m bell-city ring.</summary>
        public const float CourtyardFogDensity = 0.018f;
        /// <summary>
        /// The cloister's distance ring is at 34 m rather than 88, so the same treatment wants a lower density:
        /// 2.5 % at 10 m, 9 % at 20 m, 26 % on the priory band. NOT MEASURED — no Wave H lane rendered the hub, and
        /// the 22 stills under Logs\offline predate every Wave E/F/G change. It is here so the two rooms do not
        /// disagree about whether air exists, and it is deliberately the gentler of the two.
        /// </summary>
        public const float CloisterFogDensity = 0.016f;

        // Fog colour rule (RESEARCH §4.3, and it is the rule people get backwards): the fog must be LIGHTER than the
        // scene average and warmer than the shadows. DS3's shipped fog is (205, 183, 172) — a LIGHT warm grey that
        // lifts distance. Fog darker than the scene reads as smoke or as a bug, not as depth.
        //
        // These are not DS3's bytes, because our sky is not DS3's sky. The rule that transfers is the RELATIONSHIP:
        // fog ≈ the sky's horizon band, one step lighter and one step less saturated (RESEARCH §1.3).
        //
        // And there is a second rule it must not break, which is THIS FILE'S OWN: "a backdrop mass is a SILHOUETTE …
        // it must stay darker than every wall in the room so the room reads in front of it." A fog light enough to
        // match DS3's (205, 183, 172) would lift the 88 m skyline to luma byte 102 against a wall that fogs to 95 —
        // inverting the depth order this generator was written to protect. So the colour is solved against both
        // rules at once, per channel, through the Neutral tone curve:
        //
        //     sky horizon band, at _Exposure 1.35  bytes (88, 66, 34)  luma 70  S 0.61
        //     fog                                  bytes (92, 82, 70)  luma 84  S 0.23   <- one step lighter, far less saturated
        //     88 m skyline, 92 % fogged            luma 83   (was 22)
        //     arena wall at 25 m, 18 % fogged      luma 92   (was 93)
        //
        // The skyline's contrast against the sky falls from 5.3:1 to 1.30:1 — it dissolves, which is the entire point
        // — while staying 9 bytes under the wall, so the room still reads in front of the distance.
        /// <summary>Courtyard fog: the horizon band one step lighter and far less saturated. Luma ≈ byte 84.</summary>
        private static readonly Color CourtyardFog = new Color(0.360f, 0.322f, 0.276f, 1f);
        /// <summary>Cloister fog: the same relationship against the cloister's own (cooler, dimmer) horizon.</summary>
        private static readonly Color CloisterFog = new Color(0.345f, 0.315f, 0.282f, 1f);

        /// <summary>
        /// Authors (or refreshes) the room's skybox material and installs it on <see cref="RenderSettings"/>.
        /// <para>
        /// Also forces <c>AmbientMode.Flat</c>. Morrowfang shipped on <c>AmbientMode.Skybox</c> with
        /// <c>m_LightingDataAsset</c> pointing at the built-in default and <c>m_Sun: {fileID: 0}</c>, so its ambient
        /// term was whatever a never-generated probe happened to hold — the one lighting input in the game that was not
        /// authored anywhere. Flat ambient with an authored colour is what the Hub and the Combat Lab already do, and
        /// it makes the sky a picture rather than a light source, which is the only way a sky change can be judged
        /// against D-016's value bands without re-baking.
        /// </para>
        /// Returns null (and raises ctx.Error) if the shader is missing, so the caller can refuse to save.
        /// </summary>
        public static Material ApplySky(ContentContext ctx, string label, SkyRoom room, Color ambient, float glowAzimuthDegrees)
        {
            PresentationEditorPaths.EnsureFolder(MaterialFolder);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                ctx.Error(label + ": " + ShaderPath + " is missing; the room would ship with no sky (R-043)");
                return null;
            }
            if (ShaderUtil.ShaderHasError(shader))
            {
                // A sky that failed to compile renders magenta over a third of the frame, which is worse than no sky
                // and much harder to notice in a log. Report the compiler is own words and refuse.
                ShaderMessage[] messages = ShaderUtil.GetShaderMessages(shader);
                for (int i = 0; i < messages.Length && i < 6; i++)
                    ctx.Error(label + ": " + ShaderName + " line " + messages[i].line + ": " + messages[i].message + " " + messages[i].messageDetails);
                ctx.Error(label + ": " + ShaderName + " has " + messages.Length + " compiler message(s); refusing to install a broken sky");
                return null;
            }

            bool courtyard = room == SkyRoom.Courtyard;
            bool created;
            Material m = PresentationEditorPaths.LoadOrCreateMaterial(courtyard ? CourtyardSkyPath : CloisterSkyPath, shader, out created);
            if (m == null)
            {
                ctx.Error(label + ": could not author the sky material");
                return null;
            }
            m.SetColor("_Zenith", courtyard ? CourtyardZenith : CloisterZenith);
            m.SetColor("_Horizon", courtyard ? CourtyardHorizon : CloisterHorizon);
            m.SetColor("_Ground", courtyard ? CourtyardBelow : CloisterBelow);
            m.SetColor("_GlowColor", courtyard ? CourtyardGlow : CloisterGlow);
            m.SetFloat("_HorizonFalloff", courtyard ? 1.30f : 1.70f);
            m.SetFloat("_GroundFalloff", 2.2f);
            m.SetFloat("_GlowAzimuth", Mathf.Repeat(glowAzimuthDegrees, 360f));
            // Tighter and lower than before (was 4.5 / 0.24) precisely BECAUSE the glow got hot. alignment^7 falls to
            // half by 25 deg off the bearing and to a quarter by 35 deg, and _GlowHeight 0.17 halves the band by about
            // 10 deg of elevation. The bright core is therefore a small patch near the horizon on the sun's bearing —
            // a highlight, not a sunset. RESEARCH §11 forbids "a visible sun disc in a clear blue sky"; this shader
            // draws no disc by construction and the band is warm haze, which is what the reference actually has.
            m.SetFloat("_GlowTightness", courtyard ? 7.0f : 6.0f);
            m.SetFloat("_GlowHeight", courtyard ? 0.17f : 0.18f);
            m.SetFloat("_Exposure", courtyard ? CourtyardSkyExposure : CloisterSkyExposure);
            EditorUtility.SetDirty(m);

            RenderSettings.skybox = m;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            ApplyFog(room);
            ctx.Add(courtyard ? CourtyardSkyPath : CloisterSkyPath,
                (created ? "authored" : "refreshed") + " the " + room + " sky (gradient skybox, glow bearing " +
                Mathf.Round(glowAzimuthDegrees) + " deg, exposure " + (courtyard ? CourtyardSkyExposure : CloisterSkyExposure) +
                "); flat ambient " + ambient + "; fog Exp2 density " + (courtyard ? CourtyardFogDensity : CloisterFogDensity) +
                " colour " + (courtyard ? CourtyardFog : CloisterFog));
            return m;
        }

        /// <summary>
        /// Turns the room's distance fog on, with an authored colour, mode and density. Replaces the unconditional
        /// <c>RenderSettings.fog = false</c> this method carried from Wave E until Wave H.
        /// <para>
        /// The serialized colour, mode and density in every committed scene are Unity's untouched defaults — 50 % grey,
        /// Exp², 0.01 — which is to say nothing in this repository had ever chosen them. They are chosen here.
        /// </para>
        /// </summary>
        public static void ApplyFog(SkyRoom room)
        {
            bool courtyard = room == SkyRoom.Courtyard;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = courtyard ? CourtyardFog : CloisterFog;
            RenderSettings.fogDensity = courtyard ? CourtyardFogDensity : CloisterFogDensity;
        }

        /// <summary>
        /// Builds the room's distance: a ring of unlit silhouette masses far outside it, parented to
        /// <paramref name="parent"/>. Returns the group so the caller can fold it into its own §28.2 material scan.
        /// <para>
        /// Deterministic by construction — every mass's width, height, depth and spacing comes from a stable hash of
        /// its index, so a regenerate produces the identical ring and a diff of the scene shows only what changed.
        /// </para>
        /// </summary>
        public static GameObject BuildBackdrop(ContentContext ctx, string label, Transform parent, SkyRoom room)
        {
            bool courtyard = room == SkyRoom.Courtyard;
            Shader unlit = PresentationEditorPaths.FindShader(ctx, label, "Universal Render Pipeline/Unlit", "Unlit/Color");
            if (unlit == null)
            {
                ctx.Warn(label + ": no Unlit shader; the room ships with a sky but no distance (R-043 half-closed)");
                return null;
            }
            PresentationEditorPaths.EnsureFolder(MaterialFolder);
            bool created;
            Material mat = PresentationEditorPaths.LoadOrCreateMaterial(courtyard ? CourtyardSilhouettePath : CloisterSilhouettePath, unlit, out created);
            if (mat == null) { ctx.Warn(label + ": could not author the backdrop material"); return null; }
            Color silhouette = courtyard ? CourtyardSilhouette : CloisterSilhouette;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", silhouette);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", silhouette);
            EditorUtility.SetDirty(mat);

            float radius = courtyard ? CourtyardRingRadius : CloisterRingRadius;
            float roofMin = courtyard ? CourtyardRooflineTopMin : CloisterRooflineTopMin;
            float roofMax = courtyard ? CourtyardRooflineTopMax : CloisterRooflineTopMax;
            float towerMin = courtyard ? CourtyardTowerTopMin : CloisterTowerTopMin;
            float towerMax = courtyard ? CourtyardTowerTopMax : CloisterTowerTopMax;
            int count = courtyard ? 72 : 44;

            GameObject group = new GameObject(courtyard ? "Backdrop_BellCity" : "Backdrop_Priory");
            group.transform.SetParent(parent, false);

            int towers = 0;
            for (int i = 0; i < count; i++)
            {
                float degrees = i * 360f / count;

                // North is the bell arch's bearing and the Courtyard's strongest silhouette. Leave it clear sky so the
                // arch keeps framing the boss instead of competing with a tower behind it (E1's composition note: the
                // Courtyard's layout is good and the brief for this lane is the floor and the middle distance, not it).
                if (courtyard && Mathf.Abs(Mathf.DeltaAngle(degrees, 0f)) < 13f) continue;

                // A stable hash per index: the same ring every regenerate, no Random state, no authored table.
                float a = Hash(i * 2 + 1);
                float b = Hash(i * 2 + 2);
                float c = Hash(i * 7 + 13);

                bool tower = c > 0.76f;
                float top = tower ? Mathf.Lerp(towerMin, towerMax, a) : Mathf.Lerp(roofMin, roofMax, a);
                float height = top - BackdropBaseY;
                float width = (courtyard ? 12f : 5.2f) * (tower ? 0.42f + 0.30f * b : 0.70f + 0.62f * b);
                float depth = courtyard ? 10f : 3.8f;
                float push = radius * (1f + 0.06f * b);

                float radians = degrees * Mathf.Deg2Rad;
                GameObject mass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mass.name = (tower ? "Tower_" : "Roof_") + i.ToString("00");
                mass.transform.SetParent(group.transform, false);
                mass.transform.localPosition = new Vector3(Mathf.Sin(radians) * push, BackdropBaseY + height * 0.5f, Mathf.Cos(radians) * push);
                mass.transform.localRotation = Quaternion.Euler(0f, degrees, 0f);
                mass.transform.localScale = new Vector3(width, height, depth);
                Collider col = mass.GetComponent<Collider>();
                if (col != null) Object.DestroyImmediate(col);
                Renderer r = mass.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(mass, StaticEditorFlags.BatchingStatic);
                if (tower) towers++;
            }

            ctx.Add(courtyard ? CourtyardSilhouettePath : CloisterSilhouettePath,
                (created ? "authored" : "refreshed") + " the " + room + " backdrop: " + group.transform.childCount +
                " unlit silhouette masses at " + radius + " m (" + towers + " towers), no colliders, no shadows, Default layer");
            return group;
        }

        /// <summary>A stable 0..1 from an integer. Deterministic across runs and platforms — no UnityEngine.Random.</summary>
        private static float Hash(int n)
        {
            unchecked
            {
                uint x = (uint)n * 2654435761u;
                x ^= x >> 15;
                x *= 2246822519u;
                x ^= x >> 13;
                x *= 3266489917u;
                x ^= x >> 16;
                return (x & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
