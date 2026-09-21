// Bellwrought.Menus — a yes/no gate in front of anything that throws work away (leaving a fight, quitting).
// One instance is built into Bootstrap and reused: Ask() rewrites the prompt and the action before it is pushed.
// Focus starts on Cancel so a reflexive Enter/A on a pad cannot abandon a fight.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    public sealed class ConfirmScreen : MenuScreen
    {
        [SerializeField] private TextMeshProUGUI promptLabel;
        [SerializeField] private Button confirmButton;
        [SerializeField] private TextMeshProUGUI confirmLabel;
        [SerializeField] private Button cancelButton;

        private Action _onConfirm;

        public Button ConfirmButton => confirmButton;
        public Button CancelButton => cancelButton;
        public string Prompt => promptLabel != null ? promptLabel.text : "";

        public void Configure(TextMeshProUGUI prompt, Button confirm, TextMeshProUGUI confirmText, Button cancel)
        {
            promptLabel = prompt;
            confirmButton = confirm;
            confirmLabel = confirmText;
            cancelButton = cancel;
        }

        /// <summary>Arms the dialog. Call before pushing it; the action runs on confirm, after this screen has popped.</summary>
        public void Ask(string prompt, string confirmText, Action onConfirm)
        {
            if (promptLabel != null) promptLabel.text = prompt;
            if (confirmLabel != null) confirmLabel.text = confirmText;
            _onConfirm = onConfirm;
        }

        protected override void OnAttachedInternal()
        {
            if (confirmButton != null) confirmButton.onClick.AddListener(OnConfirm);
            if (cancelButton != null) cancelButton.onClick.AddListener(OnCancelPressed);
        }

        private void OnConfirm()
        {
            Action action = _onConfirm;
            _onConfirm = null;
            MenuScreenStack stack = Stack;
            // Pop first so a transition that closes the whole stack does not run inside this screen's own click handler.
            if (stack != null && stack.Top == (object)this) stack.Pop();
            if (action != null) action();
        }

        private void OnCancelPressed()
        {
            _onConfirm = null;
            MenuScreenStack stack = Stack;
            if (stack != null && stack.Top == (object)this) stack.Pop();
        }

        protected override void OnPoppedInternal()
        {
            _onConfirm = null;
        }
    }
}
