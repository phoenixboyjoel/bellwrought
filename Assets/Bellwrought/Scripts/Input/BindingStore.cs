// Bellwrought.Input — persistence seam for binding overrides and controls settings (A6 §4.2: JSON in a file, never PlayerPrefs).
// B1's SettingsService may implement IBindingStore later; nothing here depends on it (F1-03 brief).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Bellwrought.Input
{
    public interface IBindingStore
    {
        bool TryRead(string key, out string json);
        void Write(string key, string json);
        void Delete(string key);
    }

    public static class BindingStoreKeys
    {
        /// <summary>InputActionAsset.SaveBindingOverridesAsJson output.</summary>
        public const string Bindings = "bindings";
        /// <summary>ControlsSettings JSON (dead zones, response, hold/toggle, vibration, glyph family).</summary>
        public const string Controls = "controls";
    }

    /// <summary>In-memory store for tests and for the first boot before any file exists.</summary>
    public sealed class MemoryBindingStore : IBindingStore
    {
        private readonly Dictionary<string, string> _data = new Dictionary<string, string>(StringComparer.Ordinal);

        public int Count => _data.Count;
        public int Writes { get; private set; }

        public bool TryRead(string key, out string json) => _data.TryGetValue(key, out json);

        public void Write(string key, string json)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            _data[key] = json ?? "";
            Writes++;
        }

        public void Delete(string key) => _data.Remove(key);
    }

    /// <summary>
    /// One UTF-8 JSON file per key under a directory (Application.persistentDataPath/Input by default). Writes are atomic:
    /// temp file, then File.Replace (or Move when no previous file exists), so a crash mid-write never leaves a torn file.
    /// A previous file is kept as <c>.bak</c>. Never throws on read: unreadable files behave as absent (and are logged in dev).
    /// </summary>
    public sealed class FileBindingStore : IBindingStore
    {
        private readonly string _directory;
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public FileBindingStore(string directory)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("directory required", nameof(directory));
            _directory = directory;
        }

        public string Directory => _directory;

        public string PathFor(string key)
        {
            ValidateKey(key);
            return Path.Combine(_directory, key + ".json");
        }

        public bool TryRead(string key, out string json)
        {
            json = null;
            string path = PathFor(key);
            try
            {
                if (!File.Exists(path)) return false;
                json = File.ReadAllText(path, Utf8NoBom);
                return true;
            }
            catch (Exception ex)
            {
                Bellwrought.Core.DevLog.Warn("Input", "binding store read failed for " + path + ": " + ex.Message);
                json = null;
                return false;
            }
        }

        public void Write(string key, string json)
        {
            string path = PathFor(key);
            System.IO.Directory.CreateDirectory(_directory);
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            File.WriteAllText(tmp, json ?? "", Utf8NoBom);
            if (File.Exists(path))
            {
                File.Replace(tmp, path, bak, true);
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public void Delete(string key)
        {
            string path = PathFor(key);
            if (File.Exists(path)) File.Delete(path);
        }

        private static void ValidateKey(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("key required", nameof(key));
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) throw new ArgumentException("key must be [A-Za-z0-9_-]: " + key, nameof(key));
            }
        }
    }
}
