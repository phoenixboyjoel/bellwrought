// Bellwrought.Menus.Editor — an editor-only look at the D2 menus. It is NOT a content generator (it writes no asset and
// never runs during regenerate): it opens a content scene, opens Bootstrap on top of it, points one camera at both the
// world and the menu canvas, and writes PNGs. Its whole purpose is that "the pause menu is legible" should be a picture
// rather than a claim — PlayMode tests here run under -batchmode, where the Game view is never rendered and
// ScreenCapture produces nothing.
//
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -quit \
//     -executeMethod Bellwrought.Menus.Editor.MenuPreviewCapture.Capture -bwMenuShots <outputDir>
//
// Output goes outside the asset tree (Logs/ is gitignored), so no PNG lands in the repo.
//
// Two things have to be faked because this is edit mode, and both are called out on the image:
//   * the EventSystem does not run, so the focused row's plate colour and caret are set by hand to exactly the values
//     MenuTheme gives uGUI's ColorTint block;
//   * the screens' OnAttached has not run, so any text a screen fills in at runtime is written here instead.
// Everything else — layout, type, palette, canvas order — is the shipped scene, untouched.
using System;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Menus.Editor
{
    using Camera = UnityEngine.Camera;

    public static class MenuPreviewCapture
    {
        public const string OutputArgument = "-bwMenuShots";
        public const int Width = 1920;
        public const int Height = 1080;

        [MenuItem("Bellwrought/Menus/Capture Menu Preview")]
        public static void CaptureMenu()
        {
            Run(DefaultDir());
        }

        public static void Capture()
        {
            string dir = ReadArgument(OutputArgument);
            if (string.IsNullOrEmpty(dir)) dir = DefaultDir();
            int written = Run(dir);
            Debug.Log("[MenuPreview] wrote " + written + " image(s) to " + dir);
        }

        private static string DefaultDir()
        {
            return Path.Combine(Path.GetDirectoryName(Application.dataPath), Path.Combine("Logs", Path.Combine("offline", "d2")));
        }

        private static int Run(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            int written = 0;

            // ---- the pause menu over the cloister: the shot that answers "can I read this over a lit scene?"
            if (OpenPair(ScenePaths.Hub))
            {
                Vector3 spawn = new Vector3(0f, 0f, -9.6f);
                Vector3 look = spawn + Vector3.up * 1.2f;
                Vector3 pos = look + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 17f;
                if (Shot("menu_pause_over_hub", outputDir, pos, look, 28f, MenuTheme.Pause, "Resume", null)) written++;
                if (Shot("menu_confirm_over_hub", outputDir, pos, look, 28f, MenuTheme.Confirm, "Cancel",
                    "Leave the fight and return to The Unrung Cloister?")) written++;
                if (Shot("menu_settings_over_hub", outputDir, pos, look, 28f, MenuTheme.Settings, "Back", null)) written++;
            }

            // ---- the title, on the scene that now exists because of it
            if (OpenPair(ScenePaths.Title))
            {
                Camera titleCamera = FindTitleCamera();
                Vector3 pos = titleCamera != null ? titleCamera.transform.position : new Vector3(-1.2f, 3.1f, -9.4f);
                Vector3 look = pos + (titleCamera != null ? titleCamera.transform.forward : Vector3.forward) * 10f;
                float fov = titleCamera != null ? titleCamera.fieldOfView : 40f;
                if (Shot("menu_title", outputDir, pos, look, fov, MenuTheme.Title, "Continue", null)) written++;
            }
            return written;
        }

        /// <summary>Opens a content scene, then Bootstrap additively on top of it (the way the game actually runs).</summary>
        private static bool OpenPair(string contentScene)
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            if (!File.Exists(Path.Combine(root, contentScene.Replace('/', Path.DirectorySeparatorChar))))
            {
                Debug.LogWarning("[MenuPreview] " + contentScene + " is not on disk; skipping its shots");
                return false;
            }
            Scene content = EditorSceneManager.OpenScene(contentScene, OpenSceneMode.Single);
            if (!content.IsValid()) { Debug.LogWarning("[MenuPreview] could not open " + contentScene); return false; }
            Scene boot = EditorSceneManager.OpenScene(ScenePaths.Bootstrap, OpenSceneMode.Additive);
            if (!boot.IsValid()) { Debug.LogWarning("[MenuPreview] could not open " + ScenePaths.Bootstrap); return false; }
            return true;
        }

        private static Camera FindTitleCamera()
        {
            TitleSceneRoot root = UnityEngine.Object.FindFirstObjectByType<TitleSceneRoot>(FindObjectsInactive.Include);
            if (root != null && root.TitleCamera != null) return root.TitleCamera;
            return UnityEngine.Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
        }

        private static bool Shot(string name, string outputDir, Vector3 position, Vector3 lookAt, float fov,
            string screenId, string focusButtonName, string promptText)
        {
            MenuScreenStack stack = UnityEngine.Object.FindFirstObjectByType<MenuScreenStack>(FindObjectsInactive.Include);
            if (stack == null) { Debug.LogWarning("[MenuPreview] no MenuScreenStack in Bootstrap"); return false; }
            Canvas canvas = stack.GetComponent<Canvas>();
            if (canvas == null) { Debug.LogWarning("[MenuPreview] the stack has no canvas"); return false; }

            RenderMode previousMode = canvas.renderMode;
            Camera previousCamera = canvas.worldCamera;
            bool previousEnabled = canvas.enabled;
            GameObject go = new GameObject("MenuPreviewCamera");
            RenderTexture rt = null;
            Texture2D image = null;
            MenuScreen[] screens = stack.GetComponentsInChildren<MenuScreen>(true);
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

                // An overlay canvas cannot be rendered into a RenderTexture; the shipped scene is untouched on disk and
                // the mode is put back in the finally below.
                canvas.enabled = true;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1.0f;

                // The pause and confirm screens are a stack in play; here the screen under a confirm dialog is shown too.
                for (int i = 0; i < screens.Length; i++)
                {
                    bool on = screens[i].ScreenId == screenId
                        || (screenId == MenuTheme.Confirm && screens[i].ScreenId == MenuTheme.Pause);
                    screens[i].gameObject.SetActive(on);
                }
                MenuScreen target = Find(screens, screenId);
                if (target == null) { Debug.LogWarning("[MenuPreview] no screen '" + screenId + "'"); return false; }
                target.transform.SetAsLastSibling();
                FillRuntimeText(target, promptText);
                ApplyFocus(target, focusButtonName);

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
                Debug.Log("[MenuPreview] " + path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MenuPreview] " + name + " failed: " + ex.Message);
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

        private static MenuScreen Find(MenuScreen[] screens, string id)
        {
            for (int i = 0; i < screens.Length; i++) if (screens[i].ScreenId == id) return screens[i];
            return null;
        }

        /// <summary>Writes the strings a screen fills in at runtime (OnAttached / OnPushed never run in edit mode).</summary>
        private static void FillRuntimeText(MenuScreen screen, string promptText)
        {
            SettingsPlaceholderScreen settings = screen as SettingsPlaceholderScreen;
            if (settings != null)
            {
                TextMeshProUGUI body = FindText(screen, "Body");
                if (body != null && string.IsNullOrEmpty(body.text))
                    body.text = "Settings are stored and versioned already — display, camera, controls, audio and " +
                        "accessibility — but nothing listens to them yet, so an editor here would change values and not " +
                        "the game.\n\nThe screen that applies them is the next piece of work.";
            }
            ConfirmScreen confirm = screen as ConfirmScreen;
            if (confirm != null && promptText != null)
            {
                TextMeshProUGUI prompt = FindText(screen, "Prompt");
                if (prompt != null) prompt.text = promptText;
            }
            TitleMenuScreen title = screen as TitleMenuScreen;
            if (title != null)
            {
                TextMeshProUGUI build = FindText(screen, "Build");
                if (build != null) build.text = BuildInfo.Current.TitleLine();
            }
        }

        private static TextMeshProUGUI FindText(MenuScreen screen, string objectName)
        {
            TextMeshProUGUI[] texts = screen.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++) if (texts[i].gameObject.name == objectName) return texts[i];
            return null;
        }

        /// <summary>The EventSystem does not run in edit mode; paint the focused row the way uGUI's ColorTint would.</summary>
        private static void ApplyFocus(MenuScreen screen, string focusButtonName)
        {
            Button[] buttons = screen.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                bool focused = buttons[i].name == focusButtonName;
                Image plate = buttons[i].targetGraphic as Image;
                if (plate != null) plate.color = focused ? MenuTheme.ButtonSelected : MenuTheme.ButtonNormal;
                MenuButtonCaret caret = buttons[i].GetComponent<MenuButtonCaret>();
                Transform caretTransform = buttons[i].transform.Find("Caret");
                Graphic caretGraphic = caretTransform != null ? caretTransform.GetComponent<Graphic>() : null;
                if (caretGraphic != null) caretGraphic.enabled = focused;
                if (caret != null) { /* the component only mirrors selection; the graphic above is the visible part */ }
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
