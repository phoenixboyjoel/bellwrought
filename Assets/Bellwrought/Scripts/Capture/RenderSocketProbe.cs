// Bellwrought.Capture — the render-socket contact probe (A6 §2.4 "T_vis is computed geometrically"; fix wave 2, critic defect 3).
// Every rendered frame, after the Animator and the player's render interpolation have run (the runner calls Measure from its
// LateUpdate, execution order -500, after PlayerController's -800), it reads the *rendered* weapon's wpn_base/wpn_mid/wpn_tip
// (/wpn_hook) socket world positions through WeaponSocketLocator (IRenderedWeaponSockets seam or the transform-name contract),
// builds the weapon capsule chain from the equipped WeaponDefinition's link radii, sweeps each link from its previous-frame
// pose to the current one, and tests it against the target's hurtbox capsules (ICombatant.GetHurtbox at the frame's
// interpolation alpha). The first overlapping frame while the player runs an attack timeline is the visible contact
// (visibleContact.method = "renderSocket"). This is a measurement of what the eye sees; the simulation's own HitContact tick
// is never consulted here. No allocation per frame after the first Measure.
//
// B8 (fix wave 3): socket TRANSFORMS are correct while the weapon MESH is not drawn, so the probe used to "measure" a
// contact for a weapon nobody could see — three captures passed with 0 flags while the blade was absent from the whole
// active window. Every measured frame now also answers "was the equipped weapon actually being drawn?" from the weapon
// rig's Renderers (enabled / activeInHierarchy / non-degenerate lossyScale / not ShadowsOnly / isVisible), plus a
// separate per-camera frustum fact for the gameplay camera. See Docs/WaveB/B8_contact_visibility_report.md.
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    // "Camera" would otherwise bind to the Bellwrought.Camera NAMESPACE from inside Bellwrought.Capture.
    using Camera = UnityEngine.Camera;

    // Order 900: after PlayerAnimationDriver (0) and SimPoseInterpolator (100), so the sockets are read from the pose that
    // will actually be rendered this frame — the same pose the FrameDumper is about to photograph.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(900)]
    public sealed class RenderSocketProbe : MonoBehaviour
    {
        public const string MethodRenderSocket = "renderSocket";
        public const string MethodSimContact = "simContact";
        public const int MaxLinks = 4;
        /// <summary>Sweep sub-sampling step between the previous and the current socket pose (metres of endpoint travel).</summary>
        public const float SweepStepMetres = ContactSweep.SweepStepMetres;
        /// <summary>Any lossyScale axis below this counts as collapsed: a 0.1 mm weapon draws nothing a camera can resolve.</summary>
        public const float DegenerateScale = 1e-4f;
        /// <summary>
        /// How far outside an authored active window a frame still counts as "in the window" for the per-frame
        /// window facts. One tick, matching Tools/analyze/contact_analyzer.py's WINDOW_EDGE_TOLERANCE_TICKS: the
        /// probe measures in LateUpdate and the resolver sweeps inside the tick, so they may straddle an edge.
        /// </summary>
        public const int WindowEdgeToleranceTicks = 1;

        [SerializeField] private PresentationContext context;
        [SerializeField] private PlayerController player;
        [SerializeField, Tooltip("The player's rendered root (visual root the FBX lives under). Sockets are searched below it.")]
        private Transform playerVisualRoot;
        [SerializeField, Tooltip("Gameplay camera the drawn-check also frustum-tests the weapon bounds against. Optional: null only drops the per-camera fact.")]
        private Camera visibilityCamera;

        private static readonly Renderer[] NoRenderers = new Renderer[0];

        private readonly WeaponSocketLocator _locator = new WeaponSocketLocator();
        private readonly ContactLink[] _links = new ContactLink[MaxLinks];
        private readonly ContactSample[] _contacts = new ContactSample[ContactSweep.MaxContactsPerFrame];
        private readonly Vector3[] _socketNow = new Vector3[WeaponSocketLocator.SocketNames.Length];
        private readonly bool[] _socketValid = new bool[WeaponSocketLocator.SocketNames.Length];
        private readonly Plane[] _frustum = new Plane[6];
        private Renderer[] _weaponRenderers = NoRenderers;
        private Transform _weaponRoot;
        private Transform _weaponRig;
        private int _locatorResolves = -1;
        private bool _rendererResolveTried;
        private int _linkCount;
        private bool _hasPrev;
        private long _measuredTick = -1;
        private long _frames;
        private System.Action<RenderSocketProbe> _onMeasured;
        private bool _armed;
        private CombatantId _targetId = CombatantId.None;

        // ---- last measurement
        public bool Detected { get; private set; }
        public AttackInstanceId Instance { get; private set; }
        public int AttackIdHash { get; private set; }
        public Vector3 Point { get; private set; }
        public Vector3 Normal { get; private set; }
        public ContactBand Band { get; private set; }
        public HurtZone Zone { get; private set; }
        public SurfaceFamily Surface { get; private set; }
        public int HurtboxIndex { get; private set; } = -1;
        public int LinkIndex { get; private set; } = -1;
        public float SubSample { get; private set; }
        /// <summary>True when the player's attack timeline was running during the measurement (contacts outside attacks are ignored).</summary>
        public bool AttackActive { get; private set; }

        // ---- last measurement: the whole contact set, and WHERE IN THE ATTACK the frame sat (Wave H, H6)
        /// <summary>Overlaps recorded this frame: one per (link x hurtbox) pair, never just the deepest one.</summary>
        public int ContactCount { get; private set; }
        public ContactSample Contact(int i) => _contacts[i];
        /// <summary>Overlaps that did not fit the fixed buffer. Non-zero is a defect in the buffer size, and is reported.</summary>
        public int ContactsDropped { get; private set; }
        /// <summary>
        /// Attack-relative tick of this frame (<c>tick - ActiveAttackStartTick</c>), or -1 outside an attack. For the
        /// PLAYER this counts from the attack STATE entry, so the wind-up occupies ticks 0..windUpEnd; for a boss
        /// BossEncounter only exposes a definition while its window is open, so 0 is the window's first tick.
        /// </summary>
        public int AttackLocalTick { get; private set; } = -1;
        /// <summary>Index of the authored active window this frame is inside (edge tolerance applied), else -1.</summary>
        public int ActiveWindowIndex { get; private set; } = -1;
        /// <summary>True when this frame lies in [activeStart - 1, activeEnd + 1] of some authored window.</summary>
        public bool InActiveWindow { get; private set; }
        /// <summary>Absolute tick the credited window opened, or -1 when this frame is in no window.</summary>
        public long ActiveWindowStartTick { get; private set; } = -1;
        /// <summary>Absolute tick the credited window closes (exclusive), or -1.</summary>
        public long ActiveWindowEndTick { get; private set; } = -1;
        /// <summary>
        /// Bit mask over <see cref="ContactBand"/> of the bands this attack can actually hurt with - the highest
        /// BandScale it presents, the same link HitDetection.OpenWindow picks. 0 outside an attack.
        /// </summary>
        public int DamagingBandMask { get; private set; }

        // ---- last measurement: was the weapon the sockets belong to actually DRAWN? (B8)
        /// <summary>
        /// True when the drawn-check could be evaluated at all this frame, i.e. the rendered weapon rig was located
        /// (a <c>Weapon_R</c> transform under the player's visual root). False means UNKNOWN — never "drawn": the writer
        /// omits the fact and the analyzer refuses to PASS rather than assuming a mesh nobody looked for was on screen.
        /// </summary>
        public bool VisibilityMeasured { get; private set; }
        /// <summary>Renderers found on the equipped weapon rig (all of them, drawn or not).</summary>
        public int RendererCount { get; private set; }
        /// <summary>Renderers that could draw: component enabled, GameObject active in hierarchy, non-degenerate lossyScale, not ShadowsOnly.</summary>
        public int RenderersEnabled { get; private set; }
        /// <summary>Of those, the ones Unity's culling last reported visible (<c>Renderer.isVisible</c>).</summary>
        public int RenderersDrawn { get; private set; }
        /// <summary>The fact the contact gate keys off: at least one weapon renderer was actually being drawn on this frame.</summary>
        public bool RendererDrawn { get; private set; }
        /// <summary>
        /// Extra, NOT part of <see cref="RendererDrawn"/>: at least one draw-capable weapon renderer's bounds intersected the
        /// gameplay camera's frustum. Recorded because <c>isVisible</c> is true for ANY camera (the four review cameras
        /// included), so it alone cannot say the gameplay view saw the weapon. False whenever no camera is bound.
        /// </summary>
        public bool RendererInGameplayFrustum { get; private set; }
        /// <summary>The camera the frustum fact was measured against, or "" when none is bound.</summary>
        public string VisibilityCameraName => visibilityCamera != null ? visibilityCamera.name : "";
        public bool HasVisibilityCamera => visibilityCamera != null;
        /// <summary>Sockets resolved on the rendered rig (0 until B2's weapon attach lands; the analysis then stays on simContact and cannot PASS).</summary>
        public int SocketCount => _locator.SocketCount;
        public bool HasSockets => _locator.HasSockets;
        public bool UsesSeam => _locator.UsesSeam;
        public int LinkCount => _linkCount;
        public long MeasuredTick => _measuredTick;
        public long Frames => _frames;
        public string Method => HasSockets ? MethodRenderSocket : MethodSimContact;

        public ContactLink Link(int i) => _links[i];
        public bool SocketValid(int i) => i >= 0 && i < _socketValid.Length && _socketValid[i];
        public Vector3 Socket(int i) => _socketNow[i];

        public void Bind(PresentationContext ctx, PlayerController playerController, Transform visualRoot)
        {
            context = ctx;
            player = playerController;
            playerVisualRoot = visualRoot;
            _locator.Bind(visualRoot);
            _hasPrev = false;
            InvalidateRenderers();
        }

        /// <summary>Binds the gameplay camera the drawn-check frustum-tests against (optional; null only drops that one fact).</summary>
        public void BindCamera(Camera camera)
        {
            visibilityCamera = camera;
        }

        /// <summary>Binds only the rendered player root (generator / test wiring; no combat context or player needed).</summary>
        public void BindVisualRoot(Transform visualRoot)
        {
            playerVisualRoot = visualRoot;
            _locator.Bind(visualRoot);
            _hasPrev = false;
            InvalidateRenderers();
        }

        /// <summary>True while a scenario is measuring; the probe costs nothing outside one.</summary>
        public bool IsArmed => _armed;

        /// <summary>
        /// Starts measuring every rendered frame and calls <paramref name="onMeasured"/> straight after each measurement, so
        /// the runner writes the analysis frame from the pose that was rendered rather than from the pose at tick time.
        /// </summary>
        public void Arm(System.Action<RenderSocketProbe> onMeasured)
        {
            _onMeasured = onMeasured;
            _armed = true;
            ResetHistory();
        }

        public void Disarm()
        {
            _armed = false;
            _onMeasured = null;
        }

        private void LateUpdate()
        {
            if (!_armed || context == null || context.Clock == null) return;
            Measure(context.Clock.Tick, context.HasDriver ? context.Driver.InterpolationAlpha : 0f);
            if (_onMeasured != null) _onMeasured(this);
        }

        /// <summary>Packs the last measurement for the analysis writer.</summary>
        public AnalysisWriter.RenderContact ToRenderContact()
        {
            return new AnalysisWriter.RenderContact(HasSockets, SocketCount, Detected, Instance, AttackIdHash, Point, Band, Zone, Surface, LinkIndex, HurtboxIndex, SubSample,
                VisibilityMeasured, RendererDrawn, RendererCount, RenderersEnabled, RenderersDrawn, RendererInGameplayFrustum)
            {
                Subject = AnalysisWriter.SubjectPlayer,
                TargetId = _targetId,
                Contacts = _contacts,
                ContactCount = ContactCount,
                ContactsDropped = ContactsDropped,
                AttackLocalTick = AttackLocalTick,
                ActiveWindowIndex = ActiveWindowIndex,
                InActiveWindow = InActiveWindow,
                ActiveWindowStartTick = ActiveWindowStartTick,
                ActiveWindowEndTick = ActiveWindowEndTick,
                DamagingBandMask = DamagingBandMask,
            };
        }

        private void OnEnable()
        {
            if (playerVisualRoot != null && _locator.Root != playerVisualRoot) { _locator.Bind(playerVisualRoot); InvalidateRenderers(); }
        }

        /// <summary>Forgets the previous pose (scenario start / reset) so the first sweep is a point test.</summary>
        public void ResetHistory()
        {
            _hasPrev = false;
            Detected = false;
            _measuredTick = -1;
        }

        /// <summary>
        /// Measures the current rendered frame for <paramref name="tick"/> (call once per rendered frame, after animation and render
        /// interpolation). <paramref name="alpha"/> is the driver's interpolation alpha so hurtboxes are sampled at the same sub-tick.
        /// </summary>
        public void Measure(long tick, float alpha)
        {
            _frames++;
            _measuredTick = tick;
            Detected = false;
            HurtboxIndex = -1;
            LinkIndex = -1;
            AttackActive = false;
            ContactCount = 0;
            ContactsDropped = 0;
            AttackLocalTick = -1;
            ActiveWindowIndex = -1;
            InActiveWindow = false;
            ActiveWindowStartTick = -1;
            ActiveWindowEndTick = -1;
            DamagingBandMask = 0;
            if (playerVisualRoot == null && player != null) { playerVisualRoot = player.transform; _locator.Bind(playerVisualRoot); InvalidateRenderers(); }
            _locator.Refresh();
            // Before any early return: whether the weapon was drawn is a fact about EVERY measured frame, not only about the
            // frames that happened to overlap a hurtbox. A contact recorded on a frame with no drawn weapon is the defect.
            MeasureVisibility();
            ReadSockets();
            BuildLinks();
            if (!_hasPrev)
            {
                for (int i = 0; i < _linkCount; i++) _links[i].Prev = _links[i].Now;
                _hasPrev = _linkCount > 0;
            }
            if (_linkCount == 0 || context == null) { CarryPrev(); return; }

            IAttackTrackSource source = player != null ? player.Combatant : null;
            AttackDefinition def = source != null ? source.ActiveDefinition : null;
            AttackActive = def != null;
            ICombatant target = context.Target;
            _targetId = target != null ? target.Id : CombatantId.None;
            if (!AttackActive) { CarryPrev(); return; }

            // The window facts, recorded on EVERY frame of the attack whether or not anything overlapped. Without
            // them "first contact" means "first contact anywhere in the attack state", which for the player includes
            // the whole wind-up: that is the entire CONTACT_LATE artefact (Docs/WaveH/AUDIT_contact_accuracy.md).
            DescribeWindow(def, tick - source.ActiveAttackStartTick);
            if (target == null || target.IsDead) { CarryPrev(); return; }

            AttackInstanceId instance = source.ParentInstance;
            int dropped;
            ContactCount = ContactSweep.Sweep(_links, _linkCount, target, tick, alpha, _contacts, out dropped);
            ContactsDropped = dropped;
            int deepest = ContactSweep.Deepest(_contacts, ContactCount);
            if (deepest >= 0)
            {
                // The legacy single-contact fields still report the deepest pair, for the overlay and for every
                // reader written before the array existed. The ARRAY is the evidence.
                ContactSample sample = _contacts[deepest];
                Detected = true;
                Instance = instance;
                AttackIdHash = def.IdHash;
                Point = sample.Point;
                Normal = sample.Normal;
                Band = sample.Band;
                Zone = sample.Zone;
                Surface = sample.Surface;
                HurtboxIndex = sample.Hurtbox;
                LinkIndex = sample.Link;
                SubSample = sample.SubSample;
            }
            CarryPrev();
        }

        /// <summary>
        /// Fills the per-frame window facts from the authored windows of <paramref name="def"/>. The credited window
        /// is the one this frame lies in with <see cref="WindowEdgeToleranceTicks"/> applied; when the frame is in
        /// none (wind-up, the gap between two windows, recovery) the index is -1 and the writer says so.
        /// </summary>
        private void DescribeWindow(AttackDefinition def, long localTickLong)
        {
            int local = localTickLong > int.MaxValue ? int.MaxValue : (localTickLong < int.MinValue ? int.MinValue : (int)localTickLong);
            AttackLocalTick = local;
            DamagingBandMask = ContactSweep.DamagingBandMask(def);
            ActiveWindowIndex = -1;
            InActiveWindow = false;
            ActiveWindowStartTick = -1;
            ActiveWindowEndTick = -1;
            long attackStart = _measuredTick - local;
            for (int w = 0; w < def.ActiveWindowCount; w++)
            {
                int start = def.ActiveStartTick(w);
                int end = def.ActiveEndTick(w);
                if (local < start - WindowEdgeToleranceTicks || local > end + WindowEdgeToleranceTicks) continue;
                ActiveWindowIndex = w;
                InActiveWindow = true;
                ActiveWindowStartTick = attackStart + start;
                ActiveWindowEndTick = attackStart + end;
                return;
            }
        }

        private void CarryPrev()
        {
            for (int i = 0; i < _linkCount; i++) _links[i].Prev = _links[i].Now;
        }

        // ------------------------------------------------------------------ B8: is the weapon actually drawn?

        /// <summary>Drops the cached weapon renderers so the next measurement re-resolves them (bind / equip / re-parent).</summary>
        public void InvalidateRenderers()
        {
            _weaponRenderers = NoRenderers;
            _weaponRoot = null;
            _weaponRig = null;
            _rendererResolveTried = false;
            _locatorResolves = -1;
            VisibilityMeasured = false;
            RendererDrawn = false;
            RendererCount = 0;
            RenderersEnabled = 0;
            RenderersDrawn = 0;
            RendererInGameplayFrustum = false;
        }

        /// <summary>
        /// Answers "was the equipped weapon being drawn on this frame?" from its Renderers. A renderer can draw only when the
        /// component is enabled, its GameObject is active in the hierarchy, its lossyScale has not collapsed and it is not
        /// ShadowsOnly; on top of that Unity's culling must have kept it (<c>Renderer.isVisible</c>).
        /// <para>
        /// <c>isVisible</c> is true when ANY camera sees the renderer — the four review cameras and, in the editor, the Scene
        /// view all count — so it is a weak "somebody drew it", not "the gameplay view drew it". That is deliberate: the
        /// defect this catches is the renderer being culled from EVERY camera (stale skinned bounds during a fast swing), and
        /// keying the flag off a camera-agnostic fact cannot fail a run merely because the gameplay camera looked away. The
        /// per-camera fact is recorded separately in <see cref="RendererInGameplayFrustum"/>.
        /// </para>
        /// </summary>
        private void MeasureVisibility()
        {
            VisibilityMeasured = false;
            RendererCount = 0;
            RenderersEnabled = 0;
            RenderersDrawn = 0;
            RendererDrawn = false;
            RendererInGameplayFrustum = false;
            RefreshWeaponRenderers();
            if (_weaponRoot == null) return; // rig not located: UNKNOWN, and the writer must not claim it was drawn
            VisibilityMeasured = true;
            Renderer[] renderers = _weaponRenderers;
            RendererCount = renderers.Length;
            bool hasCamera = visibilityCamera != null;
            if (hasCamera) GeometryUtility.CalculateFrustumPlanes(visibilityCamera, _frustum); // non-allocating overload
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (!r.enabled) continue;
                if (!r.gameObject.activeInHierarchy) continue;
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                Vector3 scale = r.transform.lossyScale;
                if (Mathf.Abs(scale.x) < DegenerateScale || Mathf.Abs(scale.y) < DegenerateScale || Mathf.Abs(scale.z) < DegenerateScale) continue;
                RenderersEnabled++;
                if (hasCamera && GeometryUtility.TestPlanesAABB(_frustum, r.bounds)) RendererInGameplayFrustum = true;
                if (!r.isVisible) continue;
                RenderersDrawn++;
            }
            RendererDrawn = RenderersDrawn > 0;
        }

        /// <summary>
        /// Keeps <see cref="_weaponRenderers"/> pointed at the equipped rig. Re-resolves only on the events that can change it
        /// (first measurement, the socket locator re-resolving, the active weapon child swapping, a destroyed renderer), so the
        /// per-frame cost is one child-count walk and one null scan — no allocation.
        /// </summary>
        private void RefreshWeaponRenderers()
        {
            if (playerVisualRoot == null)
            {
                _weaponRenderers = NoRenderers;
                _weaponRoot = null;
                _weaponRig = null;
                return;
            }
            if (_locatorResolves != _locator.Resolves) { _locatorResolves = _locator.Resolves; ResolveWeaponRenderers(); return; }
            if (!_rendererResolveTried) { ResolveWeaponRenderers(); return; }
            if (_weaponRoot == null) return; // no Weapon_R under the visual root; retried when the locator re-resolves
            if (!ReferenceEquals(ActiveChild(_weaponRoot), _weaponRig)) { ResolveWeaponRenderers(); return; }
            for (int i = 0; i < _weaponRenderers.Length; i++)
            {
                if (_weaponRenderers[i] == null) { ResolveWeaponRenderers(); return; }
            }
        }

        /// <summary>Resolve-time only (bind / equip): finds Weapon_R, takes the equipped (active) rig under it and caches its renderers.</summary>
        private void ResolveWeaponRenderers()
        {
            _rendererResolveTried = true;
            _weaponRenderers = NoRenderers;
            _weaponRoot = null;
            _weaponRig = null;
            if (playerVisualRoot == null) return;
            _weaponRoot = FindByName(playerVisualRoot, WeaponSocketLocator.WeaponRootName);
            if (_weaponRoot == null) return;
            _weaponRig = ActiveChild(_weaponRoot);
            Transform search = _weaponRig != null ? _weaponRig : _weaponRoot;
            _weaponRenderers = search.GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>The equipped rig: the first active direct child of Weapon_R (a swap toggles active flags, not the child count).</summary>
        private static Transform ActiveChild(Transform weaponRoot)
        {
            if (weaponRoot == null) return null;
            for (int i = 0; i < weaponRoot.childCount; i++)
            {
                Transform c = weaponRoot.GetChild(i);
                if (c.gameObject.activeInHierarchy) return c;
            }
            return null;
        }

        private static Transform FindByName(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true); // resolve-time only
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return null;
        }

        private void ReadSockets()
        {
            for (int i = 0; i < _socketValid.Length; i++)
            {
                Vector3 p;
                _socketValid[i] = _locator.TryGet(i, out p);
                _socketNow[i] = p;
            }
        }

        /// <summary>Builds the rendered chain from the equipped WeaponDefinition (link socket names + radii); falls back to base→mid→tip(→hook) with the min chain radius.</summary>
        private void BuildLinks()
        {
            int previousCount = _linkCount;
            _linkCount = 0;
            WeaponDefinition weapon = player != null && player.Core != null ? player.Core.Weapon : null;
            if (weapon != null && weapon.ChainLength > 0)
            {
                for (int c = 0; c < weapon.ChainLength && _linkCount < MaxLinks; c++)
                {
                    CapsuleChainLink link = weapon.ChainLink(c);
                    int from = WeaponSocketLocator.IndexOf(link.fromSocket);
                    int to = WeaponSocketLocator.IndexOf(link.toSocket);
                    bool valid = from >= 0 && to >= 0 && _socketValid[from] && _socketValid[to];
                    ContactLink r = _links[_linkCount];
                    r.Band = link.band;
                    r.FromSocket = from;
                    r.ToSocket = to;
                    r.Valid = valid;
                    if (valid) r.Now = new Capsule(_socketNow[from], _socketNow[to], link.radius > 0f ? link.radius : 0.05f);
                    if (_linkCount >= previousCount) r.Prev = r.Now;
                    _links[_linkCount++] = r;
                }
                return;
            }
            // No weapon data: the bare socket chain still shows where the rendered weapon is (overlay), with a nominal radius.
            for (int i = 0; i + 1 < WeaponSocketLocator.SocketNames.Length && _linkCount < MaxLinks; i++)
            {
                if (!_socketValid[i] || !_socketValid[i + 1]) continue;
                ContactLink r = _links[_linkCount];
                r.Band = i == 2 ? ContactBand.Blade : ContactBand.Shaft;
                r.FromSocket = i;
                r.ToSocket = i + 1;
                r.Valid = true;
                r.Now = new Capsule(_socketNow[i], _socketNow[i + 1], 0.06f);
                if (_linkCount >= previousCount) r.Prev = r.Now;
                _links[_linkCount++] = r;
            }
        }
    }
}
