// Bellwrought.Capture — the render-socket contact probe (A6 §2.4 "T_vis is computed geometrically"; fix wave 2, critic defect 3).
// Every rendered frame, after the Animator and the player's render interpolation have run (the runner calls Measure from its
// LateUpdate, execution order -500, after PlayerController's -800), it reads the *rendered* weapon's wpn_base/wpn_mid/wpn_tip
// (/wpn_hook) socket world positions through WeaponSocketLocator (IRenderedWeaponSockets seam or the transform-name contract),
// builds the weapon capsule chain from the equipped WeaponDefinition's link radii, sweeps each link from its previous-frame
// pose to the current one, and tests it against the target's hurtbox capsules (ICombatant.GetHurtbox at the frame's
// interpolation alpha). The first overlapping frame while the player runs an attack timeline is the visible contact
// (visibleContact.method = "renderSocket"). This is a measurement of what the eye sees; the simulation's own HitContact tick
// is never consulted here. No allocation per frame after the first Measure.
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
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
        public const float SweepStepMetres = 0.15f;

        /// <summary>One rendered weapon link (world space) with its previous-frame pose.</summary>
        public struct RenderedLink
        {
            public Capsule Now;
            public Capsule Prev;
            public ContactBand Band;
            public int FromSocket;
            public int ToSocket;
            public bool Valid;
        }

        [SerializeField] private PresentationContext context;
        [SerializeField] private PlayerController player;
        [SerializeField, Tooltip("The player's rendered root (visual root the FBX lives under). Sockets are searched below it.")]
        private Transform playerVisualRoot;

        private readonly WeaponSocketLocator _locator = new WeaponSocketLocator();
        private readonly RenderedLink[] _links = new RenderedLink[MaxLinks];
        private readonly Vector3[] _socketNow = new Vector3[WeaponSocketLocator.SocketNames.Length];
        private readonly bool[] _socketValid = new bool[WeaponSocketLocator.SocketNames.Length];
        private int _linkCount;
        private bool _hasPrev;
        private long _measuredTick = -1;
        private long _frames;
        private System.Action<RenderSocketProbe> _onMeasured;
        private bool _armed;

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
        /// <summary>Sockets resolved on the rendered rig (0 until B2's weapon attach lands; the analysis then stays on simContact and cannot PASS).</summary>
        public int SocketCount => _locator.SocketCount;
        public bool HasSockets => _locator.HasSockets;
        public bool UsesSeam => _locator.UsesSeam;
        public int LinkCount => _linkCount;
        public long MeasuredTick => _measuredTick;
        public long Frames => _frames;
        public string Method => HasSockets ? MethodRenderSocket : MethodSimContact;

        public RenderedLink Link(int i) => _links[i];
        public bool SocketValid(int i) => i >= 0 && i < _socketValid.Length && _socketValid[i];
        public Vector3 Socket(int i) => _socketNow[i];

        public void Bind(PresentationContext ctx, PlayerController playerController, Transform visualRoot)
        {
            context = ctx;
            player = playerController;
            playerVisualRoot = visualRoot;
            _locator.Bind(visualRoot);
            _hasPrev = false;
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
            return new AnalysisWriter.RenderContact(HasSockets, SocketCount, Detected, Instance, AttackIdHash, Point, Band, Zone, Surface, LinkIndex, HurtboxIndex, SubSample);
        }

        private void OnEnable()
        {
            if (playerVisualRoot != null && _locator.Root != playerVisualRoot) _locator.Bind(playerVisualRoot);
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
            if (playerVisualRoot == null && player != null) { playerVisualRoot = player.transform; _locator.Bind(playerVisualRoot); }
            _locator.Refresh();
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
            if (!AttackActive || target == null || target.IsDead) { CarryPrev(); return; }

            AttackInstanceId instance = source.ParentInstance;
            int hash = def.IdHash;
            float best = float.MaxValue;
            int hurtboxes = target.HurtboxCount;
            for (int l = 0; l < _linkCount; l++)
            {
                if (!_links[l].Valid) continue;
                Capsule w0 = _links[l].Prev;
                Capsule w1 = _links[l].Now;
                float moved = CapsuleMath.MaxEndpointTravel(in w0, in w1);
                int k = moved <= 1e-5f ? 1 : (int)Mathf.Ceil(moved / SweepStepMetres);
                if (k < 1) k = 1;
                for (int s = 1; s <= k; s++)
                {
                    float u = s / (float)k;
                    Capsule cap = CapsuleMath.Lerp(in w0, in w1, u);
                    for (int h = 0; h < hurtboxes; h++)
                    {
                        Capsule hurt; HurtZone zone; SurfaceFamily surface;
                        target.GetHurtbox(h, tick, alpha, out hurt, out zone, out surface);
                        if (hurt.Radius <= 0f) continue;
                        Vector3 point, normal; float dist;
                        bool overlap = CapsuleMath.Overlap(in cap, in hurt, out point, out normal, out dist);
                        if (!overlap || dist >= best) continue;
                        best = dist;
                        Detected = true;
                        Instance = instance;
                        AttackIdHash = hash;
                        Point = point;
                        Normal = normal;
                        Band = _links[l].Band;
                        Zone = zone;
                        Surface = surface;
                        HurtboxIndex = h;
                        LinkIndex = l;
                        SubSample = u;
                    }
                    if (Detected && s == k) break;
                }
            }
            CarryPrev();
        }

        private void CarryPrev()
        {
            for (int i = 0; i < _linkCount; i++) _links[i].Prev = _links[i].Now;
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
                    RenderedLink r = _links[_linkCount];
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
                RenderedLink r = _links[_linkCount];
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
