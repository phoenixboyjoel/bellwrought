// Bellwrought.Menus — the Settings slot, held open for D3.
//
// D-5 is real: SettingsData/SettingsService are complete and SettingsChanged has zero subscribers, so there is nothing
// this lane could honestly present as a settings screen. Rather than draw sliders that change nothing (the hub's
// SettingsAlcove already says "READ-ONLY (the editable menu screen is not built yet)"), the slot says what it is and
// what it will be, and the stack accepts a real screen in its place at any time:
//
//     MenuScreenStack.Current.RegisterScreen(myScreen);                       // built and parented under ScreenParent
//     MenuScreenStack.Current.RegisterFactory(MenuTheme.Settings, s => …);    // built on first push
//
// Either call replaces this placeholder under the id "Settings"; the Settings buttons on the pause and title screens
// then reach the real screen with no change to this lane's code.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    public sealed class SettingsPlaceholderScreen : MenuScreen
    {
        [SerializeField] private TextMeshProUGUI bodyLabel;
        [SerializeField] private Button backButton;

        public Button BackButton => backButton;

        public void Configure(TextMeshProUGUI body, Button back)
        {
            bodyLabel = body;
            backButton = back;
        }

        protected override void OnAttachedInternal()
        {
            if (backButton != null) backButton.onClick.AddListener(OnBack);
            if (bodyLabel != null)
            {
                bodyLabel.text =
                    "Settings are stored and versioned already — display, camera, controls, audio and accessibility — " +
                    "but nothing listens to them yet, so an editor here would change values and not the game.\n\n" +
                    "The screen that applies them is the next piece of work. Until it lands, settings.json under the " +
                    "save root is the only way to change them, and a restart is needed for the change to be read.";
            }
        }

        private void OnBack()
        {
            MenuScreenStack stack = Stack;
            if (stack != null && stack.Top == (object)this) stack.Pop();
        }
    }
}
