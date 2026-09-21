// Bellwrought.Menus — Resume · Settings · Return to Hub · Quit to Title · Quit to Desktop (D2, defect D-2).
//
// The screen calls IGameFlow and nothing else: ReturnToHub / GoToTitle / QuitToDesktop already exist and already unpause
// before they transition, and the stack closes itself on StateChanged, so no button here has to think about pause.
//
// Leaving a fight asks first. "A fight in progress" is MenuScreenStack.IsFightInProgress — by default "the flow is in an
// Arena or the Combat Lab", which is coarse but true; D1 can replace the probe with one that knows whether the encounter
// has actually begun. Quit to Desktop always asks, in every state, because nothing recovers from it.
using System;
using Bellwrought.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    public sealed class PauseMenuScreen : MenuScreen
    {
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button hubButton;
        [SerializeField] private Button titleButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private TextMeshProUGUI headingLabel;
        [SerializeField] private TextMeshProUGUI hintLabel;

        public Button ResumeButton => resumeButton;
        public Button SettingsButton => settingsButton;
        public Button ReturnToHubButton => hubButton;
        public Button QuitToTitleButton => titleButton;
        public Button QuitToDesktopButton => quitButton;

        /// <summary>Raised instead of pushing the Settings screen when a listener wants to handle it (D3 seam; optional).</summary>
        public event Action SettingsRequested;

        public void Configure(Button resume, Button settings, Button hub, Button title, Button quit,
            TextMeshProUGUI heading, TextMeshProUGUI hint)
        {
            resumeButton = resume;
            settingsButton = settings;
            hubButton = hub;
            titleButton = title;
            quitButton = quit;
            headingLabel = heading;
            hintLabel = hint;
        }

        protected override void OnAttachedInternal()
        {
            if (resumeButton != null) resumeButton.onClick.AddListener(OnResume);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettings);
            if (hubButton != null) hubButton.onClick.AddListener(OnReturnToHub);
            if (titleButton != null) titleButton.onClick.AddListener(OnQuitToTitle);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuitToDesktop);
        }

        protected override void OnPushedInternal()
        {
            RefreshAvailability();
        }

        protected override void OnFocusGainedInternal()
        {
            RefreshAvailability();
        }

        /// <summary>Return to Hub is pointless in the hub and impossible outside a gameplay state; say so rather than failing on click.</summary>
        public void RefreshAvailability()
        {
            IGameFlow flow = Flow;
            GameFlowState state = flow != null ? flow.State : GameFlowState.Boot;
            if (hubButton != null) hubButton.interactable = flow != null && state != GameFlowState.Hub && state != GameFlowState.Title;
            if (headingLabel != null) headingLabel.text = "PAUSED";
            if (hintLabel != null) hintLabel.text = "Esc / Start  resume      Enter / A  choose      arrows / stick  move";
        }

        private void OnResume()
        {
            MenuScreenStack stack = Stack;
            if (stack != null) stack.CloseAll();
        }

        private void OnSettings()
        {
            Action handler = SettingsRequested;
            if (handler != null) { handler(); return; }
            MenuScreenStack stack = Stack;
            if (stack != null) stack.PushById(MenuTheme.Settings);
        }

        private void OnReturnToHub()
        {
            AskThen("Leave the fight and return to The Unrung Cloister?", "Return to the cloister", DoReturnToHub);
        }

        private void OnQuitToTitle()
        {
            AskThen("Leave the fight and quit to the title?", "Quit to the title", DoQuitToTitle);
        }

        private void OnQuitToDesktop()
        {
            // Always confirmed: there is no coming back from Application.Quit, in any state.
            ConfirmScreen confirm = Confirm();
            if (confirm == null) { DoQuitToDesktop(); return; }
            confirm.Ask("Quit BELLWROUGHT to the desktop?", "Quit to the desktop", DoQuitToDesktop);
            MenuScreenStack stack = Stack;
            if (stack != null) stack.Push(confirm);
        }

        private void AskThen(string prompt, string confirmLabel, Action action)
        {
            MenuScreenStack stack = Stack;
            if (stack == null) { action(); return; }
            if (!stack.IsFightInProgress) { action(); return; }
            ConfirmScreen confirm = Confirm();
            if (confirm == null) { action(); return; }
            confirm.Ask(prompt, confirmLabel, action);
            stack.Push(confirm);
        }

        private ConfirmScreen Confirm()
        {
            MenuScreenStack stack = Stack;
            return stack != null ? stack.Find(MenuTheme.Confirm) as ConfirmScreen : null;
        }

        private void DoReturnToHub()
        {
            IGameFlow flow = Flow;
            if (flow == null) { Warn("Return to Hub"); return; }
            flow.ReturnToHub();
        }

        private void DoQuitToTitle()
        {
            IGameFlow flow = Flow;
            if (flow == null) { Warn("Quit to Title"); return; }
            flow.GoToTitle();
        }

        private void DoQuitToDesktop()
        {
            IGameFlow flow = Flow;
            if (flow == null) { Warn("Quit to Desktop"); return; }
            flow.QuitToDesktop();
        }

        private static void Warn(string what)
        {
            Debug.LogWarning("[Menu] " + what + " has no GameFlow (Bootstrap is not loaded); nothing happened");
        }
    }
}
