// Bellwrought.Presentation — the gameplay HUD (spec §23.2; A5 §7.1 layout). Reads HudModel once per frame; writes only its
// own Images/Texts. No numeric clutter by default; the weapon name shows for two seconds of combat time on equip only.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class HudView : MonoBehaviour
    {
        public const int WeaponLabelTicks = 120; // 2 s of combat time (UI timers count ticks, never Time.*)

        [Header("Context")]
        [SerializeField] private PresentationContext context;

        [Header("Player (top-left)")]
        [SerializeField] private Image healthFill;
        [SerializeField] private Image staminaFill;
        [SerializeField] private Image[] phialPips = new Image[0];
        [SerializeField] private Color phialFull = new Color(0.85f, 0.80f, 0.70f, 1f);
        [SerializeField] private Color phialEmpty = new Color(0.25f, 0.24f, 0.22f, 1f);
        [SerializeField] private Color staminaNormal = new Color(0.62f, 0.70f, 0.55f, 1f);
        [SerializeField] private Color staminaExhausted = new Color(0.55f, 0.22f, 0.16f, 1f);

        [Header("Player (bottom-centre)")]
        [SerializeField] private Image weaponIcon;
        [SerializeField] private Sprite[] weaponIcons = new Sprite[0];
        [SerializeField] private HudText weaponLabel;
        [SerializeField] private Image tollRing;
        [SerializeField] private Image[] tollNotches = new Image[0];
        [SerializeField] private Image artGlyph;
        [SerializeField] private Image guardBreakIndicator;
        [SerializeField] private Color tollColor = new Color(0.56f, 0.23f, 0.16f, 1f);
        [SerializeField] private Color tollFullColor = new Color(0.85f, 0.80f, 0.70f, 1f);

        [Header("Toll readout")]
        [SerializeField, Tooltip("Numeric Toll shown inside the ring so 0/25/50/75/100 are unambiguous, not judged from an arc.")]
        private HudText tollValue;

        // The hard-lock marker used to live here as a static Image this class switched on and off. It is a
        // world-projected reticle now and belongs to BossMarkerView, which also owns the off-screen bearing marker -
        // they are two states of one question and had to hand off to each other. HudView keeps the panels that are
        // laid out in screen space and nothing that is placed by the lens.

        [Header("Riposte window")]
        [SerializeField, Tooltip("Root shown for the whole punish window opened by BreakOccurred.")]
        private GameObject ripostePanel;
        [SerializeField, Tooltip("Drains from 1 to 0 across the punish window so the player can see it closing.")]
        private Image riposteFill;
        [SerializeField] private HudText riposteLabel;
        [SerializeField] private Color riposteColor = new Color(0.95f, 0.90f, 0.75f, 1f);

        [Header("Target (top-centre)")]
        [SerializeField] private GameObject targetPanel;
        [SerializeField] private HudText targetName;
        [SerializeField] private Image targetHealthFill;
        [SerializeField] private GameObject targetBreakPanel;
        [SerializeField] private Image targetBreakFill;
        [SerializeField] private Image[] phaseNotches = new Image[0];
        [SerializeField] private Color breakColor = new Color(0.78f, 0.62f, 0.30f, 1f);
        [SerializeField] private Color breakActiveColor = new Color(0.95f, 0.90f, 0.75f, 1f);

        private HudModel _model;
        private IPlayerPoolsView _pools;
        private int _lastVersion = int.MinValue;
        private int _lastTollThreshold = -1;
        private bool _riposteVisible;
        private WeaponId _lastWeapon = WeaponId.None;
        private long _weaponLabelUntilTick = -1;
        private bool _weaponLabelVisible;
        private static readonly string[] WeaponNames = { "", "Vigil Blade", "Grave Maul", "Thorn Glaive" };

        public HudModel Model => _model;
        public bool IsBound => _model != null;

        private void OnEnable()
        {
            TryBind();
        }

        private void OnDisable()
        {
            if (_model != null)
            {
                _model.Dispose();
                _model = null;
            }
            _lastVersion = int.MinValue;
        }

        private void Update()
        {
            if (_model == null && !TryBind()) return;
            ICombatClock clock = context.Clock;
            long tick = clock != null ? clock.Tick : 0;
            if (_model.Version != _lastVersion)
            {
                _lastVersion = _model.Version;
                Refresh(tick);
            }
            if (_weaponLabelVisible && tick >= _weaponLabelUntilTick)
            {
                _weaponLabelVisible = false;
                if (weaponLabel != null) weaponLabel.SetVisible(false);
            }
            // A seeded pool (scenario reset) changes outside the event stream; one int compare per frame catches it.
            if (_pools != null && _model.RefreshPools(_pools)) { _lastVersion = _model.Version; Refresh(tick); }
            RefreshRiposte(tick);
        }

        private bool TryBind()
        {
            if (context == null || !context.HasDriver || context.Events == null) return false;
            _model = new HudModel(context.Events, context.PlayerId, context.TargetId, context.TargetDisplayName);
            IDamageable player = context.PlayerDamageable;
            if (player != null) _model.SetPlayerMaxima(player.MaxHealth, HudModel.DefaultMax, HudModel.DefaultMax);
            // Critic defect 4: the pools the scenario seeded are already set when the HUD binds and nothing republishes
            // them, so read them once here. Every later change still arrives as an event.
            _pools = context.PlayerPools;
            _model.SamplePools(_pools);
            IDamageable target = context.TargetDamageable;
            IBreakable breakable = context.TargetBreakable;
            if (target != null) _model.SetTarget(target.Id, context.TargetDisplayName, target.MaxHealth, breakable != null ? breakable.BreakThreshold : -1f);
            _lastVersion = int.MinValue;
            return true;
        }

        /// <summary>Redraw from the model. Called only when Version changed (zero work on quiet frames).</summary>
        public void Refresh(long tick)
        {
            HudModel m = _model;
            if (m == null) return;
            SetFill(healthFill, m.Health01);
            SetFill(staminaFill, m.Stamina01);
            if (staminaFill != null) staminaFill.color = m.Exhausted ? staminaExhausted : staminaNormal;
            for (int i = 0; i < phialPips.Length; i++)
            {
                if (phialPips[i] != null) phialPips[i].color = i < m.Phials ? phialFull : phialEmpty;
            }

            if (weaponIcon != null)
            {
                int wi = (int)m.Weapon;
                Sprite s = wi >= 0 && wi < weaponIcons.Length ? weaponIcons[wi] : null;
                if (s != null) weaponIcon.sprite = s;
                weaponIcon.enabled = m.Weapon != WeaponId.None;
            }
            if (m.Weapon != _lastWeapon)
            {
                _lastWeapon = m.Weapon;
                if (weaponLabel != null)
                {
                    int wi = (int)m.Weapon;
                    weaponLabel.SetText(wi >= 0 && wi < WeaponNames.Length ? WeaponNames[wi] : "");
                    weaponLabel.SetVisible(true);
                    _weaponLabelVisible = true;
                    _weaponLabelUntilTick = tick + WeaponLabelTicks;
                }
            }

            SetFill(tollRing, m.Toll01);
            if (tollRing != null) tollRing.color = m.ArtReady ? tollFullColor : tollColor;
            if (tollValue != null)
            {
                int step = m.TollThreshold;
                if (step != _lastTollThreshold || m.Toll01 <= 0f)
                {
                    _lastTollThreshold = step;
                }
                tollValue.SetText(Mathf.RoundToInt(m.Toll01 * 100f).ToString(System.Globalization.CultureInfo.InvariantCulture));
                tollValue.SetColor(m.ArtReady ? tollFullColor : tollColor);
                tollValue.SetVisible(!m.ArtReady);   // at 100 the Art glyph owns the middle of the ring
            }
            for (int i = 0; i < tollNotches.Length; i++)
            {
                if (tollNotches[i] == null) continue;
                float threshold = (i + 1) * 0.25f;
                tollNotches[i].color = m.Toll01 + 0.0001f >= threshold ? tollFullColor : tollColor;
            }
            if (artGlyph != null) artGlyph.enabled = m.ArtReady || m.ArtActive;
            if (guardBreakIndicator != null) guardBreakIndicator.enabled = m.GuardBroken;

            if (targetPanel != null && targetPanel.activeSelf != m.HasTarget) targetPanel.SetActive(m.HasTarget);
            if (targetName != null) targetName.SetText(m.TargetName);
            SetFill(targetHealthFill, m.TargetHealth01);
            bool showBreak = m.HasTarget && m.TargetBreakRevealed;
            if (targetBreakPanel != null && targetBreakPanel.activeSelf != showBreak) targetBreakPanel.SetActive(showBreak);
            SetFill(targetBreakFill, m.TargetBreak01);
            if (targetBreakFill != null) targetBreakFill.color = m.TargetInBreak ? breakActiveColor : breakColor;
            for (int i = 0; i < phaseNotches.Length; i++)
            {
                if (phaseNotches[i] != null) phaseNotches[i].enabled = m.HasTarget;
            }
        }

        /// <summary>
        /// The punish window state (critic defect 6): held for the whole window BreakOccurred opened, not for the two
        /// frames the burst particles live. Driven by the model's event-sourced tick maths, so it costs one compare when
        /// no window is open.
        /// </summary>
        private void RefreshRiposte(long tick)
        {
            HudModel m = _model;
            bool open = m != null && m.RiposteOpen && m.RiposteTicksRemaining(tick) > 0;
            if (open != _riposteVisible)
            {
                _riposteVisible = open;
                if (ripostePanel != null && ripostePanel.activeSelf != open) ripostePanel.SetActive(open);
                if (riposteLabel != null)
                {
                    riposteLabel.SetText(open ? "RIPOSTE" : "");
                    riposteLabel.SetColor(riposteColor);
                }
            }
            if (open) SetFill(riposteFill, m.Riposte01(tick));
        }

        private static void SetFill(Image image, float value)
        {
            if (image == null) return;
            if (Math.Abs(image.fillAmount - value) > 0.0005f) image.fillAmount = value;
        }

        /// <summary>Scene wiring: the prefab carries its widgets; the scene supplies the context (and rebinds when it changes).</summary>
        public void SetContext(PresentationContext ctx)
        {
            context = ctx;
            if (_model != null) { _model.Dispose(); _model = null; }
            _lastVersion = int.MinValue;
            if (Application.isPlaying && isActiveAndEnabled) TryBind();
        }

        /// <summary>Generator wiring (Editor). Arrays are copied by reference; the generator owns their lifetime.</summary>
        public void Bind(PresentationContext ctx, Image health, Image stamina, Image[] phials, Image weapon, Sprite[] icons, HudText weaponName,
            Image toll, Image[] notches, Image art, Image guardBreak, GameObject targetRoot, HudText name, Image targetHealth,
            GameObject breakRoot, Image targetBreak, Image[] phases)
        {
            BindExtras(null, null, null, null);
            context = ctx;
            healthFill = health;
            staminaFill = stamina;
            phialPips = phials ?? new Image[0];
            weaponIcon = weapon;
            weaponIcons = icons ?? new Sprite[0];
            weaponLabel = weaponName;
            tollRing = toll;
            tollNotches = notches ?? new Image[0];
            artGlyph = art;
            guardBreakIndicator = guardBreak;
            targetPanel = targetRoot;
            targetName = name;
            targetHealthFill = targetHealth;
            targetBreakPanel = breakRoot;
            targetBreakFill = targetBreak;
            phaseNotches = phases ?? new Image[0];
        }

        /// <summary>Generator wiring for the fix-wave-2 widgets (Toll readout, riposte window). The lock marker moved to BossMarkerView.</summary>
        public void BindExtras(HudText tollReadout, GameObject riposteRoot, Image riposteBar, HudText riposteText)
        {
            tollValue = tollReadout;
            ripostePanel = riposteRoot;
            riposteFill = riposteBar;
            riposteLabel = riposteText;
        }
    }
}
