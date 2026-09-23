// Bellwrought.Tests.EditMode.Audio — shared fixtures for the Wave H audio tests.
//
// Two pieces, both deliberately independent of Unity's import pipeline:
//   * Wav reads the generated 16-bit PCM files straight off disk. AudioClip.GetData would be the obvious route and is
//     the wrong one: it answers for whatever Unity last imported, which is exactly the layer under test when the
//     question is "did the asset that shipped actually contain a sound".
//   * RecordingSink is an IAudioSink backed by the SHIPPED AudioCueLibrary asset, so a test can run the real binder
//     decision (CombatAudioBinder.PlayTelegraph) against the real cue data with no scene, no AudioSource and no boss.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Audio
{
    /// <summary>A generated WAV, measured the same way Tools/audio/measure_sfx.py measures it.</summary>
    public sealed class Wav
    {
        public string Name;
        public int SampleRate;
        public float[] Samples;

        public float Seconds { get { return SampleRate > 0 ? (float)Samples.Length / SampleRate : 0f; } }

        public float Peak
        {
            get
            {
                float p = 0f;
                for (int i = 0; i < Samples.Length; i++) { float a = Samples[i] < 0f ? -Samples[i] : Samples[i]; if (a > p) p = a; }
                return p;
            }
        }

        public float Rms
        {
            get
            {
                double sum = 0.0;
                for (int i = 0; i < Samples.Length; i++) sum += (double)Samples[i] * Samples[i];
                return Samples.Length == 0 ? 0f : (float)Math.Sqrt(sum / Samples.Length);
            }
        }

        public float PeakDbfs { get { return Dbfs(Peak); } }
        public float RmsDbfs { get { return Dbfs(Rms); } }

        public static float Dbfs(float linear)
        {
            return linear <= 1e-9f ? -120f : 20f * Mathf.Log10(linear);
        }

        /// <summary>
        /// Amplitude-weighted spectral centroid, the same statistic Tools/audio/measure_sfx.py reports, so the numbers
        /// in Docs/WaveH/H3_VOICE.md and the numbers these tests assert on are the same numbers.
        ///
        /// Deliberately NOT windowed across the whole clip: a full Hann puts near-zero weight on sample 0, which is
        /// exactly where an impact's transient lives, so it would report the colour of the tail and call it the hit's.
        /// The taper is 2 ms at each edge. The clip is capped at 4 s and zero-padded to a power of two for the radix-2
        /// transform; padding interpolates the spectrum and does not move the centroid.
        /// </summary>
        public float CentroidHz()
        {
            int n0 = Mathf.Min(Samples.Length, SampleRate * 4);
            if (n0 < 64) return 0f;
            int n = 1;
            while (n < n0) n *= 2;
            double[] re = new double[n];
            double[] im = new double[n];
            int edge = Mathf.Min(n0 / 8, Mathf.Max(8, Mathf.RoundToInt(0.002f * SampleRate)));
            for (int i = 0; i < n0; i++) re[i] = Samples[i];
            for (int i = 0; i < edge; i++)
            {
                double w = 0.5 - 0.5 * Math.Cos(Math.PI * i / edge);
                re[i] *= w;
                re[n0 - 1 - i] *= w;
            }
            Fft(re, im);
            double weighted = 0.0, total = 0.0;
            for (int k = 0; k <= n / 2; k++)
            {
                double mag = Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                weighted += mag * ((double)k * SampleRate / n);
                total += mag;
            }
            return total <= 1e-12 ? 0f : (float)(weighted / total);
        }

        /// <summary>In-place iterative radix-2 Cooley-Tukey. Length must be a power of two.</summary>
        private static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i >= j) continue;
                double tr = re[i]; re[i] = re[j]; re[j] = tr;
                double ti = im[i]; im[i] = im[j]; im[j] = ti;
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2.0 * Math.PI / len;
                double wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1.0, ci = 0.0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = i + k + len / 2;
                        double xr = re[b] * cr - im[b] * ci;
                        double xi = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi;
                        re[a] += xr; im[a] += xi;
                        double nr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr;
                        cr = nr;
                    }
                }
            }
        }

        /// <summary>
        /// How audible the wrap from the last sample to the first is, in dB relative to the clip's own RMS. A loop
        /// built by construction scores far below 0; a hard cut scores near it.
        /// </summary>
        public float LoopSeamDb()
        {
            if (Samples.Length < 64) return 0f;
            float step = Mathf.Abs(Samples[0] - Samples[Samples.Length - 1]);
            float[] diffs = new float[Samples.Length - 1];
            for (int i = 1; i < Samples.Length; i++) diffs[i - 1] = Mathf.Abs(Samples[i] - Samples[i - 1]);
            Array.Sort(diffs);
            float typical = diffs[diffs.Length / 2] + 1e-9f;
            float excess = Mathf.Max(step - typical, 0f);
            return Dbfs(excess / (Rms + 1e-9f));
        }

        public static Wav Read(string fullPath)
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F')
                throw new IOException(fullPath + ": not a RIFF file");
            int sampleRate = 0, channels = 1, bits = 16, dataStart = -1, dataLength = 0;
            int p = 12;
            while (p + 8 <= bytes.Length)
            {
                string id = "" + (char)bytes[p] + (char)bytes[p + 1] + (char)bytes[p + 2] + (char)bytes[p + 3];
                int size = BitConverter.ToInt32(bytes, p + 4);
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, p + 10);
                    sampleRate = BitConverter.ToInt32(bytes, p + 12);
                    bits = BitConverter.ToInt16(bytes, p + 22);
                }
                else if (id == "data") { dataStart = p + 8; dataLength = size; }
                p += 8 + size + (size & 1);
            }
            if (dataStart < 0 || bits != 16) throw new IOException(fullPath + ": expected 16-bit PCM with a data chunk");
            int frames = dataLength / 2 / Mathf.Max(1, channels);
            float[] samples = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                int acc = 0;
                for (int c = 0; c < channels; c++) acc += BitConverter.ToInt16(bytes, dataStart + (i * channels + c) * 2);
                samples[i] = acc / (32768f * channels);
            }
            return new Wav { Name = Path.GetFileName(fullPath), SampleRate = sampleRate, Samples = samples };
        }
    }

    /// <summary>The generated audio manifest, read off disk (never through the AssetDatabase).</summary>
    public static class Manifest
    {
        public static string Folder { get { return Path.Combine(Application.dataPath, "Bellwrought", "Audio", "Generated"); } }
        public static string Path_ { get { return Path.Combine(Folder, "manifest.json"); } }

        public static AudioLibraryGenerator.ManifestFile Load()
        {
            return JsonUtility.FromJson<AudioLibraryGenerator.ManifestFile>(File.ReadAllText(Path_));
        }

        public static AudioLibraryGenerator.ManifestCue Cue(AudioLibraryGenerator.ManifestFile m, string id)
        {
            for (int i = 0; i < m.cues.Length; i++) if (m.cues[i].id == id) return m.cues[i];
            return null;
        }

        /// <summary>Every file of a cue, measured. Throws when the cue is not in the manifest.</summary>
        public static List<Wav> Read(AudioLibraryGenerator.ManifestFile m, string id)
        {
            AudioLibraryGenerator.ManifestCue c = Cue(m, id);
            if (c == null) throw new IOException("cue not in manifest: " + id);
            List<Wav> wavs = new List<Wav>(c.files.Length);
            for (int i = 0; i < c.files.Length; i++) wavs.Add(Wav.Read(System.IO.Path.Combine(Folder, c.files[i])));
            return wavs;
        }
    }

    /// <summary>
    /// An <see cref="IAudioSink"/> whose Play() succeeds exactly when the SHIPPED AudioCueLibrary knows the cue and has
    /// a clip bound for it — so running the binder's own decision through this answers "what would the player hear",
    /// not "what does the code intend".
    /// </summary>
    public sealed class RecordingSink : IAudioSink
    {
        private readonly AudioCueLibrary _library;
        public readonly List<string> Played = new List<string>();
        public readonly List<string> Loops = new List<string>();
        public readonly List<string> FadedOut = new List<string>();
        public readonly List<float> FadeInSeconds = new List<float>();
        public readonly List<float> FadeOutSeconds = new List<float>();
        /// <summary>Cue ids this sink pretends to have even when the library does not (director tests).</summary>
        public bool AcceptAnything;

        public RecordingSink() : this(LoadLibrary()) { }

        public RecordingSink(AudioCueLibrary library)
        {
            _library = library;
        }

        public static AudioCueLibrary LoadLibrary()
        {
            return AssetDatabase.LoadAssetAtPath<AudioCueLibrary>(PresentationEditorPaths.AudioLibraryPath);
        }

        public bool Knows(string cueId)
        {
            if (AcceptAnything) return true;
            AudioCueEntry entry;
            return _library != null && _library.TryGet(cueId, out entry) && entry.HasClips;
        }

        public bool Play(string cueId, Vector3 worldPos, float intensity01, long tick)
        {
            if (!Knows(cueId)) return false;
            Played.Add(cueId);
            return true;
        }

        public bool PlayUi(string cueId, long tick) { return Play(cueId, Vector3.zero, 1f, tick); }

        public bool PlayLoop(string cueId, float fadeInSeconds, long tick)
        {
            if (!Knows(cueId)) return false;
            Loops.Add(cueId);
            FadeInSeconds.Add(fadeInSeconds);
            return true;
        }

        public void FadeOutCue(string cueId, float seconds)
        {
            FadedOut.Add(cueId);
            FadeOutSeconds.Add(seconds);
        }

        public bool IsCuePlaying(string cueId)
        {
            for (int i = Loops.Count - 1; i >= 0; i--) if (Loops[i] == cueId) return true;
            return false;
        }

        public void Duck(AudioBus bus, float db, float seconds) { }

        public void Clear()
        {
            Played.Clear();
            Loops.Clear();
            FadedOut.Clear();
            FadeInSeconds.Clear();
            FadeOutSeconds.Clear();
        }
    }
}
