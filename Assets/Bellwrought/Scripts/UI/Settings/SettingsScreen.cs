// Bellwrought.Settings — the real settings screen, on D2's stack under MenuTheme.Settings.
//
// What it is: five tabs, one row per editable value, every row a Selectable so a pad can reach it. Left/Right steps
// the value, Submit steps forward. Everything except the three window settings applies the moment it changes, through
// SettingsService.Apply — which publishes SettingsChanged, which SettingsRuntime turns into a real change in the
// running game. Nothing here writes a file or pokes Unity: it edits the document and the document is the authority.
//
// THE WINDOW SETTINGS ARE DIFFERENT, and this is the part that has to be right. Resolution, window mode and monitor
// are held as a draft, committed with SettingsService.Stage → ApplyStaged, and then guarded by a countdown that
// reverts them unless the player confirms. The countdown is measured in **unscaled** time and nothing else:
//
//     the menu stack is only visible at Time.timeScale 0, where Time.time and Time.deltaTime never advance again,
//     so a scaled timer would never fire and a display mode the monitor cannot show would be unrecoverable —
//     the one control that undoes it being on the screen the player can no longer see.
//
// SettingsSourceAuditTests greps this whole assembly for scaled time, the way D2's MenuAssetTests greps theirs.
using System;
using Bellwrought.Core;
using Bellwrought.Menus;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Settings
{
    /// <summary>Layout in the 1920×1080 reference frame, shared by the generator and the EditMode asset test.</summary>
    public static class SettingsScreenLayout
    {
        public const float PanelWidth = 1280f;
        public const float PanelHeight = 940f;
        public const float Pad = 32f;
        public const float TabHeight = 44f;
        public const float TabGap = 8f;
        public const float TabsTop = 104f;
        public const float RowHeight = 44f;
        public const float RowGap = 6f;
        public const float RowsTop = 168f;
        public const float FooterWidth = 300f;
        public const float FooterHeight = 48f;
        public const float LabelWidth = 560f;
        public const float ValueWidth = 520f;

        public static float TabWidth => (PanelWidth - 2f * Pad - (SettingsOptionTable.TabNames.Length - 1) * TabGap) / SettingsOptionTable.TabNames.Length;
        public static float RowWidth => PanelWidth - 2f * Pad;
    }

    public sealed class SettingsScreen : MenuScreen
    {
        /// <summary>
        /// Real seconds before an unconfirmed display mode is put back. 15 s is long enough to find the keyboard and
        /// short enough that a black screen is an inconvenience rather than a reinstall.
        /// </summary>
        public const float RevertSeconds = 15f;

        [SerializeField] private TextMeshProUGUI heading;
        [SerializeField] private TextMeshProUGUI hint;
        [SerializeField] private Button[] tabButtons = new Button[0];
        [SerializeField] private TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[0];
        [SerializeField] private SettingsRowView[] rows = new SettingsRowView[0];
        [SerializeField] private Button backButton;
        [SerializeField] private Button defaultsButton;
        [SerializeField] private Button applyDisplayButton;
        [SerializeField] private TextMeshProUGUI applyDisplayLabel;
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TextMeshProUGUI bannerText;
        [SerializeField] private Button keepButton;
        [SerializeField] private Button revertButton;

        private ISettingsEnvironment _env;
        private SettingsOption[] _options = new SettingsOption[0];
        private SettingsTab _tab = SettingsTab.Display;
        private SettingsData _draft;
        private SettingsData _preCommit;
        private SettingsData _fallback;
        private Action<SettingsData, SettingsSection> _onServiceChanged;
        private SettingsService _subscribed;
        private float _revertAt = -1f;
        private int _lastShownSecond = -1;

        public Button BackButton => backButton;
        public Button DefaultsButton => defaultsButton;
        public Button ApplyDisplayButton => applyDisplayButton;
        public Button KeepButton => keepButton;
        public Button RevertButton => revertButton;
        public SettingsRowView[] Rows => rows;
        public Button[] TabButtons => tabButtons;
        public SettingsTab Tab => _tab;
        /// <summary>True while a display mode is applied but unconfirmed. The revert timer is running on unscaled time.</summary>
        public bool AwaitingDisplayConfirm => _revertAt >= 0f;
        /// <summary>True when a window setting has been changed but not yet applied.</summary>
        public bool HasDisplayDraft => _draft != null;
        /// <summary>Real seconds left before an unconfirmed display mode is reverted; 0 when nothing is pending.</summary>
        public float RevertSecondsRemaining => _revertAt < 0f ? 0f : Mathf.Max(0f, _revertAt - Time.unscaledTime);

        /// <summary>Generator / test wiring.</summary>
        public void Configure(TextMeshProUGUI headingText, TextMeshProUGUI hintText, Button[] tabs, TextMeshProUGUI[] tabTexts,
            SettingsRowView[] rowViews, Button back, Button defaults, Button applyDisplay, TextMeshProUGUI applyDisplayText,
            GameObject banner, TextMeshProUGUI bannerLabel, Button keep, Button revert)
        {
            heading = headingText;
            hint = hintText;
            tabButtons = tabs ?? new Button[0];
            tabLabels = tabTexts ?? new TextMeshProUGUI[0];
            rows = rowViews ?? new SettingsRowView[0];
            backButton = back;
            defaultsButton = defaults;
            applyDisplayButton = applyDisplay;
            applyDisplayLabel = applyDisplayText;
            bannerRoot = banner;
            bannerText = bannerLabel;
            keepButton = keep;
            revertButton = revert;
        }

        /// <summary>The settings owner, or null outside a Bootstrap session.</summary>
        public SettingsService Service
        {
            get
            {
                GameFlow flow = GameFlow.Current;
                return flow != null ? flow.Settings : null;
            }
        }

        /// <summary>
        /// The document being edited. Outside a Bootstrap session (an editor preview, a scene opened on its own) it is
        /// a local defaults document, so the screen draws its real values instead of blank rows.
        /// </summary>
        public SettingsData Document
        {
            get
            {
                SettingsService s = Service;
                if (s != null && s.Current != null) return s.Current;
                if (_fallback == null) _fallback = SettingsService.CreateDefaults();
                return _fallback;
            }
        }

        // ---------------------------------------------------------------- lifecycle

        protected override void OnAttachedInternal()
        {
            if (_env == null) _env = new UnitySettingsEnvironment();
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                int index = i;
                tabButtons[i].onClick.RemoveAllListeners();
                tabButtons[i].onClick.AddListener(() => ShowTab((SettingsTab)index));
            }
            for (int i = 0; i < rows.Length; i++) if (rows[i] != null) rows[i].Attach(this);
            Wire(backButton, OnBack);
            Wire(defaultsButton, OnRestoreDefaults);
            Wire(applyDisplayButton, ApplyDisplayDraft);
            Wire(keepButton, KeepDisplay);
            Wire(revertButton, RevertDisplay);
            if (heading != null) heading.text = "SETTINGS";
            ShowBanner(false);
            ShowTab(_tab);
        }

        private static void Wire(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        protected override void OnPushedInternal()
        {
            UnitySettingsEnvironment live = _env as UnitySettingsEnvironment;
            if (live != null) live.Refresh();   // a monitor may have been plugged in since the last time
            _draft = null;
            Subscribe();
            ShowTab(_tab);
        }

        protected override void OnFocusGainedInternal()
        {
            RefreshValues();
        }

        protected override void OnPoppedInternal()
        {
            // Defensive: nothing should be able to pop this screen mid-countdown (OnBackRequested refuses), but if the
            // stack is closed wholesale by a scene change, an unconfirmed mode must still go back.
            if (AwaitingDisplayConfirm) RevertDisplay();
            _draft = null;
            Unsubscribe();
        }

        public override bool OnBackRequested()
        {
            if (AwaitingDisplayConfirm)
            {
                // Escape during the countdown is the safe answer, and the banner says so.
                RevertDisplay();
                return false;
            }
            if (_draft != null)
            {
                // An unapplied window draft is discarded rather than silently kept: leaving the screen is a decision.
                _draft = null;
                RefreshValues();
            }
            return true;
        }

        private void Update()
        {
            if (_revertAt < 0f) return;
            // UNSCALED. See the file header: at Time.timeScale 0 a scaled timer never fires and the mode is stuck.
            float remaining = _revertAt - Time.unscaledTime;
            if (remaining <= 0f)
            {
                RevertDisplay();
                return;
            }
            int second = Mathf.CeilToInt(remaining);
            if (second == _lastShownSecond) return;
            _lastShownSecond = second;
            if (bannerText != null)
                bannerText.text = "Keep this display mode?  Reverting in " + second + " s.   Enter / A keeps it · Esc / B puts it back.";
        }

        // ---------------------------------------------------------------- tabs and rows

        public void ShowTab(SettingsTab tab)
        {
            _tab = tab;
            _options = SettingsOptionTable.Build(tab, _env);
            for (int i = 0; i < tabLabels.Length; i++)
            {
                if (tabLabels[i] == null) continue;
                tabLabels[i].text = SettingsOptionTable.TabNames[i];
                tabLabels[i].color = i == (int)tab ? MenuTheme.Text : MenuTheme.Dim;
            }
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                rows[i].Bind(i < _options.Length ? _options[i] : null);
            }
            RelinkNavigation();
            RefreshValues();
        }

        /// <summary>Repaints every visible row and the footer from the document (plus any window draft on top of it).</summary>
        public void RefreshValues()
        {
            SettingsData applied = Document;
            for (int i = 0; i < rows.Length; i++)
            {
                SettingsRowView row = rows[i];
                if (row == null || row.Option == null) continue;
                bool staged = _draft != null && row.Option.StagesWindow && row.Option.IndexIn(_draft) != row.Option.IndexIn(applied);
                row.Refresh(staged ? _draft : applied, staged);
            }
            bool canApply = _draft != null && !AwaitingDisplayConfirm;
            // The revert banner sits over the footer. Leaving the footer switched ON under a translucent banner made
            // "Restore this tab's defaults" read straight through the countdown text in the first capture — and none of
            // those three buttons does anything while a countdown is live anyway, so they come off screen.
            bool footer = !AwaitingDisplayConfirm;
            if (backButton != null) backButton.gameObject.SetActive(footer);
            if (defaultsButton != null) defaultsButton.gameObject.SetActive(footer);
            if (applyDisplayButton != null)
            {
                applyDisplayButton.gameObject.SetActive(footer && _tab == SettingsTab.Display);
                applyDisplayButton.interactable = canApply;
            }
            if (applyDisplayLabel != null) applyDisplayLabel.text = canApply ? "Apply display changes" : "Display up to date";
            if (hint != null)
            {
                if (AwaitingDisplayConfirm) hint.text = "Confirm the new display mode, or it goes back on its own.";
                else if (canApply) hint.text = "Resolution, window mode and monitor need Apply — and can be undone if the screen goes dark.";
                else hint.text = "Left / Right changes a value · Up / Down moves · Esc / B goes back. Everything else applies at once.";
            }
        }

        /// <summary>Moves one option by <paramref name="delta"/> steps, wrapping. The single entry point for every edit.</summary>
        public void Adjust(SettingsOption option, int delta)
        {
            if (option == null || AwaitingDisplayConfirm) return;
            SettingsData source = option.StagesWindow && _draft != null ? _draft : Document;
            int count = option.Count;
            int next = option.IndexIn(source) + delta;
            next = ((next % count) + count) % count;    // wrap in both directions

            if (option.StagesWindow)
            {
                if (_draft == null) _draft = SettingsService.Clone(Document);
                option.Apply(_draft, next);
                _draft.ClampRanges();
                if (SettingsService.Diff(_draft, Document) == SettingsSection.None) _draft = null;  // back where it started
                RefreshValues();
                return;
            }

            SettingsData candidate = SettingsService.Clone(Document);
            option.Apply(candidate, next);
            candidate.ClampRanges();
            SettingsService service = Service;
            if (service != null) service.Apply(candidate);
            else _fallback = candidate;                 // no owner (editor preview): the screen still shows the truth
            if (_draft != null) option.Apply(_draft, next);
            RefreshValues();
        }

        private void OnRestoreDefaults()
        {
            if (AwaitingDisplayConfirm) return;
            SettingsSection section = SettingsOptionTable.SectionOf(_tab);
            SettingsService service = Service;
            if (service != null) service.RestoreDefaults(section);
            else
            {
                SettingsData defaults = SettingsService.CreateDefaults();
                SettingsData next = SettingsService.Clone(Document);
                if (section == SettingsSection.Display) next.display = defaults.display;
                else if (section == SettingsSection.Camera) next.camera = defaults.camera;
                else if (section == SettingsSection.Controls) next.controls = defaults.controls;
                else if (section == SettingsSection.Audio) next.audio = defaults.audio;
                else next.accessibility = defaults.accessibility;
                _fallback = next;
            }
            _draft = null;
            RefreshValues();
        }

        private void OnBack()
        {
            MenuScreenStack stack = Stack;
            if (stack == null) return;
            if (!OnBackRequested()) return;
            if (stack.Top == (object)this) stack.Pop();
        }

        // ---------------------------------------------------------------- staged display apply / revert

        /// <summary>Commits the window draft for real, and starts the unscaled revert countdown.</summary>
        public void ApplyDisplayDraft()
        {
            if (_draft == null || AwaitingDisplayConfirm) return;
            SettingsService service = Service;
            _preCommit = SettingsService.Clone(Document);
            if (service != null)
            {
                service.Stage(_draft);
                // save:false — an unconfirmed mode must not be what the game boots into next time. Keep saves it.
                service.ApplyStaged(false);
            }
            else
            {
                _fallback = SettingsService.Clone(_draft);
            }
            _draft = null;
            _revertAt = Time.unscaledTime + RevertSeconds;
            _lastShownSecond = -1;
            ShowBanner(true);
            RefreshValues();
            Focus(keepButton);
        }

        /// <summary>The player confirmed: stop the countdown and write the document to disk.</summary>
        public void KeepDisplay()
        {
            if (!AwaitingDisplayConfirm) return;
            StopCountdown();
            SettingsService service = Service;
            if (service != null) service.SaveIfDirty();
            RefreshValues();
            Focus(applyDisplayButton != null && applyDisplayButton.gameObject.activeSelf ? applyDisplayButton : backButton);
        }

        /// <summary>Timeout, Escape, or the Revert button: put the previous document back and apply it.</summary>
        public void RevertDisplay()
        {
            if (!AwaitingDisplayConfirm) return;
            StopCountdown();
            SettingsService service = Service;
            if (_preCommit != null)
            {
                if (service != null) service.Apply(_preCommit);
                else _fallback = _preCommit;
            }
            _preCommit = null;
            RefreshValues();
            Focus(backButton);
        }

        private void StopCountdown()
        {
            _revertAt = -1f;
            _lastShownSecond = -1;
            ShowBanner(false);
        }

        private void ShowBanner(bool on)
        {
            if (bannerRoot != null) bannerRoot.SetActive(on);
            if (on && bannerText != null)
                bannerText.text = "Keep this display mode?  Reverting in " + Mathf.CeilToInt(RevertSeconds) + " s.   Enter / A keeps it · Esc / B puts it back.";
        }

        private static void Focus(Selectable target)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return;
            UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return;
            es.SetSelectedGameObject(null);
            es.SetSelectedGameObject(target.gameObject);
        }

        // ---------------------------------------------------------------- navigation

        /// <summary>
        /// Rebuilds the focus graph for the rows that are actually on screen. The generator links the pools so the
        /// shipped scene already passes D2's "every menu button is reachable by pad" audit; this makes the links match
        /// the visible tab, so Down from the last row of a short tab lands on Back rather than on a hidden row.
        /// </summary>
        private void RelinkNavigation()
        {
            int visible = 0;
            for (int i = 0; i < rows.Length; i++) if (rows[i] != null && rows[i].Option != null) visible++;
            Selectable firstRow = visible > 0 ? Sel(rows[0]) : null;
            Selectable lastRow = visible > 0 ? Sel(rows[visible - 1]) : null;

            for (int i = 0; i < tabButtons.Length; i++)
            {
                Button b = tabButtons[i];
                if (b == null) continue;
                Navigation n = b.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnLeft = tabButtons[(i - 1 + tabButtons.Length) % tabButtons.Length];
                n.selectOnRight = tabButtons[(i + 1) % tabButtons.Length];
                n.selectOnDown = firstRow;
                n.selectOnUp = backButton;
                b.navigation = n;
            }
            for (int i = 0; i < visible; i++)
            {
                Selectable s = Sel(rows[i]);
                if (s == null) continue;
                Navigation n = s.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = i == 0 ? CurrentTabButton() : Sel(rows[i - 1]);
                n.selectOnDown = i == visible - 1 ? (Selectable)backButton : Sel(rows[i + 1]);
                n.selectOnLeft = null;   // left/right belong to SettingsRowView.OnMove
                n.selectOnRight = null;
                s.navigation = n;
            }
            LinkFooter(lastRow);
            LinkBanner();
        }

        private void LinkFooter(Selectable lastRow)
        {
            Button[] footer = { backButton, defaultsButton, applyDisplayButton };
            for (int i = 0; i < footer.Length; i++)
            {
                Button b = footer[i];
                if (b == null) continue;
                Navigation n = b.navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnLeft = footer[(i - 1 + footer.Length) % footer.Length];
                n.selectOnRight = footer[(i + 1) % footer.Length];
                n.selectOnUp = lastRow;
                n.selectOnDown = CurrentTabButton();
                b.navigation = n;
            }
        }

        private void LinkBanner()
        {
            if (keepButton == null || revertButton == null) return;
            Navigation k = keepButton.navigation;
            k.mode = Navigation.Mode.Explicit;
            k.selectOnRight = revertButton;
            k.selectOnLeft = revertButton;
            keepButton.navigation = k;
            Navigation r = revertButton.navigation;
            r.mode = Navigation.Mode.Explicit;
            r.selectOnLeft = keepButton;
            r.selectOnRight = keepButton;
            revertButton.navigation = r;
        }

        private Button CurrentTabButton()
        {
            int i = (int)_tab;
            return i >= 0 && i < tabButtons.Length ? tabButtons[i] : null;
        }

        private static Selectable Sel(SettingsRowView row)
        {
            return row != null ? row.Button : null;
        }

        // ---------------------------------------------------------------- document change from elsewhere

        private void Subscribe()
        {
            SettingsService service = Service;
            if (service == null || ReferenceEquals(service, _subscribed)) return;
            Unsubscribe();
            _onServiceChanged = OnDocumentChanged;
            service.Changed += _onServiceChanged;
            _subscribed = service;
        }

        private void Unsubscribe()
        {
            if (_subscribed != null && _onServiceChanged != null) _subscribed.Changed -= _onServiceChanged;
            _subscribed = null;
            _onServiceChanged = null;
        }

        private void OnDocumentChanged(SettingsData data, SettingsSection sections)
        {
            RefreshValues();
        }

        // ---------------------------------------------------------------- editor preview

        /// <summary>
        /// Editor only (the generator and the preview capture): fills every pooled row with a real label so the shipped
        /// scene never carries a blank control, then shows the Display tab the way a player first sees it.
        /// </summary>
        public void EditorPopulateForPreview(ISettingsEnvironment environment, SettingsTab tab)
        {
            _env = environment ?? new FixedSettingsEnvironment(1);
            OnAttachedInternal();
            ShowTab(SettingsTab.Accessibility);   // the widest tab: every pooled row gets a real name
            ShowTab(tab);
        }
    }
}
