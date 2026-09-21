// Bellwrought.Presentation — the two marks that say WHERE the target is (R-049; MASTER_PROMPT §11 line 1277; D-024d).
//
// One component, because the two marks are two states of one question and must hand off cleanly:
//
//   * the LOCK RETICLE, projected onto the target's own chest point. What shipped before this lane was an Image pinned
//     at anchor (0.5, 0.5) with a fixed (0, 40) px offset and a fixed 120x120 size, and `HudView` did nothing to it but
//     `lockMarker.enabled = m.HardLocked`. NOTHING EVER MOVED IT. It was a bracket near the middle of the screen, not a
//     marker on a target, and at the D-024a pose - where a hard lock aims 55 % of the way from the player to the target
//     and the target can be 14 m away - the middle of the screen is not where the target is.
//   * the EDGE MARKER, on the screen edge, on the bearing to the target, when the target is outside the frame. This is
//     the compensation lane E4 owes the player: E4 deleted the rule that stopped Morrowfang attacking while it was off
//     camera (it was a switch the player held under a free orbit) and measured that the boss now attacks identically at
//     all 24 camera yaws. Section 11 always answered an off-frame boss with an indicator; the boss could never
//     legitimately be off frame before, so the indicator was never built.
//
// THE RULES THIS OBEYS, stated because they are the ones easiest to break:
//   * It is INFORMATION, not decoration. Position is the bearing, rotation points outward along it, size is proximity,
//     and the whole silhouette changes while the target has committed to an attack. Four channels, all geometric.
//   * NO flash, bloom, shake, hit-stop or darkening. Nothing here animates on a timer; every change is a state change.
//     The project's standing rule is that weak feedback is fixed at the cause, not masked, and an indicator that worked
//     by strobing the screen would be exactly the thing that rule forbids.
//   * It never occludes the fight. The track is inset past the HUD on every side and the marker hides the moment the
//     target is back inside the frame, with hysteresis so it cannot strobe on the boundary.
//   * It honours `SettingsData.accessibility.screenEdgeBossIndicator`, which already existed with a settings row
//     ("Screen-edge boss marker") and no consumer anywhere. This is that consumer. No parallel toggle was added.
//
// It reads the RENDERED camera (`PresentationContext.GameplayCamera`), which is the pose after Cinemachine's brain and
// deoccluder have had their say, so the marker agrees with what the player is actually looking at. It does not
// reference `Bellwrought.Camera` at all - Presentation may not - and it does not poll lock state either: that arrives
// as `LockChanged` through `HudModel`, per SHARED_CONTRACTS §1.
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class BossMarkerView : MonoBehaviour
    {
        /// <summary>Canvas units kept clear of the left and right edges (the HUD's own 5 % safe margin).</summary>
        public const float SideInset = 96f;
        /// <summary>
        /// Canvas units kept clear of the TOP, measured rather than chosen: the always-on target strip ends at row 176
        /// (name 96..136, bar 140..158, Break bar 166..176), and an 88 px marker centred at 228 clears it by 8 px.
        /// It does overlap the TRANSIENT riposte panel (rows 200..242) when the target is above the top of the frame
        /// during a punish window; that is stated rather than designed around, because a Broken boss is not swinging.
        /// </summary>
        public const float TopInset = 228f;
        /// <summary>
        /// Canvas units kept clear of the BOTTOM. The Toll/weapon cluster moved to the bottom-LEFT corner this lane, and
        /// an elliptical track at this inset passes above it - proved by a 720-step sweep
        /// in HudPrefabGenerator, not asserted here.
        /// </summary>
        public const float BottomInset = 150f;
        public const float MarkerSize = 88f;
        /// <summary>Reticle bracket size limits, canvas units. The floor keeps a distant target's brackets legible.</summary>
        public const float ReticleMinHalf = 26f;
        public const float ReticleMaxHalf = 190f;
        /// <summary>Fallback silhouette height (metres) when the target exposes no body volume.</summary>
        public const float DefaultSilhouetteMetres = 2.4f;

        [Header("Context")]
        [SerializeField] private PresentationContext context;
        [SerializeField, Tooltip("Source of the HudModel; lock state arrives on LockChanged, never polled off the camera.")]
        private HudView hud;
        [SerializeField] private AccessibilityService accessibility;
        [SerializeField, Tooltip("The canvas root rect. Bearings are solved in NDC and laid out in this rect's units.")]
        private RectTransform canvasRect;

        [Header("Marks")]
        [SerializeField, Tooltip("Four brackets projected ONTO the locked target, sized by its distance.")]
        private RectTransform lockReticle;
        [SerializeField] private Image lockReticleImage;
        [SerializeField, Tooltip("Root of the edge marker; its anchoredPosition is the bearing, its rotation points outward.")]
        private RectTransform edgeMarker;
        [SerializeField, Tooltip("The bell mouth itself. Its SPRITE is the committed state; its colour only reinforces it.")]
        private Image edgeArc;
        [SerializeField, Tooltip("Dark plate behind the mark, in the HUD's Back colour, so brass reads over sky and over lit stone.")]
        private Image edgePlate;

        [Header("Silhouettes (the committed state is a SHAPE change, never colour alone — §11.6)")]
        [SerializeField] private Sprite hollowSprite;
        [SerializeField] private Sprite struckSprite;
        [SerializeField] private Sprite hollowPlateSprite;
        [SerializeField] private Sprite struckPlateSprite;

        [Header("Colours (A5 §7; §11.6 Morrowfang: old brass and sickly amber)")]
        [SerializeField] private Color brass = new Color(0.78f, 0.62f, 0.30f, 1f);
        [SerializeField] private Color amber = new Color(0.93f, 0.71f, 0.24f, 1f);
        [SerializeField] private Color reticleColor = new Color(0.78f, 0.62f, 0.30f, 1f);

        private Transform _lockPoint;
        private CombatantId _lockPointId = CombatantId.None;
        private bool _markerVisible;
        private bool _reticleVisible;
        private bool _coreVisible;
        private bool _indicatorEnabled = true;
        private bool _reducedMotion;
        private bool _subscribed;

        /// <summary>Last solved bearing; a diagnostic and the surface the PlayMode evidence asserts on.</summary>
        public MarkerBearing LastBearing { get; private set; }
        public bool MarkerVisible => _markerVisible;
        public bool ReticleVisible => _reticleVisible;
        /// <summary>True when the marker is drawing its committed core (the target is winding up where you cannot see it).</summary>
        public bool CommittedVisible => _coreVisible;

        private void OnEnable()
        {
            Subscribe();
            ApplyAccessibility();
        }

        private void OnDisable()
        {
            if (_subscribed && accessibility != null) accessibility.Changed -= OnAccessibilityChanged;
            _subscribed = false;
        }

        private void Subscribe()
        {
            if (_subscribed || accessibility == null) return;
            accessibility.Changed += OnAccessibilityChanged;
            _subscribed = true;
        }

        private void OnAccessibilityChanged(AccessibilitySettings s)
        {
            if (s == null) return;
            _indicatorEnabled = s.screenEdgeBossIndicator;
            _reducedMotion = s.reducedMotion;
        }

        private void ApplyAccessibility()
        {
            if (accessibility == null) return;
            OnAccessibilityChanged(accessibility.Current);
        }

        private void LateUpdate()
        {
            Solve();
        }

        /// <summary>
        /// One pass: resolve the target's world point, project it, and place the two marks. Public so an evidence
        /// capture or a PlayMode test can step it deterministically instead of waiting on a frame that batchmode never
        /// delivers (batchmode frames are ~1 ms and WaitForEndOfFrame never fires).
        /// </summary>
        public void Solve()
        {
            Vector3 world;
            if (!TryResolveTargetPoint(out world)) { Hide(); return; }
            UnityEngine.Camera cam = context != null ? context.GameplayCamera : null;
            if (cam == null || canvasRect == null) { Hide(); return; }

            HudModel m = hud != null ? hud.Model : null;
            if (m == null || !m.HasTarget || m.TargetDead) { Hide(); return; }

            Vector3 local = cam.transform.InverseTransformPoint(world);
            MarkerBearing bearing = BossMarkerMath.Solve(local, RelativeYaw(cam, world), cam.fieldOfView, cam.aspect);
            LastBearing = bearing;

            Rect rect = canvasRect.rect;
            float halfW = rect.width * 0.5f;
            float halfH = rect.height * 0.5f;

            // ---- reticle: only under a hard lock, and only while the target really is in front of the lens.
            bool reticle = m.HardLocked && !bearing.Behind
                && Mathf.Abs(bearing.Ndc.x) <= 1f && Mathf.Abs(bearing.Ndc.y) <= 1f;
            SetReticle(reticle, bearing, cam, halfW, halfH);

            // ---- edge marker: off frame, wanted, and not already answered by the reticle.
            bool show = _indicatorEnabled && BossMarkerMath.ShouldShow(in bearing, _markerVisible) && !reticle;
            SetMarker(show, bearing, halfW, halfH, m);
        }

        /// <summary>
        /// Signed degrees from where the player is LOOKING to where the target is, measured around the PLAYER, not
        /// around the camera. The two differ by the 4.3 m boom and the difference matters exactly where it should: a
        /// boss two metres off the player's shoulder is 90 degrees away from the player and only 25 from the camera.
        /// The player's body is the frame of reference a fight is fought in, so it is the one the compass uses -
        /// while VISIBILITY stays the camera's question, because the camera is what is or is not showing the boss.
        /// Falls back to the camera's own position when no player is wired (the hub, before the runtime injection).
        /// </summary>
        private float RelativeYaw(UnityEngine.Camera cam, Vector3 world)
        {
            ICombatant player = context != null ? context.Player : null;
            Vector3 origin = player != null ? player.SimPosition : cam.transform.position;
            Vector3 toTarget = world - origin;
            toTarget.y = 0f;
            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            if (toTarget.sqrMagnitude < 1e-6f || forward.sqrMagnitude < 1e-6f) return 0f;
            return Vector3.SignedAngle(forward, toTarget, Vector3.up);
        }

        private bool TryResolveTargetPoint(out Vector3 world)
        {
            world = Vector3.zero;
            if (context == null) return false;
            HudModel m = hud != null ? hud.Model : null;
            // A camera-published lock transform wins when it names the combatant the HUD says is locked; this is the
            // seam CameraModeService.LockTargetChanged should be wired into (see SetLockPoint). Until it is, the
            // combatant's own chest point is the source, which is correct for every single-target fight that ships.
            if (_lockPoint != null && m != null && m.HardLocked && !m.LockedTarget.IsNone && m.LockedTarget == _lockPointId)
            {
                world = _lockPoint.position;
                return true;
            }
            ICombatant target = context.Target;
            if (target == null) return false;
            world = target.ChestPoint;
            return true;
        }

        /// <summary>
        /// Injection seam for a camera-published lock point (<c>CameraModeService.LockTargetChanged</c> carries exactly
        /// (id, Transform, hard)). Presentation cannot reference Bellwrought.Camera, so the scene root pushes it in.
        /// Passing a null transform clears it and the marker falls back to the combatant's chest point.
        /// </summary>
        public void SetLockPoint(CombatantId id, Transform point)
        {
            _lockPointId = point != null ? id : CombatantId.None;
            _lockPoint = point;
        }

        private void SetReticle(bool on, in MarkerBearing bearing, UnityEngine.Camera cam, float halfW, float halfH)
        {
            _reticleVisible = on;
            if (lockReticleImage != null && lockReticleImage.enabled != on) lockReticleImage.enabled = on;
            if (!on || lockReticle == null) return;
            lockReticle.anchoredPosition = new Vector2(bearing.Ndc.x * halfW, bearing.Ndc.y * halfH);
            float half = BossMarkerMath.ReticleHalfSize(SilhouetteMetres(), bearing.DistanceMetres, cam.fieldOfView,
                halfH, ReticleMinHalf, ReticleMaxHalf);
            lockReticle.sizeDelta = new Vector2(half * 2f, half * 2f);
            if (lockReticleImage != null) lockReticleImage.color = reticleColor;
        }

        private void SetMarker(bool on, in MarkerBearing bearing, float halfW, float halfH, HudModel m)
        {
            _markerVisible = on;
            if (edgeArc != null && edgeArc.enabled != on) edgeArc.enabled = on;
            if (edgePlate != null && edgePlate.enabled != on) edgePlate.enabled = on;
            if (!on)
            {
                _coreVisible = false;
                return;
            }
            if (edgeMarker == null) return;

            edgeMarker.anchoredPosition = BossMarkerMath.TrackPoint(bearing.Direction, halfW, halfH, SideInset, TopInset, BottomInset);
            edgeMarker.localRotation = Quaternion.Euler(0f, 0f, BossMarkerMath.OutwardRotation(bearing.Direction));
            // Proximity is the only size change on the HUD, and reducedMotion pins it: a marker that breathed as the
            // player walked would be motion for its own sake, and the bearing is the part that must survive.
            float scale = _reducedMotion ? 1f : BossMarkerMath.ProximityScale(bearing.DistanceMetres);
            edgeMarker.localScale = new Vector3(scale, scale, 1f);

            long tick = context != null && context.Clock != null ? context.Clock.Tick : 0L;
            bool committed = m != null && m.CommittedAt(tick);
            _coreVisible = committed;
            // Shape FIRST, colour second (§11.6 forbids colour alone): the whole silhouette changes - a clapper swings
            // into the bell's mouth - so the committed state survives every colour-vision preset and reads at 88 px.
            // The first draft drew the clapper as a separate Image over the hollow mark and a 3x crop of the rendered
            // frame showed the two had merged into one filled crescent, which is why this is a sprite swap.
            if (edgeArc != null)
            {
                Sprite wanted = committed ? struckSprite : hollowSprite;
                if (wanted != null && edgeArc.sprite != wanted) edgeArc.sprite = wanted;
                edgeArc.color = committed ? amber : brass;
            }
            if (edgePlate != null)
            {
                Sprite wantedPlate = committed ? struckPlateSprite : hollowPlateSprite;
                if (wantedPlate != null && edgePlate.sprite != wantedPlate) edgePlate.sprite = wantedPlate;
            }
        }

        private float SilhouetteMetres()
        {
            ICombatant target = context != null ? context.Target : null;
            if (target == null) return DefaultSilhouetteMetres;
            long tick = context.Clock != null ? context.Clock.Tick : 0L;
            Capsule body;
            target.GetBodyVolume(tick, out body);
            if (body.Radius <= 0f) return DefaultSilhouetteMetres;
            float height = Mathf.Abs(body.A.y - body.B.y) + body.Radius * 2f;
            return height > 0.2f ? height : DefaultSilhouetteMetres;
        }

        private void Hide()
        {
            _markerVisible = false;
            _reticleVisible = false;
            _coreVisible = false;
            if (edgeArc != null && edgeArc.enabled) edgeArc.enabled = false;
            if (edgePlate != null && edgePlate.enabled) edgePlate.enabled = false;
            if (lockReticleImage != null && lockReticleImage.enabled) lockReticleImage.enabled = false;
        }

        /// <summary>Scene wiring (the prefab carries the widgets; the scene supplies the context).</summary>
        public void SetContext(PresentationContext ctx)
        {
            context = ctx;
        }

        /// <summary>Generator wiring (Editor). Arrays and objects are owned by the generator.</summary>
        public void Bind(PresentationContext ctx, HudView view, AccessibilityService access, RectTransform canvas,
            RectTransform reticle, Image reticleImage, RectTransform marker, Image arc, Image plate,
            Sprite hollow, Sprite struck, Sprite hollowPlate, Sprite struckPlate)
        {
            context = ctx;
            hud = view;
            accessibility = access;
            canvasRect = canvas;
            lockReticle = reticle;
            lockReticleImage = reticleImage;
            edgeMarker = marker;
            edgeArc = arc;
            edgePlate = plate;
            hollowSprite = hollow;
            struckSprite = struck;
            hollowPlateSprite = hollowPlate;
            struckPlateSprite = struckPlate;
        }
    }
}
