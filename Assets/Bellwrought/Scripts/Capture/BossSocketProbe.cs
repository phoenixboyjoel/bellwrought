// Bellwrought.Capture — the BOSS-SUBJECT visible-contact probe (Wave H, H6; Docs/WaveH/H6_INSTRUMENT.md).
//
// THE BLOCKER THIS REMOVES. MASTER_PROMPT.txt §16.10 gates Boss Two on Morrowfang scoring "visible-contact accuracy
// ≥ 9.0". There was no instrument that could measure it: RenderSocketProbe.Bind takes a PlayerController and reads
// wpn_* sockets under the PLAYER's visual root, so its subject structurally could not be a boss. The 2026-09-21
// Morrowfang capture recorded ten boss hits with ZERO visible-contact data — every one NO_RENDER_CONTACT, every
// renderContactTick null — and its own README named this "the boss-subject gap the contact-gate work owns".
//
// WHAT IT MEASURES. The quadruped equivalent of the player's weapon chain: the rig's Hit_<Part>_<A|B|C> deform bones
// (SHARED_CONTRACTS §13, ruled by D-022; the reason bosses keep optimizeGameObjects OFF at import is that these must
// survive as real Transforms). Consecutive letters of a part form a capsule link — Hit_Jaw_A→Hit_Jaw_B is the bite
// volume, Hit_Chain_A→B→C is the dragging chain — and every link is swept against the PLAYER's hurtboxes through the
// same ContactSweep the player probe uses. One definition of "the rendered thing touched the target", two subjects.
//
// WHAT IT ASSUMES, STATED OUT LOUD. Two things here are not measured:
//   * The LINK RADIUS. A rig socket is a point; the rendered limb's thickness is not in the rig. The defaults below
//     are the design's own volume radii for Morrowfang (MorrowfangAttackDefinitions: bite 0.38, rake 0.42, rush 0.50,
//     chain 0.28), and they are settable, because a wrong radius moves the contact tick.
//   * The BAND LABEL per part. A boss attack authors no contact bands (bands.authored = false → ContactBandRule
//     .Uniform), and its sim-side damage volume is PROCEDURAL — BossHitVolume.Frontal / GroundImpact / FloorTrail —
//     with the band hand-assigned per attack. The table below mirrors those assignments so the analyzer's band
//     criterion compares like with like. It is a published mapping, not a measurement, and a disagreement between it
//     and the resolver is exactly the finding worth having.
using Bellwrought.Combat;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    using Camera = UnityEngine.Camera;

    // Order 901: after RenderSocketProbe (900), so a scene that carries both closes its tick with the boss
    // measurement in hand and the runner writes one frame holding both subjects' contacts.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(901)]
    public sealed class BossSocketProbe : MonoBehaviour
    {
        /// <summary>Prefix of the rig's hit sockets (SHARED_CONTRACTS §13: `Hit_<Part>_<A|B|C>`).</summary>
        public const string SocketPrefix = "Hit_";
        /// <summary>Morrowfang presents seven links across six parts; twelve leaves room for the wardens that follow.</summary>
        public const int MaxLinks = 12;
        /// <summary>Radius used when a part is not in the table. Deliberately small: a fat default invents contacts.</summary>
        public const float DefaultLinkRadiusMetres = 0.18f;

        [System.Serializable]
        public struct PartRule
        {
            [Tooltip("Part token between Hit_ and the final letter, e.g. \"Jaw\", \"Paw_L\", \"Chain\".")]
            public string part;
            [Tooltip("Capsule radius of the rendered limb, metres.")]
            public float radius;
            [Tooltip("Contact band the boss data assigns to the attacks this part carries.")]
            public ContactBand band;
        }

        /// <summary>
        /// Morrowfang's parts, with the radius and band its own attack data uses. Sources, per row:
        ///   Jaw       — Bell Jaw Snap / Rake-Bite bite volume, BiteRadiusMetres 0.38, ContactBand.Head.
        ///   Paw_L/R   — Foreclaw Rake, RakeRadiusMetres 0.42, ContactBand.Head.
        ///   Shoulder  — Shoulder Rush, RushRadiusMetres 0.50, ContactBand.Head.
        ///   Collar    — Collar Toll ground strike, CollarStrikeRadius (body 0.05 + 0.25), ContactBand.Shaft.
        ///   Chain     — Dragging Chain floor trail, ChainRadiusMetres 0.28, ContactBand.Shaft.
        /// </summary>
        private static readonly PartRule[] DefaultParts =
        {
            new PartRule { part = "Jaw", radius = 0.38f, band = ContactBand.Head },
            new PartRule { part = "Paw_L", radius = 0.42f, band = ContactBand.Head },
            new PartRule { part = "Paw_R", radius = 0.42f, band = ContactBand.Head },
            new PartRule { part = "Shoulder", radius = 0.50f, band = ContactBand.Head },
            new PartRule { part = "Collar", radius = 0.30f, band = ContactBand.Shaft },
            new PartRule { part = "Chain", radius = 0.28f, band = ContactBand.Shaft },
        };

        [SerializeField] private PresentationContext context;
        [SerializeField, Tooltip("The boss's rendered root; Hit_* sockets are searched below it.")]
        private Transform bossVisualRoot;
        [SerializeField, Tooltip("Gameplay camera the drawn-check also frustum-tests the boss bounds against. Optional.")]
        private Camera visibilityCamera;
        [SerializeField, Tooltip("Per-part radius and band. Empty = the published Morrowfang defaults.")]
        private PartRule[] parts = new PartRule[0];

        private static readonly Renderer[] NoRenderers = new Renderer[0];

        private readonly ContactLink[] _links = new ContactLink[MaxLinks];
        private readonly string[] _linkNames = new string[MaxLinks];
        private readonly ContactSample[] _contacts = new ContactSample[ContactSweep.MaxContactsPerFrame];
        private readonly Plane[] _frustum = new Plane[6];
        private readonly Transform[] _socketA = new Transform[MaxLinks];
        private readonly Transform[] _socketB = new Transform[MaxLinks];
        private readonly float[] _radius = new float[MaxLinks];
        private Renderer[] _renderers = NoRenderers;
        private IAttackTrackSource _subject;
        private string _subjectName = "boss";
        private int _linkCount;
        private int _socketCount;
        private bool _hasPrev;
        private bool _resolved;
        private bool _armed;
        private long _measuredTick = -1;
        private long _frames;
        private System.Action<BossSocketProbe> _onMeasured;

        // ---- last measurement (mirrors RenderSocketProbe so the writer treats both subjects identically)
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
        public bool AttackActive { get; private set; }
        public int ContactCount { get; private set; }
        public ContactSample Contact(int i) => _contacts[i];
        public int ContactsDropped { get; private set; }
        public int AttackLocalTick { get; private set; } = -1;
        public int ActiveWindowIndex { get; private set; } = -1;
        public bool InActiveWindow { get; private set; }
        public long ActiveWindowStartTick { get; private set; } = -1;
        public long ActiveWindowEndTick { get; private set; } = -1;
        public int DamagingBandMask { get; private set; }

        public bool VisibilityMeasured { get; private set; }
        public int RendererCount { get; private set; }
        public int RenderersEnabled { get; private set; }
        public int RenderersDrawn { get; private set; }
        public bool RendererDrawn { get; private set; }
        public bool RendererInGameplayFrustum { get; private set; }
        public string VisibilityCameraName => visibilityCamera != null ? visibilityCamera.name : "";

        /// <summary>Hit sockets resolved on the rendered rig. 0 = the rig carries none and this run cannot be evidence.</summary>
        public int SocketCount => _socketCount;
        public bool HasSockets => _linkCount > 0;
        public int LinkCount => _linkCount;
        public string LinkName(int i) => i >= 0 && i < _linkNames.Length ? (_linkNames[i] ?? "") : "";
        public ContactLink Link(int i) => _links[i];
        public long MeasuredTick => _measuredTick;
        public long Frames => _frames;
        public bool IsArmed => _armed;
        /// <summary>The subject's ledger name, written into every contact row so one document can carry both subjects.</summary>
        public string SubjectName => _subjectName;

        /// <summary>
        /// Binds the boss as the SWINGING SUBJECT. <paramref name="subject"/> is the boss's IAttackTrackSource
        /// (BossEncounter implements it), <paramref name="visualRoot"/> the rendered rig carrying the Hit_* sockets.
        /// The sweep target is taken from the context's PLAYER — never the context target, which IS this boss.
        /// </summary>
        public void Bind(PresentationContext ctx, IAttackTrackSource subject, Transform visualRoot, string subjectName)
        {
            context = ctx;
            _subject = subject;
            _subjectName = string.IsNullOrEmpty(subjectName) ? "boss" : subjectName;
            bossVisualRoot = visualRoot;
            _hasPrev = false;
            _resolved = false;
            Resolve();
        }

        public void BindCamera(Camera camera)
        {
            visibilityCamera = camera;
        }

        public void Arm(System.Action<BossSocketProbe> onMeasured)
        {
            _onMeasured = onMeasured;
            _armed = true;
            _hasPrev = false;
            Detected = false;
            _measuredTick = -1;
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

        /// <summary>Packs the last measurement for the analysis writer, tagged with this subject.</summary>
        public AnalysisWriter.RenderContact ToRenderContact()
        {
            ICombatant target = context != null ? context.Player : null;
            return new AnalysisWriter.RenderContact(HasSockets, _socketCount, Detected, Instance, AttackIdHash, Point, Band, Zone, Surface,
                LinkIndex, HurtboxIndex, SubSample, VisibilityMeasured, RendererDrawn, RendererCount, RenderersEnabled, RenderersDrawn, RendererInGameplayFrustum)
            {
                Subject = _subjectName,
                TargetId = target != null ? target.Id : CombatantId.None,
                Contacts = _contacts,
                ContactCount = ContactCount,
                ContactsDropped = ContactsDropped,
                AttackLocalTick = AttackLocalTick,
                ActiveWindowIndex = ActiveWindowIndex,
                InActiveWindow = InActiveWindow,
                ActiveWindowStartTick = ActiveWindowStartTick,
                ActiveWindowEndTick = ActiveWindowEndTick,
                DamagingBandMask = DamagingBandMask,
                LinkNames = _linkNames,
            };
        }

        /// <summary>
        /// Measures the current rendered frame. The subject is the boss; the TARGET is the player, because the
        /// question a boss-subject probe answers is "did the rendered jaw reach the person it damaged?".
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
            if (!_resolved) Resolve();
            ReadSockets();
            MeasureVisibility();
            if (!_hasPrev)
            {
                for (int i = 0; i < _linkCount; i++) _links[i].Prev = _links[i].Now;
                _hasPrev = _linkCount > 0;
            }
            if (_linkCount == 0 || context == null) { CarryPrev(); return; }

            AttackDefinition def = _subject != null ? _subject.ActiveDefinition : null;
            AttackActive = def != null;
            if (!AttackActive) { CarryPrev(); return; }
            // BossEncounter.cs:496 already gates ActiveDefinition on the machine's StepActive, so local tick 0 IS the
            // window's first tick. The facts are written anyway, because a reader must not have to know that.
            DescribeWindow(def, tick - _subject.ActiveAttackStartTick);

            ICombatant target = context.Player;
            if (target == null || target.IsDead) { CarryPrev(); return; }
            int dropped;
            ContactCount = ContactSweep.Sweep(_links, _linkCount, target, tick, alpha, _contacts, out dropped);
            ContactsDropped = dropped;
            int deepest = ContactSweep.Deepest(_contacts, ContactCount);
            if (deepest >= 0)
            {
                ContactSample sample = _contacts[deepest];
                Detected = true;
                Instance = _subject.ParentInstance;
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

        private void DescribeWindow(AttackDefinition def, long localTickLong)
        {
            int local = localTickLong > int.MaxValue ? int.MaxValue : (localTickLong < int.MinValue ? int.MinValue : (int)localTickLong);
            AttackLocalTick = local;
            DamagingBandMask = ContactSweep.DamagingBandMask(def);
            long attackStart = _measuredTick - local;
            for (int w = 0; w < def.ActiveWindowCount; w++)
            {
                int start = def.ActiveStartTick(w);
                int end = def.ActiveEndTick(w);
                if (local < start - RenderSocketProbe.WindowEdgeToleranceTicks || local > end + RenderSocketProbe.WindowEdgeToleranceTicks) continue;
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

        private void ReadSockets()
        {
            for (int i = 0; i < _linkCount; i++)
            {
                Transform a = _socketA[i];
                Transform b = _socketB[i];
                bool valid = a != null && b != null;
                _links[i].Valid = valid;
                if (valid) _links[i].Now = new Capsule(a.position, b.position, _radius[i] > 0f ? _radius[i] : DefaultLinkRadiusMetres);
            }
        }

        private void MeasureVisibility()
        {
            VisibilityMeasured = false;
            RendererCount = 0;
            RenderersEnabled = 0;
            RenderersDrawn = 0;
            RendererDrawn = false;
            RendererInGameplayFrustum = false;
            if (bossVisualRoot == null) return; // rig not located: UNKNOWN, never "drawn"
            VisibilityMeasured = true;
            Renderer[] renderers = _renderers;
            RendererCount = renderers.Length;
            bool hasCamera = visibilityCamera != null;
            if (hasCamera) GeometryUtility.CalculateFrustumPlanes(visibilityCamera, _frustum);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (!ContactSweep.CanDraw(r)) continue;
                RenderersEnabled++;
                if (hasCamera && GeometryUtility.TestPlanesAABB(_frustum, r.bounds)) RendererInGameplayFrustum = true;
                if (!r.isVisible) continue;
                RenderersDrawn++;
            }
            RendererDrawn = RenderersDrawn > 0;
        }

        /// <summary>
        /// Resolve-time only: finds every Hit_&lt;Part&gt;_&lt;letter&gt; transform under the rendered root and chains the
        /// consecutive letters of each part. A part with fewer than two sockets contributes no link and is not an
        /// error — the framework placeholder rigs carry none at all, which is the case the probe must report, not crash on.
        /// </summary>
        private void Resolve()
        {
            _resolved = true;
            _linkCount = 0;
            _socketCount = 0;
            _renderers = NoRenderers;
            for (int i = 0; i < MaxLinks; i++) { _socketA[i] = null; _socketB[i] = null; _linkNames[i] = null; }
            if (bossVisualRoot == null) return;
            _renderers = bossVisualRoot.GetComponentsInChildren<Renderer>(true);
            Transform[] all = bossVisualRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                string name = all[i].name;
                if (name == null || !name.StartsWith(SocketPrefix, System.StringComparison.Ordinal)) continue;
                _socketCount++;
                string part; char letter;
                if (!TrySplit(name, out part, out letter)) continue;
                // The link that ENDS at this socket: its partner is the socket one letter earlier.
                if (letter <= 'A') continue;
                Transform previous = Find(all, SocketPrefix + part + "_" + (char)(letter - 1));
                if (previous == null || _linkCount >= MaxLinks) continue;
                PartRule rule = RuleFor(part);
                ContactLink link = default;
                link.Band = rule.band;
                link.FromSocket = -1;
                link.ToSocket = -1;
                link.Valid = true;
                link.Now = new Capsule(previous.position, all[i].position, rule.radius);
                link.Prev = link.Now;
                _radius[_linkCount] = rule.radius > 0f ? rule.radius : DefaultLinkRadiusMetres;
                _socketA[_linkCount] = previous;
                _socketB[_linkCount] = all[i];
                _linkNames[_linkCount] = part + "_" + (char)(letter - 1) + (char)letter;
                _links[_linkCount] = link;
                _linkCount++;
            }
            _hasPrev = false;
        }

        private static Transform Find(Transform[] all, string name)
        {
            for (int i = 0; i < all.Length; i++) if (string.Equals(all[i].name, name, System.StringComparison.Ordinal)) return all[i];
            return null;
        }

        /// <summary>`Hit_Paw_L_B` → part "Paw_L", letter 'B'. False when the name does not end in a single letter.</summary>
        public static bool TrySplit(string socketName, out string part, out char letter)
        {
            part = null;
            letter = '\0';
            if (string.IsNullOrEmpty(socketName) || !socketName.StartsWith(SocketPrefix, System.StringComparison.Ordinal)) return false;
            int cut = socketName.LastIndexOf('_');
            if (cut <= SocketPrefix.Length - 1 || cut != socketName.Length - 2) return false;
            char c = socketName[socketName.Length - 1];
            if (c < 'A' || c > 'Z') return false;
            part = socketName.Substring(SocketPrefix.Length, cut - SocketPrefix.Length);
            letter = c;
            return part.Length > 0;
        }

        private PartRule RuleFor(string part)
        {
            PartRule[] table = parts != null && parts.Length > 0 ? parts : DefaultParts;
            for (int i = 0; i < table.Length; i++)
            {
                if (string.Equals(table[i].part, part, System.StringComparison.OrdinalIgnoreCase)) return table[i];
            }
            return new PartRule { part = part, radius = DefaultLinkRadiusMetres, band = ContactBand.Blade };
        }

        /// <summary>Generator / test wiring: overrides the part table before the first resolve.</summary>
        public void SetParts(PartRule[] rules)
        {
            parts = rules ?? new PartRule[0];
            _resolved = false;
        }

        /// <summary>Generator / test wiring: binds only the rendered root (no combat context needed).</summary>
        public void BindVisualRoot(Transform visualRoot)
        {
            bossVisualRoot = visualRoot;
            _resolved = false;
            _hasPrev = false;
            Resolve();
        }
    }
}
