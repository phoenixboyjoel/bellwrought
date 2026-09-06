// Bellwrought.Presentation.Editor — the HUD's authored shapes, rasterised to sprite assets at generation time
// (fix wave 2, critic defect 8: "weapon icon = plain white sprite square", "Toll ring = a white square with Radial360 fill
// which reads as a dark square with four ember notches"). Each shape is a polygon (or an annulus) defined here in code —
// a vector definition, not a bitmap someone painted — sampled 4×4 per pixel so the edges are smooth at HUD sizes.
// Nothing here is a placeholder: a square only appears if a shape list is empty, which is a generator error.
//
// Why sprites and not a mesh: uGUI's Image.Filled (Radial360) is what makes the Toll ring readable at 25/50/75, and it
// needs a Sprite. An annulus sprite + Radial360 gives a real ring that fills clockwise from the top.
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Presentation.Editor
{
    public static class HudSpriteFactory
    {
        public const int Supersample = 4;

        /// <summary>An annulus: the Toll ring's track and its fill both use this so the fill sits exactly on the track.</summary>
        public static Sprite EnsureRing(string assetPath, int size, float innerFraction)
        {
            return Ensure(assetPath, size, size, (u, v) =>
            {
                float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                return r <= 1f && r >= innerFraction;
            });
        }

        /// <summary>A filled polygon in 0..1 space (y up), rasterised by even-odd crossing.</summary>
        public static Sprite EnsurePolygon(string assetPath, int width, int height, Vector2[] points)
        {
            return Ensure(assetPath, width, height, (u, v) => Inside(points, u, v));
        }

        /// <summary>Several polygons unioned into one sprite (a hammer head plus its haft, a hook plus its shaft).</summary>
        public static Sprite EnsurePolygons(string assetPath, int width, int height, Vector2[][] shapes)
        {
            return Ensure(assetPath, width, height, (u, v) =>
            {
                for (int i = 0; i < shapes.Length; i++) if (Inside(shapes[i], u, v)) return true;
                return false;
            });
        }

        // ---------------------------------------------------------------- the HUD's shape library
        // All in 0..1, y up. Kept here so the silhouettes live next to each other and stay a family.

        /// <summary>Vigil Blade: a straight double-edged blade with a crossguard and grip.</summary>
        public static readonly Vector2[][] VigilBlade =
        {
            new[] { new Vector2(0.50f, 0.98f), new Vector2(0.62f, 0.72f), new Vector2(0.58f, 0.36f), new Vector2(0.42f, 0.36f), new Vector2(0.38f, 0.72f) },
            new[] { new Vector2(0.16f, 0.34f), new Vector2(0.84f, 0.34f), new Vector2(0.84f, 0.26f), new Vector2(0.16f, 0.26f) },
            new[] { new Vector2(0.44f, 0.26f), new Vector2(0.56f, 0.26f), new Vector2(0.56f, 0.04f), new Vector2(0.44f, 0.04f) },
        };

        /// <summary>Grave Maul: a heavy rectangular head on a short haft, top-weighted so the silhouette reads as mass.</summary>
        public static readonly Vector2[][] GraveMaul =
        {
            new[] { new Vector2(0.18f, 0.98f), new Vector2(0.82f, 0.98f), new Vector2(0.88f, 0.78f), new Vector2(0.82f, 0.58f), new Vector2(0.18f, 0.58f), new Vector2(0.12f, 0.78f) },
            new[] { new Vector2(0.44f, 0.58f), new Vector2(0.56f, 0.58f), new Vector2(0.56f, 0.02f), new Vector2(0.44f, 0.02f) },
        };

        /// <summary>Thorn Glaive: a long shaft with a crescent head and the back hook that gives it its utility.</summary>
        public static readonly Vector2[][] ThornGlaive =
        {
            new[] { new Vector2(0.46f, 0.62f), new Vector2(0.54f, 0.62f), new Vector2(0.54f, 0.02f), new Vector2(0.46f, 0.02f) },
            new[] { new Vector2(0.50f, 0.98f), new Vector2(0.74f, 0.86f), new Vector2(0.78f, 0.62f), new Vector2(0.58f, 0.60f), new Vector2(0.56f, 0.78f) },
            new[] { new Vector2(0.44f, 0.66f), new Vector2(0.24f, 0.74f), new Vector2(0.16f, 0.62f), new Vector2(0.30f, 0.56f), new Vector2(0.44f, 0.58f) },
        };

        /// <summary>Phial: a stoppered flask, so an empty pip still reads as "a phial you do not have".</summary>
        public static readonly Vector2[][] Phial =
        {
            new[] { new Vector2(0.42f, 0.98f), new Vector2(0.58f, 0.98f), new Vector2(0.58f, 0.74f), new Vector2(0.42f, 0.74f) },
            new[] { new Vector2(0.44f, 0.74f), new Vector2(0.56f, 0.74f), new Vector2(0.80f, 0.36f), new Vector2(0.76f, 0.08f), new Vector2(0.24f, 0.08f), new Vector2(0.20f, 0.36f) },
        };

        /// <summary>Weapon Art: a four-point ember star, the same language as the Toll notches.</summary>
        public static readonly Vector2[][] ArtGlyph =
        {
            new[]
            {
                new Vector2(0.50f, 1.00f), new Vector2(0.60f, 0.60f), new Vector2(1.00f, 0.50f), new Vector2(0.60f, 0.40f),
                new Vector2(0.50f, 0.00f), new Vector2(0.40f, 0.40f), new Vector2(0.00f, 0.50f), new Vector2(0.40f, 0.60f),
            },
        };

        /// <summary>Guard broken: a shield split down the middle, drawn as two halves pulling apart.</summary>
        public static readonly Vector2[][] GuardBreak =
        {
            new[] { new Vector2(0.44f, 0.98f), new Vector2(0.44f, 0.30f), new Vector2(0.30f, 0.10f), new Vector2(0.06f, 0.34f), new Vector2(0.10f, 0.86f) },
            new[] { new Vector2(0.56f, 0.98f), new Vector2(0.56f, 0.30f), new Vector2(0.70f, 0.10f), new Vector2(0.94f, 0.34f), new Vector2(0.90f, 0.86f) },
        };

        /// <summary>Hard-lock marker: four corner brackets around the target, the only HUD element that sits in the world.</summary>
        public static readonly Vector2[][] LockMarker =
        {
            new[] { new Vector2(0.00f, 1.00f), new Vector2(0.34f, 1.00f), new Vector2(0.34f, 0.88f), new Vector2(0.12f, 0.88f), new Vector2(0.12f, 0.66f), new Vector2(0.00f, 0.66f) },
            new[] { new Vector2(1.00f, 1.00f), new Vector2(0.66f, 1.00f), new Vector2(0.66f, 0.88f), new Vector2(0.88f, 0.88f), new Vector2(0.88f, 0.66f), new Vector2(1.00f, 0.66f) },
            new[] { new Vector2(0.00f, 0.00f), new Vector2(0.34f, 0.00f), new Vector2(0.34f, 0.12f), new Vector2(0.12f, 0.12f), new Vector2(0.12f, 0.34f), new Vector2(0.00f, 0.34f) },
            new[] { new Vector2(1.00f, 0.00f), new Vector2(0.66f, 0.00f), new Vector2(0.66f, 0.12f), new Vector2(0.88f, 0.12f), new Vector2(0.88f, 0.34f), new Vector2(1.00f, 0.34f) },
        };

        /// <summary>A Toll notch: a tapered ember wedge that points at the ring, not a rectangle.</summary>
        public static readonly Vector2[][] TollNotch =
        {
            new[] { new Vector2(0.50f, 1.00f), new Vector2(0.86f, 0.30f), new Vector2(0.50f, 0.00f), new Vector2(0.14f, 0.30f) },
        };

        // ---------------------------------------------------------------- rasteriser

        /// <summary>Shape membership in normalised 0..1 space (y up), sampled Supersample^2 times per destination pixel.</summary>
        private delegate bool Coverage(float u, float v);

        private static Sprite Ensure(string assetPath, int width, int height, Coverage inside)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (existing != null) return existing;
            PresentationEditorPaths.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[width * height];
            float step = 1f / Supersample;
            int samples = Supersample * Supersample;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float u = (x + (sx + 0.5f) * step) / width;
                            float v = (y + (sy + 0.5f) * step) / height;
                            if (inside(u, v)) hits++;
                        }
                    }
                    byte a = (byte)Mathf.RoundToInt(255f * hits / samples);
                    px[y * width + x] = new Color32(255, 255, 255, a);   // white: the Image tints it
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath.Replace('/', Path.DirectorySeparatorChar));
            File.WriteAllBytes(full, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        /// <summary>Even-odd point-in-polygon over 0..1 coordinates.</summary>
        public static bool Inside(Vector2[] poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if (((poly[i].y > y) != (poly[j].y > y)) &&
                    (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }
    }
}
