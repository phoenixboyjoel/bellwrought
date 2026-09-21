// Bellwrought.Settings — one editable row on the settings screen.
//
// The row IS the Selectable: up/down moves between rows (uGUI's own explicit navigation), left/right changes the value,
// Submit / click steps forward and wraps. That shape is the reason the row implements IMoveHandler as well as carrying
// a Button — ExecuteEvents dispatches `move` to every IMoveHandler on the selected object, and because the row's
// left/right navigation targets are null, Selectable's own handler does nothing and cannot fight this one.
//
// TIME: nothing here reads a clock at all. Rows exist at Time.timeScale 0.
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bellwrought.Settings
{
    [DisallowMultipleComponent]
    public sealed class SettingsRowView : MonoBehaviour, IMoveHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private TextMeshProUGUI label;
        [SerializeField] private TextMeshProUGUI value;

        private SettingsScreen _owner;
        private SettingsOption _option;

        public Button Button => button;
        public TextMeshProUGUI Label => label;
        public TextMeshProUGUI Value => value;
        public SettingsOption Option => _option;

        /// <summary>Generator wiring (there is no hand-authored prefab).</summary>
        public void Configure(Button rowButton, TextMeshProUGUI labelText, TextMeshProUGUI valueText)
        {
            button = rowButton;
            label = labelText;
            value = valueText;
        }

        public void Attach(SettingsScreen owner)
        {
            _owner = owner;
            if (button != null)
            {
                button.onClick.RemoveListener(OnClick);
                button.onClick.AddListener(OnClick);
            }
        }

        /// <summary>Binds this row to an option, or to nothing (which hides it).</summary>
        public void Bind(SettingsOption option)
        {
            _option = option;
            if (option == null)
            {
                gameObject.SetActive(false);
                return;
            }
            gameObject.SetActive(true);
            if (label != null) label.text = option.Label;
        }

        /// <summary>Repaints the value from a document; <paramref name="draft"/> marks a value staged but not applied.</summary>
        public void Refresh(Bellwrought.Core.SettingsData data, bool draft)
        {
            if (_option == null || value == null) return;
            string text = _option.TextIn(data);
            value.text = "<  " + text + "  >";
            value.color = draft ? MenuThemeBridge.Draft : MenuThemeBridge.Value;
        }

        private void OnClick()
        {
            if (_owner != null && _option != null) _owner.Adjust(_option, 1);
        }

        public void OnMove(AxisEventData eventData)
        {
            if (_owner == null || _option == null) return;
            if (eventData.moveDir == MoveDirection.Left) _owner.Adjust(_option, -1);
            else if (eventData.moveDir == MoveDirection.Right) _owner.Adjust(_option, 1);
        }
    }

    /// <summary>
    /// The two value colours, kept beside the only thing that uses them. Both are read off MenuTheme's palette family
    /// rather than invented: Brass is the theme's live-value gold; the draft colour is a LIGHTENED ember, because
    /// MenuTheme.Ember itself (0.56, 0.23, 0.16) is a plate colour and is far too dark to read as text on Panel.
    /// </summary>
    public static class MenuThemeBridge
    {
        /// <summary>A value that matches the applied document.</summary>
        public static readonly Color Value = Bellwrought.Menus.MenuTheme.Brass;
        /// <summary>A value that is staged and not yet applied (the three window settings).</summary>
        public static readonly Color Draft = new Color(0.95f, 0.58f, 0.34f, 1f);
    }
}
