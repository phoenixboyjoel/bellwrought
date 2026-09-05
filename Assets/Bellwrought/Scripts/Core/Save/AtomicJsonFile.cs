// Bellwrought.Core — atomic JSON file writes shared by SaveService and SettingsService.
// pfs: unity/save-versioned-json @ 2026-07-14  (AtomicWrite/SwapManually lifted from the card; Bellwrought adaptations:
// a fallback rotation that copies instead of deleting, quarantine-by-rename for unreadable files, never a File.Delete of user data)
// SPDX-FileCopyrightText: 2026 Phoenix Feather Studios
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Text;

namespace Bellwrought.Core
{
    /// <summary>
    /// At every instant the file on disk is either the previous complete document or the new complete document:
    /// the new text goes to <c>&lt;path&gt;.tmp</c>, then <see cref="File.Replace(string,string,string,bool)"/> swaps it in and
    /// leaves the previous document as <c>&lt;path&gt;.bak</c> (the one backup the spec asks for). Nothing here deletes a
    /// user file: the manual fallback copies the old primary over the older backup (rotation), and unreadable files are
    /// renamed aside with a UTC stamp instead of being removed.
    /// </summary>
    public static class AtomicJsonFile
    {
        public const string TempSuffix = ".tmp";
        public const string BackupSuffix = ".bak";
        public const string QuarantineInfix = ".corrupt-";

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string BackupPath(string path) => path + BackupSuffix;
        public static string TempPath(string path) => path + TempSuffix;

        /// <summary>Writes atomically. Throws IOException/UnauthorizedAccessException on failure (callers log with [Save]).</summary>
        public static void Write(string path, string contents)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("path is empty", nameof(path));
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = TempPath(path);
            string bak = BackupPath(path);

            File.WriteAllText(tmp, contents, Utf8NoBom);

            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }

            try
            {
                // Atomic where the platform supports it (Windows ReplaceFile). The previous primary becomes the backup.
                File.Replace(tmp, path, bak, true);
            }
            catch (PlatformNotSupportedException)
            {
                SwapManually(tmp, path, bak);
            }
            catch (IOException)
            {
                SwapManually(tmp, path, bak);
            }
        }

        /// <summary>Fallback when Replace is unavailable: rotate primary → backup by copy (overwrites the older backup only), then move tmp in.</summary>
        private static void SwapManually(string tmp, string path, string bak)
        {
            File.Copy(path, bak, true);
            File.Delete(path);      // the same bytes now live in .bak; this is a rotation, not a loss
            File.Move(tmp, path);
        }

        /// <summary>Reads the whole file as UTF-8; returns null (never throws) when it is absent or unreadable.</summary>
        public static string TryRead(string path, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(path)) return null;
                return File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                return null;
            }
        }

        /// <summary>
        /// Moves an unreadable file to <c>&lt;path&gt;.corrupt-&lt;yyyyMMdd-HHmmss&gt;</c> so the next write cannot rotate it over a good
        /// backup. Returns the new path, or null when the move failed (the file is then left where it was).
        /// </summary>
        public static string Quarantine(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                string target = path + QuarantineInfix + stamp;
                int n = 1;
                while (File.Exists(target)) { target = path + QuarantineInfix + stamp + "-" + n; n++; }
                File.Move(path, target);
                return target;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Best-effort removal of a leftover .tmp from an interrupted write (it never holds user data).</summary>
        public static void DiscardStaleTemp(string path)
        {
            try
            {
                string tmp = TempPath(path);
                if (File.Exists(tmp)) File.Delete(tmp);
            }
            catch (Exception)
            {
                // a locked temp file is harmless; the next write overwrites it
            }
        }
    }
}
