// Bellwrought.Tests.EditMode.Settings — the unscaled-time gate for D3's folders.
//
// D2 wrote the equivalent audit (MenuAssetTests.NoMenuCodeUsesScaledTime) and scans only its own two folders. This is
// the same gate over the folders this lane owns, and it matters more here than anywhere: the settings screen's revert
// countdown is the one timer in the project whose failure mode is a player who cannot get back to a usable display
// mode. At Time.timeScale 0 — which is when the pause menu exists — Time.deltaTime is 0, Time.time never advances and
// WaitForSeconds never returns, so a single scaled read in this assembly is an unrecoverable resolution change.
//
// A grep is crude. It is also the only gate that cannot be argued with.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Settings
{
    [TestFixture]
    [Category("F2")]
    [Category("Settings")]
    public sealed class SettingsSourceAuditTests
    {
        private static readonly string[] Folders =
        {
            "Bellwrought/Scripts/UI/Settings",
            "Bellwrought/Scripts/UI/Accessibility",
            "Bellwrought/Scripts/Core/Save",
        };

        [Test]
        public void NoSettingsCodeUsesScaledTime()
        {
            // Time.unscaledDeltaTime / unscaledTime / realtimeSinceStartup / frameCount / timeScale are all fine; the
            // negative lookahead keeps them out. WaitForSeconds(...) is caught by name (WaitForSecondsRealtime is not,
            // because the "Realtime" suffix makes the token different).
            Regex scaled = new Regex(@"Time\.(?!unscaled|frameCount|realtimeSinceStartup|timeScale\b)(deltaTime|time\b|fixedDeltaTime|fixedTime|smoothDeltaTime)|\bWaitForSeconds\s*\(");
            List<string> offenders = new List<string>();
            int scanned = 0;
            for (int f = 0; f < Folders.Length; f++)
            {
                string dir = Path.Combine(Application.dataPath, Folders[f]);
                Assert.IsTrue(Directory.Exists(dir), "missing " + dir);
                string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    scanned++;
                    string[] lines = File.ReadAllLines(files[i]);
                    for (int l = 0; l < lines.Length; l++)
                    {
                        string line = lines[l];
                        int comment = line.IndexOf("//", System.StringComparison.Ordinal);
                        string code = comment >= 0 ? line.Substring(0, comment) : line;
                        if (scaled.IsMatch(code)) offenders.Add(Path.GetFileName(files[i]) + ":" + (l + 1) + "  " + line.Trim());
                    }
                }
            }
            Assert.Greater(scanned, 10, "the audit found almost no settings source; the folders moved");
            Assert.IsEmpty(offenders,
                "settings code must use unscaled time — the settings screen exists precisely when Time.timeScale is 0, " +
                "and its display-revert countdown is the one timer whose failure is unrecoverable:\n" + string.Join("\n", offenders.ToArray()));
        }

        [Test]
        public void TheRevertCountdownIsReadFromUnscaledTime()
        {
            // The grep above proves the absence of the wrong thing; this proves the presence of the right one, so a
            // countdown that silently stopped reading a clock at all would still fail.
            string path = Path.Combine(Application.dataPath, "Bellwrought/Scripts/UI/Settings/SettingsScreen.cs");
            Assert.IsTrue(File.Exists(path), path);
            string source = File.ReadAllText(path);
            StringAssert.Contains("Time.unscaledTime", source, "the display-revert deadline must be measured on unscaled time");
            Assert.Greater(Bellwrought.Settings.SettingsScreen.RevertSeconds, 5f, "a revert window shorter than five seconds is not a window");
            Assert.Less(Bellwrought.Settings.SettingsScreen.RevertSeconds, 60f, "a minute staring at a black screen is a bug report");
        }

        [Test]
        public void NothingInTheLaneReadsTheOldSeparateControlsFile()
        {
            // "Delete the duplication rather than sync it": ControlsSettings must reach the document first and use the
            // binding store only as a fallback. If a second reader of BindingStoreKeys.Controls ever appears in this
            // lane's folders, the two stores are back.
            string path = Path.Combine(Application.dataPath, "Bellwrought/Scripts/Input/ControlsSettings.cs");
            Assert.IsTrue(File.Exists(path), path);
            string source = File.ReadAllText(path);
            StringAssert.Contains("SettingsService owner = Owner;", source, "Load/Save must consult the settings owner first");
            int storeReads = new Regex(@"store\.TryRead\(").Matches(source).Count;
            int storeWrites = new Regex(@"store\.Write\(").Matches(source).Count;
            Assert.AreEqual(1, storeReads, "exactly one fallback read");
            Assert.AreEqual(1, storeWrites, "exactly one fallback write");
        }
    }
}
