// Bellwrought.Presentation — THE BELL DOES NOT ANSWER. The death card (§12.12 step 5, §23.6). Wave H, lane H5.
//
// WHAT WAS THERE BEFORE: nothing. CombatResolver.cs:745-748 has published DeathScreenRequested on the authored
// schedule since Wave B, and across the entire project it had exactly ONE subscriber — CombatAudioBinder.cs:116,
// which plays a sound. In a soulslike, the genre's signature moment was a beep. The timings were already authored
// and already correct (Data/Weapons/attacks.json: deathBossFreezeSeconds 0.40, deathScreenSeconds 1.20,
// deathMenuSeconds 1.80); nothing rendered against them.
//
// WHY IT LIVES IN BOOTSTRAP, beside SceneCurtain, and not in the arena: the driver that publishes the event is in
// Bootstrap (additive load), the card must survive an in-place retry that never reloads the arena, and every other
// boss room will want it. It binds through GameFlow.Current.Driver exactly as SceneCurtain binds to SceneFlow —
// there is no serialized cross-scene reference, because there cannot be one.
//
// THE THREE THINGS THE REFERENCE ACTUALLY GETS RIGHT (RESEARCH_atmosphere §6.4, §8, §11):
//
//   1. IT IS SHORT. The DS3 card holds about 2.3 s. 0.30 in, 1.60 hold, 0.40 out is 2.30 s of screen time.
//   2. IT IS THE ONLY TIME THE GAME SHOUTS. "Do not spend that register anywhere else — no combo counters, no
//      damage numbers, no 'PERFECT PARRY' text." Nothing else in this project uses the display face at this size.
//   3. ITS BLACK IS NOT BLACK. A ScreenSpaceOverlay canvas composites AFTER post-processing, so nothing in a Volume
//      touches it — "'the HUD is pure black over a world whose blacks are 7 %' is exactly the kind of defect that
//      reads as cheap without anyone being able to say why". The scrim is authored at 6.1 % sRGB, inside the
//      research's 5.5-8.6 % target floor, rather than at #000000.
//
// WHAT IT IS NOT: it is not the §23.6 action menu (Retry / Practice Phase / Change Weapon / Return to Cloister /
// Settings). That needs the arena's retry to become a player decision rather than a 1.5 s timer, which is
// ArenaSceneRoot's field and not this lane's — see H5_DREAD.md, "Shared-contract change requested".
using System;
using Bellwrought.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation
{
    /// <summary>
    /// The full-screen death card. Fades in on <c>DeathScreenRequested</c>, holds, fades out; clears immediately on a
    /// scene transition. Reads nothing and mutates nothing: a pure presentation consumer (SHARED_CONTRACTS §6).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-700)]
    public sealed class DeathCard : MonoBehaviour
    {
        /// <summary>Above the HUD (10) and BELOW the menu stack (100), deliberately: a pause must always win.</summary>
        public const int CanvasSortingOrder = 90;
        public const string RootName = "DeathCard";
        public const string Line = "THE BELL DOES NOT ANSWER";

        /// <summary>The scrim's darkest value, 6.1 % sRGB. NOT black — RESEARCH_atmosphere §8 and §2.2.</summary>
        public static readonly Color ScrimColour = new Color(0.062f, 0.058f, 0.055f, 1f);
        /// <summary>A dulled ember. The one loud typographic register in the game, and it is still not saturated red.</summary>
        public static readonly Color LineColour = new Color(0.70f, 0.31f, 0.22f, 1f);

        [SerializeField] private Canvas canvas;
        [SerializeField] private Image scrim;
        [SerializeField] private TextMeshProUGUI line;
        [SerializeField] private TextMeshProUGUI detail;
        [SerializeField, Tooltip("Real seconds to reach full opacity once the resolver asks for the card.")]
        private float fadeInSeconds = 0.30f;
        [SerializeField, Tooltip("Real seconds at full opacity. DS3's card holds about 2.3 s in total.")]
        private float holdSeconds = 1.60f;
        [SerializeField, Tooltip("Real seconds to clear.")]
        private float fadeOutSeconds = 0.40f;
        [SerializeField, Tooltip("Peak scrim alpha. Under 1 so the arena stays visible behind the card, as the reference does.")]
        private float scrimAlpha = 0.82f;

        private SimulationDriver _driver;
        private IDisposable[] _subs;
        private float _alpha;
        private float _holdRemaining;
        private bool _fadingIn;

        /// <summary>Current card opacity, 0..1. Evidence for tests.</summary>
        public float Alpha => _alpha;
        public bool IsVisible => _alpha > 0.001f;
        /// <summary>How many death cards this session has shown. Evidence for tests.</summary>
        public int Shown { get; private set; }
        /// <summary>True once the card is listening on a real driver.</summary>
        public bool IsSubscribed => _subs != null;
        /// <summary>Total real seconds the card is on screen, end to end.</summary>
        public float TotalSeconds => fadeInSeconds + holdSeconds + fadeOutSeconds;

        private void Awake()
        {
            if (canvas != null) canvas.sortingOrder = CanvasSortingOrder;
            if (line != null) line.text = Line;
            ApplyAlpha();
        }

        private void OnEnable() { TryBind(); }
        private void OnDisable() { Unbind(); }
        private void OnDestroy() { Unbind(); }

        private void Update()
        {
            if (_driver == null || _subs == null) TryBind();

            float dt = Time.unscaledDeltaTime;   // the game is frequently at Rate 0 and timeScale 0 when this runs
            if (_fadingIn)
            {
                float step = fadeInSeconds > 0.0001f ? dt / fadeInSeconds : 1f;
                _alpha = Mathf.MoveTowards(_alpha, 1f, step);
                if (_alpha >= 1f) { _fadingIn = false; _holdRemaining = holdSeconds; }
                ApplyAlpha();
                return;
            }
            if (_holdRemaining > 0f)
            {
                _holdRemaining -= dt;
                return;
            }
            if (_alpha > 0f)
            {
                float step = fadeOutSeconds > 0.0001f ? dt / fadeOutSeconds : 1f;
                _alpha = Mathf.MoveTowards(_alpha, 0f, step);
                ApplyAlpha();
            }
        }

        private void ApplyAlpha()
        {
            if (scrim != null)
            {
                Color c = ScrimColour;
                c.a = scrimAlpha * _alpha;
                scrim.color = c;
            }
            if (line != null)
            {
                Color c = LineColour;
                // The text rides slightly ahead of the scrim so it does not read as a grey word on a grey wash.
                c.a = Mathf.Clamp01(_alpha * 1.15f);
                line.color = c;
            }
            if (detail != null)
            {
                Color c = new Color(0.58f, 0.54f, 0.47f, 1f);
                c.a = Mathf.Clamp01((_alpha - 0.25f) / 0.75f);
                detail.color = c;
            }
            if (canvas != null) canvas.enabled = _alpha > 0.001f;
        }

        // ---------------------------------------------------------------- flow binding

        private void TryBind()
        {
            GameFlow flow = GameFlow.Current;
            SimulationDriver driver = flow != null ? flow.Driver : null;
            if (driver == null) return;
            if (ReferenceEquals(driver, _driver) && _subs != null) return;
            Unbind();
            _driver = driver;
            _subs = new IDisposable[]
            {
                driver.Events.Subscribe<DeathScreenRequested>(OnDeathScreen),
                driver.Events.Subscribe<PlayerStateChanged>(OnPlayerState),
                driver.Events.Subscribe<SceneFlow>(OnSceneFlow),
            };
        }

        private void Unbind()
        {
            if (_subs != null)
            {
                for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
                _subs = null;
            }
            _driver = null;
        }

        private void OnDeathScreen(DeathScreenRequested e)
        {
            Shown++;
            _fadingIn = true;
            _holdRemaining = 0f;
            // PhaseReached is the only fact on the event this layer can render. CauseAttackIdHash is an FNV-1a hash
            // with no id -> name registry reachable from Presentation (AttackDefinition lives in Combat, which this
            // assembly must never reference), so §23.6's "cause of death" line is requested, not invented.
            if (detail != null) detail.text = e.PhaseReached > 0 ? "phase " + e.PhaseReached : "";
            ApplyAlpha();
        }

        /// <summary>
        /// The player stood up again. Begin the fade immediately rather than finishing the hold.
        /// <para>
        /// This is what keeps the card honest against a retry it does not control. The arena retries IN PLACE 1.5 s
        /// after death (<c>ArenaSceneRoot.retryDelaySeconds</c>) with no scene reload, and the card is not due until
        /// +1.20 s — so without this the card would hold and fade over a fight that had already restarted. With it,
        /// the card is bounded by the retry whatever that number is, and lengthening the retry (see H5_DREAD.md §9)
        /// becomes an improvement rather than a prerequisite.
        /// </para>
        /// </summary>
        private void OnPlayerState(PlayerStateChanged e)
        {
            if (e.To == PlayerState.Death || _alpha <= 0f) return;
            _fadingIn = false;
            _holdRemaining = 0f;
        }

        private void OnSceneFlow(SceneFlow e)
        {
            if (e.Kind != SceneFlowKind.FadeBegin) return;
            _fadingIn = false;
            _holdRemaining = 0f;
            _alpha = 0f;
            ApplyAlpha();
        }

        /// <summary>Generator / test wiring.</summary>
        public void Configure(Canvas cardCanvas, Image cardScrim, TextMeshProUGUI headline, TextMeshProUGUI detailLine,
            float fadeIn, float hold, float fadeOut, float peakScrimAlpha)
        {
            canvas = cardCanvas;
            scrim = cardScrim;
            line = headline;
            detail = detailLine;
            fadeInSeconds = fadeIn;
            holdSeconds = hold;
            fadeOutSeconds = fadeOut;
            scrimAlpha = peakScrimAlpha;
        }
    }
}
