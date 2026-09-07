// Bellwrought.Presentation.Editor — [ContentGenerator(60)]: the two D-015 typefaces as TextMeshPro SDF font assets,
// built from the OFL source files in Assets/Bellwrought/Art/Fonts/<Family>/ (D-017: content is generated from code, so a
// fresh clone rebuilds the atlas instead of trusting a binary someone made by hand in the Font Asset Creator window).
//
// Faces (D-015, A5 §7.3): Alegreya SC = display/ceremonial (boss and target names, inscriptions, headlines);
// Inter = UI body (numbers, labels, prompts, captions). Both are SIL Open Font License 1.1 with no Reserved Font Name
// and are shipped UNMODIFIED with their OFL.txt beside them. That is a deliberate, licensed exception to the
// "original assets only" rule, which covers art and audio, not text faces — see Docs/ASSET_MANIFEST.md.
//
// Generation recipe and why:
//   * render mode SDFAA — the same mode TMP's own LiberationSans SDF uses (m_AtlasRenderMode 4169). The HUD canvas is
//     Scale With Screen Size from a 1920×1080 reference and the accessibility text-size option scales text again, so
//     glyphs are almost never drawn at their authored size; a bitmap mode would alias the moment either scale moves.
//   * padding 9 at the sampling point size — a distance range of ~10 % em, TMP's default ratio, which is what makes
//     outline/underlay material effects survive without clipping.
//   * atlas 1024×1024 first, 2048×1024 only if the character set does not fit. The set is 211 glyphs; TMP's own
//     LiberationSans SDF packs a slightly larger set into 1024² at point size 86, so 1024² is the honest first try.
//     Serialisation is Force Text (ProjectSettings), so every atlas byte costs two hex bytes in the committed .asset:
//     1024² Alpha8 is ~2.2 MB of asset, 2048² would be ~8.8 MB. Multi-atlas support is OFF so a set that does not fit
//     fails loudly instead of silently spilling into a second texture.
//   * sampling point size is auto-sized down a fixed ladder (90…48) until the whole set fits the atlas in one texture —
//     the scripted equivalent of the Font Asset Creator's "Auto Sizing". Deterministic: same inputs, same ladder step.
//   * AtlasPopulationMode.Static — the glyphs are baked, the source TTF is not referenced at runtime and no glyph is
//     rasterised during play. The atlas texture is marked non-readable so the build does not keep a CPU copy.
//   * the display face falls back to the body face, so a codepoint Alegreya SC lacks renders in Inter instead of a box.
//
// Idempotence: the recipe (source GUID, character set, padding, render mode, font features) is stored in the font
// asset's own creationSettings. A regeneration whose recipe and character count already match is skipped, so the
// asset keeps its GUID and repeated `regenerate_unity_content.ps1` runs produce no diff. A changed recipe rebuilds the
// asset (new GUID); HudPrefabGenerator (order 200) resolves the font by path in the same run, so nothing dangles.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Bellwrought.Presentation.Editor
{
    public static class FontAssetGenerator
    {
        public const string FontFolder = "Assets/Bellwrought/Art/Fonts";

        public const string DisplayFolder = FontFolder + "/AlegreyaSC";
        public const string DisplaySourcePath = DisplayFolder + "/AlegreyaSC-Regular.ttf";
        public const string DisplayFontAssetPath = DisplayFolder + "/AlegreyaSC-Regular SDF.asset";
        public const string DisplayLicensePath = DisplayFolder + "/OFL.txt";
        /// <summary>The face name the generated display asset must report; the test asserts it is not the TMP default.</summary>
        public const string DisplayFamilyName = "Alegreya SC";

        public const string BodyFolder = FontFolder + "/Inter";
        public const string BodySourcePath = BodyFolder + "/Inter-Regular.ttf";
        public const string BodyFontAssetPath = BodyFolder + "/Inter-Regular SDF.asset";
        public const string BodyLicensePath = BodyFolder + "/OFL.txt";
        public const string BodyFamilyName = "Inter";

        /// <summary>TMP's default face. Nothing in the HUD may still be bound to it once this generator has run.</summary>
        public const string TmpDefaultFamilyName = "Liberation Sans";

        public const int AtlasPadding = 9;
        public const int AtlasWidth = 1024;
        public const int AtlasHeight = 1024;
        public const int FallbackAtlasWidth = 2048;
        public const int FallbackAtlasHeight = 1024;
        public const GlyphRenderMode RenderMode = GlyphRenderMode.SDFAA;

        /// <summary>
        /// OpenType feature data (kerning pairs, mark positioning) is NOT baked, and that is a measured decision, not an
        /// oversight. Both faces carry rich GPOS tables: with features on, TMP expanded them to 693,422 serialised lines
        /// for Inter and 593,614 for Alegreya SC — 21.7 MB and 19.0 MB of committed text per asset under Force Text
        /// serialisation, against ~2 MB with them off. What the HUD actually draws is short: a boss name, a two-digit
        /// Toll number, one-word verbs and labels at 24–34 px. Pair kerning there is a sub-pixel refinement; 40 MB of
        /// repository text is not. Flip this for a title treatment that needs it, and pay the size knowingly.
        /// </summary>
        public const bool IncludeFontFeatures = false;

        /// <summary>Descending sampling sizes; the first that packs the whole set into one atlas wins.</summary>
        public static readonly int[] PointSizeLadder = { 90, 84, 78, 72, 66, 60, 54, 48 };

        // ---------------------------------------------------------------- the character set
        // Latin-1 (minus the soft hyphen, a zero-width formatting control that is never rasterised and that Inter does
        // not map) plus exactly the non-ASCII punctuation and symbols that reach a TMP surface in this project: the
        // dashes, curly quotes, bullet and ellipsis the UI copy uses; the four arrows the prompt/move rows use; the
        // comparison and minus signs the diagnostics captions print; and the geometric marks used as list bullets.
        // Verified against both source faces: every codepoint below exists in Alegreya SC 2.003 and Inter 4.001.
        private static readonly int[] RangeStarts = { 0x0020, 0x00A0, 0x00AE, 0x2013, 0x2018, 0x201C, 0x2022, 0x2026, 0x2190, 0x2212, 0x2248, 0x2264, 0x25A0, 0x25B2, 0x25B6, 0x25BC, 0x25C6 };
        private static readonly int[] RangeEnds = { 0x007E, 0x00AC, 0x00FF, 0x2014, 0x2019, 0x201D, 0x2022, 0x2026, 0x2193, 0x2212, 0x2248, 0x2265, 0x25A0, 0x25B2, 0x25B6, 0x25BC, 0x25C6 };

        /// <summary>Every codepoint the HUD may draw, ascending. 211 characters.</summary>
        public static uint[] CharacterSet()
        {
            List<uint> set = new List<uint>(256);
            for (int r = 0; r < RangeStarts.Length; r++)
                for (int c = RangeStarts[r]; c <= RangeEnds[r]; c++)
                    set.Add((uint)c);
            return set.ToArray();
        }

        /// <summary>The same set in TMP's "32 - 126, 160 - 172, …" creation-settings notation (also the recipe key).</summary>
        public static string CharacterSequence()
        {
            StringBuilder sb = new StringBuilder(160);
            for (int r = 0; r < RangeStarts.Length; r++)
            {
                if (r > 0) sb.Append(", ");
                sb.Append(RangeStarts[r]);
                if (RangeEnds[r] != RangeStarts[r]) { sb.Append(" - "); sb.Append(RangeEnds[r]); }
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- generator

        [ContentGenerator(60, Name = "FontAssets")]
        public static void Generate(ContentContext ctx)
        {
            // Body first: the display face lists it as a fallback, so it must exist by the time the display face is built.
            TMP_FontAsset body = Build(ctx, BodySourcePath, BodyFontAssetPath, BodyFamilyName, BodyLicensePath, null);
            Build(ctx, DisplaySourcePath, DisplayFontAssetPath, DisplayFamilyName, DisplayLicensePath, body);
        }

        private static TMP_FontAsset Build(ContentContext ctx, string sourcePath, string assetPath, string expectedFamily,
            string licensePath, TMP_FontAsset fallback)
        {
            string what = "FontAssets(" + expectedFamily + ")";
            if (!System.IO.File.Exists(licensePath))
            {
                // The OFL requires the licence to travel with the font. A face without its licence beside it is a
                // licensing defect, not a cosmetic one, so refuse to build the atlas at all.
                ctx.Error(what + ": " + licensePath + " is missing; the OFL requires the licence to ship with the font");
                return null;
            }
            Font source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null)
            {
                ctx.Error(what + ": no font at " + sourcePath);
                return null;
            }
            TrueTypeFontImporter importer = AssetImporter.GetAtPath(sourcePath) as TrueTypeFontImporter;
            if (importer != null && !importer.includeFontData)
            {
                // Without the embedded data FontEngine cannot load the face and TMP silently produces an empty atlas.
                importer.includeFontData = true;
                importer.SaveAndReimport();
                source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            }

            string sourceGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            uint[] characters = CharacterSet();
            string sequence = CharacterSequence();

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null && IsUpToDate(existing, sourceGuid, sequence, characters.Length))
            {
                EnsureFallback(existing, fallback);
                ctx.Add(assetPath, "up to date (" + existing.faceInfo.familyName + " SDF, " +
                    existing.characterTable.Count + " glyphs, " + existing.atlasWidth + "x" + existing.atlasHeight +
                    " atlas at point size " + existing.faceInfo.pointSize + ")");
                return existing;
            }

            int chosenWidth = 0, chosenHeight = 0, chosenPointSize = 0;
            TMP_FontAsset built = Pack(source, characters, out chosenWidth, out chosenHeight, out chosenPointSize);
            if (built == null)
            {
                ctx.Error(what + ": " + characters.Length + " characters do not fit one " + FallbackAtlasWidth + "x" +
                    FallbackAtlasHeight + " atlas at any point size on the ladder; widen the atlas or trim the set");
                return null;
            }
            if (built.faceInfo.familyName != expectedFamily)
            {
                // A wrong file at the expected path would otherwise ship quietly under the right name.
                ctx.Error(what + ": " + sourcePath + " reports family \"" + built.faceInfo.familyName + "\", expected \"" + expectedFamily + "\"");
                Object.DestroyImmediate(built.material);
                Object.DestroyImmediate(built.atlasTexture);
                Object.DestroyImmediate(built);
                return null;
            }

            built.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            // (TMP_Asset.version is read-only in 6000.3; CreateFontAsset already stamps the 1.1.0 data layout.)
            // Bake: no source-font reference at runtime, no runtime rasterisation.
            built.atlasPopulationMode = AtlasPopulationMode.Static;
            built.isMultiAtlasTexturesEnabled = false;
            built.ReadFontAssetDefinition();

            Texture2D atlas = built.atlasTexture;
            Material material = built.material;
            atlas.name = built.name + " Atlas";
            atlas.hideFlags = HideFlags.None;
            // Match the Font Asset Creator's output: the full Distance Field shader, not the mobile subset, so the
            // asset behaves the same as a hand-made one if a later screen wants a bevel or a face dilation.
            Shader sdf = Shader.Find("TextMeshPro/Distance Field");
            if (sdf != null) material.shader = sdf;
            else ctx.Warn(what + ": shader \"TextMeshPro/Distance Field\" not found; keeping " + material.shader.name);
            material.name = built.name + " Material";
            material.hideFlags = HideFlags.None;
            material.SetTexture("_MainTex", atlas);
            material.SetFloat("_TextureWidth", atlas.width);
            material.SetFloat("_TextureHeight", atlas.height);
            material.SetFloat("_GradientScale", AtlasPadding + 1);   // spread = padding + packing modifier (SDF)
            material.SetFloat("_WeightNormal", built.normalStyle);
            material.SetFloat("_WeightBold", built.boldStyle);

            FontAssetCreationSettings settings = new FontAssetCreationSettings();
            settings.sourceFontFileName = System.IO.Path.GetFileName(sourcePath);
            settings.sourceFontFileGUID = sourceGuid;
            settings.faceIndex = 0;
            settings.pointSizeSamplingMode = 1;   // custom size (this generator picks it, not TMP's auto sizing)
            settings.pointSize = chosenPointSize;
            settings.padding = AtlasPadding;
            settings.packingMode = 4;             // optimum
            settings.atlasWidth = chosenWidth;
            settings.atlasHeight = chosenHeight;
            settings.characterSetSelectionMode = 8;  // custom range
            settings.characterSequence = sequence;
            settings.referencedFontAssetGUID = string.Empty;
            settings.referencedTextAssetGUID = string.Empty;
            settings.fontStyle = 0;
            settings.fontStyleModifier = 0f;
            settings.renderMode = (int)RenderMode;
            settings.includeFontFeatures = IncludeFontFeatures;
            built.creationSettings = settings;

            if (existing != null && !AssetDatabase.DeleteAsset(assetPath))
            {
                ctx.Error(what + ": could not replace " + assetPath);
                return null;
            }
            PresentationEditorPaths.EnsureFolder(System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(built, assetPath);
            AssetDatabase.AddObjectToAsset(atlas, built);
            AssetDatabase.AddObjectToAsset(material, built);
            EnsureFallback(built, fallback);
            // Static atlases never need a CPU copy at runtime; flip the serialised flag rather than calling
            // Apply(makeNoLongerReadable) which would free the pixels before they are written to the asset.
            MakeNonReadable(atlas);
            EditorUtility.SetDirty(built);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);

            ctx.Add(assetPath, "TMP SDF font asset (" + expectedFamily + ", " + built.characterTable.Count + " glyphs, " +
                chosenWidth + "x" + chosenHeight + " SDFAA atlas, point size " + chosenPointSize + ", padding " +
                AtlasPadding + ", static; OFL-1.1 source " + System.IO.Path.GetFileName(sourcePath) + ")");
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        }

        /// <summary>Walks the atlas/point-size ladder and returns the first font asset that holds the whole set in one texture.</summary>
        private static TMP_FontAsset Pack(Font source, uint[] characters, out int width, out int height, out int pointSize)
        {
            int[] widths = { AtlasWidth, FallbackAtlasWidth };
            int[] heights = { AtlasHeight, FallbackAtlasHeight };
            for (int a = 0; a < widths.Length; a++)
            {
                for (int p = 0; p < PointSizeLadder.Length; p++)
                {
                    TMP_FontAsset candidate = TMP_FontAsset.CreateFontAsset(source, PointSizeLadder[p], AtlasPadding,
                        RenderMode, widths[a], heights[a], AtlasPopulationMode.Dynamic, false);
                    if (candidate == null) continue;
                    uint[] missing;
                    bool all = candidate.TryAddCharacters(characters, out missing, IncludeFontFeatures);
                    bool single = candidate.atlasTextures != null && candidate.atlasTextures.Length == 1;
                    if (all && (missing == null || missing.Length == 0) && single)
                    {
                        width = widths[a];
                        height = heights[a];
                        pointSize = PointSizeLadder[p];
                        return candidate;
                    }
                    Object.DestroyImmediate(candidate.material);
                    if (candidate.atlasTextures != null)
                        for (int t = 0; t < candidate.atlasTextures.Length; t++)
                            if (candidate.atlasTextures[t] != null) Object.DestroyImmediate(candidate.atlasTextures[t]);
                    Object.DestroyImmediate(candidate);
                }
            }
            width = 0;
            height = 0;
            pointSize = 0;
            return null;
        }

        private static bool IsUpToDate(TMP_FontAsset asset, string sourceGuid, string sequence, int characterCount)
        {
            FontAssetCreationSettings s = asset.creationSettings;
            if (s.sourceFontFileGUID != sourceGuid) return false;
            if (s.characterSequence != sequence) return false;
            if (s.padding != AtlasPadding) return false;
            if (s.renderMode != (int)RenderMode) return false;
            if (s.includeFontFeatures != IncludeFontFeatures) return false;
            if (asset.atlasPopulationMode != AtlasPopulationMode.Static) return false;
            if (asset.characterTable == null || asset.characterTable.Count != characterCount) return false;
            if (asset.atlasTextures == null || asset.atlasTextures.Length != 1 || asset.atlasTextures[0] == null) return false;
            return true;
        }

        private static void EnsureFallback(TMP_FontAsset asset, TMP_FontAsset fallback)
        {
            if (fallback == null || asset == null) return;
            if (asset.fallbackFontAssetTable == null) asset.fallbackFontAssetTable = new List<TMP_FontAsset>(1);
            for (int i = 0; i < asset.fallbackFontAssetTable.Count; i++)
                if (asset.fallbackFontAssetTable[i] == fallback) return;
            asset.fallbackFontAssetTable.Add(fallback);
            EditorUtility.SetDirty(asset);
        }

        private static void MakeNonReadable(Texture2D texture)
        {
            if (texture == null) return;
            SerializedObject so = new SerializedObject(texture);
            SerializedProperty readable = so.FindProperty("m_IsReadable");
            if (readable == null) return;
            readable.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
