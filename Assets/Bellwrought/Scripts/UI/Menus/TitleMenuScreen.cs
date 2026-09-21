// Bellwrought.Menus — the title screen: Continue · Settings · Quit (D2, defect D-6).
//
// It lives on the Bootstrap stack rather than inside Scenes/Title.unity on purpose. GameFlow enters the Title state
// whether or not Title.unity is in the build (BeginLoad warns and activates the state without a content scene), so a
// title screen that lived in the scene would be missing in exactly the builds where the player most needs a way out.
// Here, "Quit to Title" always lands on something the player can act on; Title.unity only supplies the camera, the
// light and the backdrop behind it.
//
// PausesGame is false: GameFlow.CanPause is false in Title, so asking to pause would only log a refusal.
using Bellwrought.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    public sealed class TitleMenuScreen : MenuScreen
    {
        [SerializeField] private TextMeshProUGUI wordmarkLabel;
        [SerializeField] private TextMeshProUGUI buildLabel;
        [SerializeField] private Button continueButton;
        [SerializeField] private TextMeshProUGUI continueLabel;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        public Button ContinueButton => continueButton;
        public Button SettingsButton => settingsButton;
        public Button QuitButton => quitButton;

        public void Configure(TextMeshProUGUI wordmark, TextMeshProUGUI build, Button cont, TextMeshProUGUI contLabel, Button settings, Button quit)
        {
            wordmarkLabel = wordmark;
            buildLabel = build;
            continueButton = cont;
            continueLabel = contLabel;
            settingsButton = settings;
            quitButton = quit;
        }

        protected override void OnAttachedInternal()
        {
            if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettings);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (wordmarkLabel != null) wordmarkLabel.text = "BELLWROUGHT";
        }

        protected override void OnPushedInternal()
        {
            if (buildLabel != null) buildLabel.text = BuildInfo.Current.TitleLine();
            string destination = Destination();
            if (continueLabel != null)
                continueLabel.text = destination == ScenePaths.CombatLab ? "Enter the Combat Lab" : "Enter The Unrung Cloister";
            if (continueButton != null) continueButton.interactable = destination != null;
        }

        /// <summary>Nothing above the title to back out to.</summary>
        public override bool OnBackRequested()
        {
            return false;
        }

        /// <summary>The hub when this build carries it, the Combat Lab when it does not, null when neither is present.</summary>
        public static string Destination()
        {
            if (SceneUtility.GetBuildIndexByScenePath(ScenePaths.Hub) >= 0) return ScenePaths.Hub;
            if (SceneUtility.GetBuildIndexByScenePath(ScenePaths.CombatLab) >= 0) return ScenePaths.CombatLab;
            return null;
        }

        private void OnContinue()
        {
            IGameFlow flow = Flow;
            if (flow == null) { Debug.LogWarning("[Menu] Continue has no GameFlow (Bootstrap is not loaded); nothing happened"); return; }
            string destination = Destination();
            if (destination == null)
            {
                Debug.LogWarning("[Menu] neither " + ScenePaths.Hub + " nor " + ScenePaths.CombatLab + " is in this build; Continue has nowhere to go");
                return;
            }
            flow.RequestScene(ScenePaths.StateOf(destination), destination);
        }

        private void OnSettings()
        {
            MenuScreenStack stack = Stack;
            if (stack != null) stack.PushById(MenuTheme.Settings);
        }

        private void OnQuit()
        {
            IGameFlow flow = Flow;
            if (flow == null) { Debug.LogWarning("[Menu] Quit has no GameFlow (Bootstrap is not loaded); nothing happened"); return; }
            flow.QuitToDesktop();
        }
    }
}
