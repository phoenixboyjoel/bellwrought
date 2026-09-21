// Bellwrought.Settings.Editor — pictures of the settings screen, because "the settings screen is legible" must be a
// picture and not a claim. Modelled on D2's MenuPreviewCapture for exactly the reason that file gives: PlayMode tests
// run under -batchmode, where the Game view is never rendered and ScreenCapture produces nothing.
//
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -quit \
//     -executeMethod Bellwrought.Settings.Editor.SettingsPreviewCapture.Capture -bwSettingsShots <outputDir>
//
// It writes no asset, is not a [ContentGenerator], and never saves a scene. Output goes to Logs/ (gitignored).
//
// What is faked, and it is the same two things D2 had to fake: the EventSystem does not run in edit mode, so the
// focused row is painted by hand with exactly MenuTheme's ColorTint values; and the screen's OnAttached has not run,
// so EditorPopulateForPreview fills it. Layout, type, palette and canvas order are the shipped scene, untouched.
using System;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Menus;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Settings.Editor
{
    using Camera = UnityEngine.Camera;

    public static class SettingsPreviewCapture
    {
        public const string OutputArgument = "-bwSettingsShots";
        public const int Width = 1920;
        public const int Height = 1080;

        [MenuItem("Bellwrought/Menus/Capture Settings Preview")]
        public static void CaptureSettings()
        {
            Run(DefaultDir());
        }

        public static void Capture()
        {
            string dir = ReadArgument(OutputArgument);
            if (string.IsNullOrEmpty(dir)) dir = DefaultDir();
            int written = Run(dir);
            Debug.Log("[SettingsPreview] wrote " + written + " image(s) to " + dir);
        }

        private static string DefaultDir()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), Path.Combine("Logs", Path.Combine("offline", "d3")));
        }

        private static int Run(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            int written = 0;
            if (!OpenPair(ScenePaths.Hub)) return 0;

            // The cloister behind the menu, framed the way D2 framed its own shots so the two sets are comparable.
            Vector3 spawn = new Vector3(0f, 0f, -9.6f);
            Vector3 look = spawn + Vector3.up * 1.2f;
            Vector3 pos = look + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 17f;

            for (int t = 0; t < SettingsOptionTable.TabNames.Length; t++)
            {
                string name = "settings_" + SettingsOptionTable.TabNames[t].ToLowerInvariant();
                if (Shot(name, outputDir, pos, look, 28f, (SettingsTab)t, 0, false)) written++;
            }
            // The row under focus, and the one state that has to exist or a bad resolution is unrecoverable.
            if (Shot("settings_display_focus_row3", outputDir, pos, look, 28f, SettingsTab.Display, 3, false)) written++;
            if (Shot("settings_display_revert_banner", outputDir, pos, look, 28f, SettingsTab.Display, 1, true)) written++;
            return written;
        }

        private static bool OpenPair(string contentScene)
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            if (!File.Exists(Path.Combine(root, contentScene.Replace('/', Path.DirectorySeparatorChar))))
            {
                Debug.LogWarning("[SettingsPreview] " + contentScene + " is not on disk; skipping");
                return false;
            }
            Scene content = EditorSceneManager.OpenScene(contentScene, OpenSceneMode.Single);
            if (!content.IsValid()) { Debug.LogWarning("[SettingsPreview] could not open " + contentScene); return false; }
            Scene boot = EditorSceneManager.OpenScene(ScenePaths.Bootstrap, OpenSceneMode.Additive);
            if (!boot.IsValid()) { Debug.LogWarning("[SettingsPreview] could not open " + ScenePaths.Bootstrap); return false; }
            return true;
        }

        private static bool Shot(string name, string outputDir, Vector3 position, Vector3 lookAt, float fov,
            SettingsTab tab, int focusRow, bool showBanner)
        {
            MenuScreenStack stack = UnityEngine.Object.FindFirstObjectByType<MenuScreenStack>(FindObjectsInactive.Include);
            if (stack == null) { Debug.LogWarning("[SettingsPreview] no MenuScreenStack in Bootstrap"); return false; }
            SettingsScreen screen = UnityEngine.Object.FindFirstObjectByType<SettingsScreen>(FindObjectsInactive.Include);
            if (screen == null) { Debug.LogWarning("[SettingsPreview] no SettingsScreen in Bootstrap; run the generator"); return false; }
            Canvas canvas = stack.GetComponent<Canvas>();
            if (canvas == null) { Debug.LogWarning("[SettingsPreview] the stack has no canvas"); return false; }

            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            bool previousEnabled = canvas.enabled;
            MenuScreen[] screens = stack.GetComponentsInChildren<MenuScreen>(true);
            GameObject go = new GameObject("SettingsPreviewCamera");
            RenderTexture rt = null;
            Texture2D image = null;
            try
            {
                go.transform.position = position;
                go.transform.LookAt(lookAt, Vector3.up);
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.022f, 0.03f, 1f);
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data != null) { data.renderPostProcessing = true; data.renderShadows = true; }

                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;

                canvas.enabled = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1.0f;

                for (int i = 0; i < screens.Length; i++) screens[i].gameObject.SetActive(screens[i] == (object)screen);
                screen.transform.SetAsLastSibling();
                screen.EditorPopulateForPreview(SettingsScreenGenerator.PreviewEnvironment(), tab);
                if (showBanner) StageAWindowChange(screen);
                ApplyFocus(screen, focusRow, showBanner);

                Canvas.ForceUpdateCanvases();
                TextMeshProUGUI[] texts = canvas.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < texts.Length; i++) texts[i].ForceMeshUpdate(true, true);
                Canvas.ForceUpdateCanvases();

                cam.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                cam.targetTexture = null;

                string path = Path.Combine(outputDir, name + ".png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log("[SettingsPreview] " + path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SettingsPreview] " + name + " failed: " + ex.Message);
                return false;
            }
            finally
            {
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                UnityEngine.Object.DestroyImmediate(go);
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.enabled = previousEnabled;
                for (int i = 0; i < screens.Length; i++) screens[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Drives the real staged-apply path so the banner in the picture is the banner the player gets.</summary>
        private static void StageAWindowChange(SettingsScreen screen)
        {
            SettingsOption[] options = SettingsOptionTable.Build(SettingsTab.Display, SettingsScreenGenerator.PreviewEnvironment());
            for (int i = 0; i < options.Length; i++)
            {
                if (!options[i].StagesWindow) continue;
                screen.Adjust(options[i], 1);
                break;
            }
            screen.ApplyDisplayDraft();
        }

        /// <summary>The EventSystem does not run in edit mode; paint the focused control the way uGUI's ColorTint would.</summary>
        private static void ApplyFocus(SettingsScreen screen, int focusRow, bool bannerFocus)
        {
            Button focused = null;
            if (bannerFocus) focused = screen.KeepButton;
            else if (focusRow >= 0 && focusRow < screen.Rows.Length && screen.Rows[focusRow] != null) focused = screen.Rows[focusRow].Button;
            Button[] buttons = screen.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = buttons[i] == focused;
                Image plate = buttons[i].targetGraphic as Image;
                if (plate != null) plate.color = on ? MenuTheme.ButtonSelected : (buttons[i].interactable ? MenuTheme.ButtonNormal : MenuTheme.ButtonDisabled);
                Transform caret = buttons[i].transform.Find("Caret");
                Graphic caretGraphic = caret != null ? caret.GetComponent<Graphic>() : null;
                if (caretGraphic != null) caretGraphic.enabled = on;
            }
        }

        private static string ReadArgument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
