// Bellwrought.Diagnostics — F2 capture menu: pick a named scenario, seed, kind and cameras; runs Bellwrought.Capture's
// ScenarioRunner in-process (no quit) and shows the exit code and output paths. Dev builds only.
using System;
using System.Globalization;
using System.IO;
using Bellwrought.Capture;
using UnityEngine;

namespace Bellwrought.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class CaptureMenu : MonoBehaviour
    {
        [SerializeField] private ScenarioRunner runner;
        [SerializeField] private bool visible;

        private int _scenarioIndex;
        private string _seedText = "1";
        private int _kindIndex = 1; // contact
        private readonly bool[] _cameraOn = { true, true, true, true, true };
        private string _outDir = "";
        private string _status = "";
        private static readonly string[] KindNames = { "none", "contact", "perf", "memory" };

        public bool Visible => visible;

        public void Toggle()
        {
            visible = !visible;
            if (visible && _outDir.Length == 0) _outDir = Path.Combine(Application.persistentDataPath, "bw-out");
        }

        private void OnGUI()
        {
            if (!visible) return;
            GUILayout.BeginArea(new Rect(Screen.width - 460, 8, 452, 520), GUI.skin.box);
            GUILayout.Label("F2 CAPTURE" + (runner == null ? "  (no ScenarioRunner wired)" : ""));
            if (runner == null) { GUILayout.EndArea(); return; }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(28))) _scenarioIndex = (_scenarioIndex + ScenarioCatalog.Names.Length - 1) % ScenarioCatalog.Names.Length;
            GUILayout.Label(ScenarioCatalog.Names[_scenarioIndex]);
            if (GUILayout.Button(">", GUILayout.Width(28))) _scenarioIndex = (_scenarioIndex + 1) % ScenarioCatalog.Names.Length;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("seed", GUILayout.Width(60));
            _seedText = GUILayout.TextField(_seedText, GUILayout.Width(120));
            GUILayout.Label("kind", GUILayout.Width(40));
            _kindIndex = GUILayout.SelectionGrid(_kindIndex, KindNames, 4);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("cameras", GUILayout.Width(60));
            for (int i = 0; i < ScenarioCatalog.AllCameras.Length; i++) _cameraOn[i] = GUILayout.Toggle(_cameraOn[i], ScenarioCatalog.AllCameras[i]);
            GUILayout.EndHorizontal();
            GUILayout.Label("out dir");
            _outDir = GUILayout.TextField(_outDir);
            GUI.enabled = runner.Status != ScenarioRunner.RunnerStatus.Running;
            if (GUILayout.Button("Run scenario")) StartRun();
            GUI.enabled = runner.Status == ScenarioRunner.RunnerStatus.Running;
            if (GUILayout.Button("Stop (finish now)")) runner.Finish(QaExit.Pass);
            GUI.enabled = true;
            GUILayout.Label("status: " + runner.Status + (runner.Status == ScenarioRunner.RunnerStatus.Finished ? "  exit " + runner.ExitCode + " (" + QaExit.Describe(runner.ExitCode) + ")" : "") + "  ticks " + runner.Ticks);
            if (runner.Status == ScenarioRunner.RunnerStatus.Running && runner.Frames != null) GUILayout.Label("frames " + runner.Frames.FrameIndex + " written " + runner.Frames.FramesWritten + " pending " + runner.Frames.PendingCount);
            if (runner.Analysis != null && runner.Status == ScenarioRunner.RunnerStatus.Finished)
                GUILayout.Label("analysis: contactPass " + runner.Analysis.ContactPass + " flags " + runner.Analysis.TotalFlags + " hits " + runner.Analysis.Hits + " mean contact->outcome " + runner.Analysis.MeanContactToOutcomeTicks.ToString("0.00", CultureInfo.InvariantCulture) + "t");
            if (!string.IsNullOrEmpty(runner.AnalysisPath)) GUILayout.Label(runner.AnalysisPath);
            if (!string.IsNullOrEmpty(runner.RecordPath)) GUILayout.Label(runner.RecordPath);
            for (int i = 0; i < runner.Notes.Count; i++) GUILayout.Label("note: " + runner.Notes[i]);
            if (_status.Length > 0) GUILayout.Label(_status);
            GUILayout.EndArea();
        }

        private void StartRun()
        {
            string name = ScenarioCatalog.Names[_scenarioIndex];
            ScenarioDefinition def;
            string problem;
            if (!ScenarioCatalog.TryGet(name, out def, out problem)) { _status = problem; return; }
            uint seed;
            bool hasSeed = uint.TryParse(_seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed);
            System.Collections.Generic.List<string> cams = new System.Collections.Generic.List<string>();
            for (int i = 0; i < ScenarioCatalog.AllCameras.Length; i++) if (_cameraOn[i]) cams.Add(ScenarioCatalog.AllCameras[i]);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string outDir = Path.Combine(_outDir, name + "_" + stamp);
            runner.ExitOnFinish = false;
            bool ok = runner.Run(def, (CaptureKind)_kindIndex, outDir, cams.ToArray(), 600f, "", Path.Combine(outDir, "snapshots"), seed, hasSeed, -1);
            _status = ok ? "running " + name + " -> " + outDir : "could not start (see console)";
        }

        public void Bind(ScenarioRunner r)
        {
            runner = r;
        }
    }
}
