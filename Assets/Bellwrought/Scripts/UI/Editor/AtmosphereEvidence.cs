// Bellwrought.Presentation.Editor — the instrument for SOULSLIKE_SPEC §10 criterion 8, and the only part of Wave H
// lane H5 that can tell anyone whether the lane worked.
//
//     "8. The arena frame has range: highlights above byte 192 exist; the frame is not 95 % under byte 94."
//
// This measures exactly that, off PNGs on disk, and it CAN RETURN A NEGATIVE — run it against the 22 stills at HEAD
// (Q:\PFS-Media\artifacts\BELLW\wave-g\g1-camera) and it fails, because those are the frames the criterion was
// written about: median luma byte 78, p95 byte 94, 0.0 % above byte 192.
//
// It is an editor command rather than a Python script for one reason: it must live in a file this lane owns, and
// Tools\analyze\ belongs to another Wave H lane. H5_DREAD.md carries the equivalent twenty lines of PIL/numpy for
// anyone who would rather not start Unity.
//
//   Unity.exe -batchmode -quit -projectPath <repo>
//     -executeMethod Bellwrought.Presentation.Editor.AtmosphereEvidence.Measure
//     -bwFrames <dir with PNGs>  [-bwFrameReport <out.json>]  [-bwFrameGate]
//
// -bwFrameGate makes a failing measurement exit 1 so it can sit in a gate chain; without it the command reports and
// exits 0, which is what you want while iterating.
//
// WHAT IT DELIBERATELY DOES NOT DO: it does not decide whether the frame is GOOD. It decides whether the frame has
// RANGE, which is a histogram question and the only one a script can answer honestly. Nobody on this lane has seen a
// frame; a number that can fail is worth more than an adjective that cannot.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Presentation.Editor
{
    public static class AtmosphereEvidence
    {
        /// <summary>SOULSLIKE_SPEC §10 #8: highlights above this byte must exist.</summary>
        public const int HighlightByte = 192;
        /// <summary>SOULSLIKE_SPEC §10 #8: the frame must NOT be 95 % below this byte.</summary>
        public const int NarrowBandByte = 94;
        /// <summary>The literal criterion is "&gt; 0". One pixel is not a highlight; this is the margin H5 reports against.</summary>
        public const double ComfortableHighlightFraction = 0.0005;
        /// <summary>A spike ON zero is the black-not-dark bug (RESEARCH_atmosphere §2.2). Reported, not gated.</summary>
        public const int CrushedMaxChannel = 12;
        /// <summary>RESEARCH_atmosphere §3.3's verification protocol: "No spike at 255."</summary>
        public const int BlownLuma = 245;

        public static void Measure()
        {
            string dir = Arg("-bwFrames");
            string report = Arg("-bwFrameReport");
            bool gate = HasFlag("-bwFrameGate");
            if (string.IsNullOrEmpty(dir))
            {
                Debug.LogError("[Atmosphere] -bwFrames <dir> is required");
                if (gate) EditorApplication.Exit(2);
                return;
            }
            if (!Directory.Exists(dir))
            {
                Debug.LogError("[Atmosphere] no such directory: " + dir);
                if (gate) EditorApplication.Exit(2);
                return;
            }

            string[] files = Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            if (files.Length == 0)
            {
                Debug.LogError("[Atmosphere] no PNGs under " + dir);
                if (gate) EditorApplication.Exit(2);
                return;
            }

            long[] pooled = new long[256];
            long pooledCrushed = 0, pooledBlown = 0, pooledPixels = 0;
            StringBuilder json = new StringBuilder();
            json.Append("{\"schema\":\"bellwrought.frame-range/1\",\"source\":").Append(Quote(dir)).Append(",\"frames\":[");
            List<string> lines = new List<string>(files.Length + 8);
            bool first = true;

            for (int f = 0; f < files.Length; f++)
            {
                Frame frame;
                if (!TryMeasure(files[f], out frame)) continue;
                for (int i = 0; i < 256; i++) pooled[i] += frame.Histogram[i];
                pooledCrushed += frame.Crushed;
                pooledBlown += frame.Blown;
                pooledPixels += frame.Pixels;
                if (!first) json.Append(',');
                first = false;
                json.Append(frame.ToJson());
                lines.Add(frame.ToLine());
            }
            if (pooledPixels == 0)
            {
                Debug.LogError("[Atmosphere] no readable PNGs under " + dir);
                if (gate) EditorApplication.Exit(2);
                return;
            }

            Frame all = Frame.FromHistogram("(all frames pooled)", pooled, pooledPixels, pooledCrushed, pooledBlown);
            bool hasHighlights = all.FractionAbove(HighlightByte) > 0.0;
            bool notNarrow = all.FractionBelow(NarrowBandByte) < 0.95;
            bool comfortable = all.FractionAbove(HighlightByte) >= ComfortableHighlightFraction;
            bool pass = hasHighlights && notNarrow;

            json.Append("],\"pooled\":").Append(all.ToJson())
                .Append(",\"criterion\":{\"highlightByte\":").Append(HighlightByte)
                .Append(",\"narrowBandByte\":").Append(NarrowBandByte)
                .Append(",\"highlightsExist\":").Append(hasHighlights ? "true" : "false")
                .Append(",\"notNinetyFivePercentBelow\":").Append(notNarrow ? "true" : "false")
                .Append(",\"comfortableMargin\":").Append(comfortable ? "true" : "false")
                .Append(",\"pass\":").Append(pass ? "true" : "false").Append("}}");

            for (int i = 0; i < lines.Count; i++) Debug.Log("[Atmosphere] " + lines[i]);
            Debug.Log("[Atmosphere] " + all.ToLine());
            Debug.Log("[Atmosphere] SPEC §10 #8 " + (pass ? "PASS" : "FAIL") +
                " — highlights >" + HighlightByte + ": " + Pct(all.FractionAbove(HighlightByte)) +
                " (need > 0" + (comfortable ? ", comfortable" : ", MARGINAL: under " + Pct(ComfortableHighlightFraction)) + ")" +
                "; below " + NarrowBandByte + ": " + Pct(all.FractionBelow(NarrowBandByte)) + " (need < 95 %)");

            if (!string.IsNullOrEmpty(report))
            {
                string folder = Path.GetDirectoryName(report);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllText(report, json.ToString(), new UTF8Encoding(false));
                Debug.Log("ARTIFACT " + report);
            }
            if (gate && !pass) EditorApplication.Exit(1);
        }

        // ---------------------------------------------------------------- one frame

        private struct Frame
        {
            public string Name;
            public long[] Histogram;
            public long Pixels, Crushed, Blown;
            public double SaturationMean;

            public static Frame FromHistogram(string name, long[] histogram, long pixels, long crushed, long blown)
            {
                Frame f = new Frame();
                f.Name = name;
                f.Histogram = histogram;
                f.Pixels = pixels;
                f.Crushed = crushed;
                f.Blown = blown;
                f.SaturationMean = -1.0;
                return f;
            }

            public double FractionAbove(int b)
            {
                long n = 0;
                for (int i = b + 1; i < 256; i++) n += Histogram[i];
                return (double)n / Pixels;
            }

            public double FractionBelow(int b)
            {
                long n = 0;
                for (int i = 0; i < b && i < 256; i++) n += Histogram[i];
                return (double)n / Pixels;
            }

            public int Percentile(double p)
            {
                long want = (long)(Pixels * p);
                long seen = 0;
                for (int i = 0; i < 256; i++)
                {
                    seen += Histogram[i];
                    if (seen >= want) return i;
                }
                return 255;
            }

            public string ToLine()
            {
                return Name + "  p1 " + Percentile(0.01) + " p5 " + Percentile(0.05) + " p50 " + Percentile(0.50) +
                    " p95 " + Percentile(0.95) + " p99 " + Percentile(0.99) +
                    " | >" + NarrowBandByte + " " + Pct(1.0 - FractionBelow(NarrowBandByte)) +
                    " >128 " + Pct(FractionAbove(128)) + " >" + HighlightByte + " " + Pct(FractionAbove(HighlightByte)) +
                    " | crushed " + Pct((double)Crushed / Pixels) + " blown " + Pct((double)Blown / Pixels) +
                    (SaturationMean >= 0.0 ? " | sat " + SaturationMean.ToString("0.000", CultureInfo.InvariantCulture) : "");
            }

            public string ToJson()
            {
                StringBuilder b = new StringBuilder();
                b.Append("{\"name\":").Append(Quote(Name))
                 .Append(",\"pixels\":").Append(Pixels)
                 .Append(",\"p1\":").Append(Percentile(0.01)).Append(",\"p5\":").Append(Percentile(0.05))
                 .Append(",\"p50\":").Append(Percentile(0.50)).Append(",\"p95\":").Append(Percentile(0.95))
                 .Append(",\"p99\":").Append(Percentile(0.99))
                 .Append(",\"fractionAbove192\":").Append(Num(FractionAbove(192)))
                 .Append(",\"fractionAbove128\":").Append(Num(FractionAbove(128)))
                 .Append(",\"fractionBelow94\":").Append(Num(FractionBelow(94)))
                 .Append(",\"crushed\":").Append(Num((double)Crushed / Pixels))
                 .Append(",\"blown\":").Append(Num((double)Blown / Pixels));
                if (SaturationMean >= 0.0) b.Append(",\"saturationMean\":").Append(Num(SaturationMean));
                return b.Append('}').ToString();
            }
        }

        /// <summary>
        /// Reads one PNG and histograms its Rec.709 luma in sRGB BYTES — the same space AUDIT_atmosphere §6 measured,
        /// so the numbers are directly comparable to the ones the criterion was written against.
        /// <para>
        /// The texture is created linear:true so Unity performs no colour conversion on the file's bytes; GetPixels32
        /// then returns exactly what the PNG stores. This is a measurement of the capture, not of the pipeline.
        /// </para>
        /// </summary>
        private static bool TryMeasure(string path, out Frame frame)
        {
            frame = default(Frame);
            byte[] bytes;
            try { bytes = File.ReadAllBytes(path); }
            catch (IOException e) { Debug.LogWarning("[Atmosphere] unreadable " + path + ": " + e.Message); return false; }

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!ImageConversion.LoadImage(tex, bytes, false))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                Debug.LogWarning("[Atmosphere] not a readable image: " + path);
                return false;
            }
            Color32[] px = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);

            long[] hist = new long[256];
            long crushed = 0, blown = 0;
            double satSum = 0.0;
            for (int i = 0; i < px.Length; i++)
            {
                int r = px[i].r, g = px[i].g, b = px[i].b;
                int luma = (int)(0.2126 * r + 0.7152 * g + 0.0722 * b + 0.5);
                if (luma > 255) luma = 255;
                hist[luma]++;
                int max = r > g ? (r > b ? r : b) : (g > b ? g : b);
                int min = r < g ? (r < b ? r : b) : (g < b ? g : b);
                if (max <= CrushedMaxChannel) crushed++;
                if (luma >= BlownLuma) blown++;
                if (max > 0) satSum += (double)(max - min) / max;
            }
            frame = Frame.FromHistogram(Path.GetFileNameWithoutExtension(path), hist, px.Length, crushed, blown);
            frame.SaturationMean = satSum / px.Length;
            return true;
        }

        // ---------------------------------------------------------------- command line

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        private static bool HasFlag(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string Pct(double v) { return (v * 100.0).ToString("0.000", CultureInfo.InvariantCulture) + " %"; }
        private static string Num(double v) { return v.ToString("0.000000", CultureInfo.InvariantCulture); }
        private static string Quote(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
    }
}
