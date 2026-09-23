// Bellwrought.Presentation — the thing that actually puts the toll on the floor (Wave J, lane J2).
//
// THE DEFECT THIS EXISTS FOR. `floorcue.broken_ring` is authored on every undeflectable Morrowfang step, required by
// A4 §9, enforced by `BranchDefinition.Validate`, and exported into `morrowfang-attacks.json`'s `vfx` list. What it
// bought the player was a 0.03 m hairline circle 0.8 -> 1.6 m across, under a 2.2 m hound, fading to nothing over
// 0.6 s. The attack it was warning about — a 0.50 m band crossing 7.15 m of stone at 9 m/s — had NO renderer at all.
// Joel's report is the exact consequence: "there is no way to tell, and i get hit several times".
//
// WHAT IS DRAWN, AND THE RULE THAT SEPARATES THE TWO.
//   TELL MARK — gathers IN to the strike point over the authored 0.62 s tell, brightening, and is still on the stone
//   at full brightness when the collar lands. Broken (a gap, the shared undeflectable language). It marks WHERE THE
//   COLLAR WILL LAND. It does not mark where the ring will reach, it does not grow toward the player, and it does not
//   predict: THE_DANCE_SPEC §6 and RESEARCH_atmosphere §11 both forbid the cue that plays the attack in advance.
//   HAZARD BAND — the ring / the shards themselves, drawn at their live radius, every frame they are alive. This is
//   not an affordance; it is the attack's body. §16.5 authors it ("A bright physical pressure ring expands across the
//   floor") and §15.4 forbids the alternative (damage arriving outside visible contact).
//
// The tell CONTRACTS and the hazard EXPANDS, on purpose. If both grew, the warning and the wall would speak the same
// language and the player would have to read speed to tell them apart. Contraction is also the honest verb for what
// the animation is doing: "the collar is drawn back and struck against the ground" (§16.5 tell prose).
//
// BUDGET. Zero particle systems, so D-016's cap of three persistent emitters per arena is untouched and the arena's
// count stays at zero. Two `MeshRenderer`s, two dynamic meshes, at most six live marks. The worst authored case is
// Broken Toll: tell + ring + shards + ring = four.
//
// TIME. Unity time, like `VfxPoolService`: cues keep moving through hit-stop (SHARED_CONTRACTS §2) and stop on pause.
// This matters more here than anywhere else — a ring that froze with the hit-stop of the hit it is about to land
// would arrive at a different place on screen than the volume that hurts.
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Presentation
{
    public enum FloorCueMarkKind : byte { Tell = 0, Hazard = 1 }

    [DisallowMultipleComponent]
    public sealed class FloorCueSurface : MonoBehaviour, IFloorCueSink
    {
        /// <summary>Worst authored case is four (Broken Toll: tell, ring, shards, ring). Six is slack, and it is a hard cap.</summary>
        public const int MaxMarks = 6;
        /// <summary>A tell mark whose strike never arrived (cancelled branch, dropped event) dies on its own rather than latching on.</summary>
        public const float TellHoldSeconds = 0.6f;
        /// <summary>High-contrast floor cues (`AccessibilitySettings.highContrastFloorCues`) widen the band by this much.</summary>
        public const float HighContrastThicknessScale = 1.6f;

        private struct Mark
        {
            public bool Alive;
            public FloorCueMarkKind Kind;
            public FloorCueRow Row;
            public Vector3 Centre;
            public float YawDegrees;
            public float Elapsed;
            public float Lifetime;
            public int Sequence;
        }

        [SerializeField] private AccessibilityService accessibility;
        [SerializeField] private Material ringMaterial;
        [SerializeField] private Material shardMaterial;

        private readonly Mark[] _marks = new Mark[MaxMarks];
        private readonly List<Vector3> _verts = new List<Vector3>(2048);
        private readonly List<Color> _colors = new List<Color>(2048);
        private readonly List<int> _tris = new List<int>(4096);

        private MeshRenderer _ringRenderer;
        private MeshRenderer _shardRenderer;
        private Mesh _ringMesh;
        private Mesh _shardMesh;
        private int _sequence;
        private bool _built;

        /// <summary>Marks currently drawing. Zero is the correct reading when nothing is attacking.</summary>
        public int LiveMarkCount
        {
            get { int n = 0; for (int i = 0; i < _marks.Length; i++) if (_marks[i].Alive) n++; return n; }
        }

        /// <summary>Triangles in the ring mesh after the last <see cref="Rebuild"/>. The only honest proof that something is drawn.</summary>
        public int RingTriangleCount { get; private set; }
        /// <summary>Triangles in the shard mesh after the last <see cref="Rebuild"/>.</summary>
        public int ShardTriangleCount { get; private set; }
        /// <summary>Marks refused because <see cref="MaxMarks"/> was full. A non-zero value is a finding, not a fallback.</summary>
        public int Refusals { get; private set; }
        public bool HasTell { get { for (int i = 0; i < _marks.Length; i++) if (_marks[i].Alive && _marks[i].Kind == FloorCueMarkKind.Tell) return true; return false; } }

        private void Awake()
        {
            EnsureBuilt();
        }

        private void OnDestroy()
        {
            if (_ringMesh != null) DestroyMesh(_ringMesh);
            if (_shardMesh != null) DestroyMesh(_shardMesh);
            _ringMesh = null;
            _shardMesh = null;
        }

        private static void DestroyMesh(Mesh m)
        {
            if (Application.isPlaying) Destroy(m); else DestroyImmediate(m);
        }

        /// <summary>Creates the two renderers and their dynamic meshes. Idempotent; safe from Awake and from a binder.</summary>
        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            _ringMesh = NewMesh("FloorCueRingMesh");
            _shardMesh = NewMesh("FloorCueShardMesh");
            _ringRenderer = NewRenderer("Rings", _ringMesh, ringMaterial);
            _shardRenderer = NewRenderer("Shards", _shardMesh, shardMaterial);
            NeutraliseTransform();
            SetVisible(false, false);
        }

        /// <summary>
        /// The meshes are built in WORLD metres — a ring is centred on the strike point, not on this component — so
        /// the renderers must sit at the identity or every vertex is transformed twice. The shipped host
        /// (`Presentation`, a scene root at the origin with unit scale) already satisfies this; doing it explicitly
        /// means a future re-parent under a moved or scaled object cannot silently shift the hitbox's own drawing off
        /// the hitbox.
        /// </summary>
        private void NeutraliseTransform()
        {
            if (_ringRenderer == null) return;
            Transform parent = transform;
            Vector3 scale = parent.lossyScale;
            Vector3 inverse = new Vector3(
                Mathf.Abs(scale.x) < 1e-5f ? 1f : 1f / scale.x,
                Mathf.Abs(scale.y) < 1e-5f ? 1f : 1f / scale.y,
                Mathf.Abs(scale.z) < 1e-5f ? 1f : 1f / scale.z);
            Neutralise(_ringRenderer.transform, inverse);
            Neutralise(_shardRenderer.transform, inverse);
        }

        private static void Neutralise(Transform t, Vector3 inverseParentScale)
        {
            if (t == null) return;
            if (t.position != Vector3.zero || t.rotation != Quaternion.identity) t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (t.localScale != inverseParentScale) t.localScale = inverseParentScale;
        }

        private static Mesh NewMesh(string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.MarkDynamic();
            return m;
        }

        private MeshRenderer NewRenderer(string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.allowOcclusionWhenDynamic = false;
            if (material != null) r.sharedMaterial = material;
            return r;
        }

        /// <summary>Wiring seam: the binder hands over the shared additive VFX material and the accessibility profile.</summary>
        public void Bind(Material ring, Material shard, AccessibilityService service)
        {
            EnsureBuilt();
            if (ring != null) { ringMaterial = ring; if (_ringRenderer != null) _ringRenderer.sharedMaterial = ring; }
            if (shard != null) { shardMaterial = shard; if (_shardRenderer != null) _shardRenderer.sharedMaterial = shard; }
            if (service != null) accessibility = service;
        }

        // ---------------------------------------------------------------- IFloorCueSink

        public void BeginTell(in FloorCueRow row, Vector3 centre, float yawDegrees)
        {
            EndTell();
            Begin(FloorCueMarkKind.Tell, in row, centre, yawDegrees, row.tellSeconds + TellHoldSeconds);
        }

        public void BeginHazard(in FloorCueRow row, Vector3 centre, float yawDegrees)
        {
            float life = row.HazardSeconds + FloorCueGeometry.HazardFadeSeconds;
            if (life <= 0f) return;
            Begin(FloorCueMarkKind.Hazard, in row, centre, yawDegrees, life);
        }

        public void EndTell()
        {
            for (int i = 0; i < _marks.Length; i++) if (_marks[i].Alive && _marks[i].Kind == FloorCueMarkKind.Tell) _marks[i].Alive = false;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _marks.Length; i++) _marks[i].Alive = false;
            Rebuild();
        }

        private void Begin(FloorCueMarkKind kind, in FloorCueRow row, Vector3 centre, float yawDegrees, float lifetime)
        {
            if (row.shape == FloorCueShape.None || lifetime <= 0f) return;
            EnsureBuilt();
            int slot = -1;
            for (int i = 0; i < _marks.Length; i++) if (!_marks[i].Alive) { slot = i; break; }
            if (slot < 0)
            {
                // Full. Replace the OLDEST mark rather than dropping the newest: the thing about to hit the player
                // matters more than the thing that has already crossed them.
                int oldest = 0;
                for (int i = 1; i < _marks.Length; i++) if (_marks[i].Sequence < _marks[oldest].Sequence) oldest = i;
                slot = oldest;
                Refusals++;
            }
            _marks[slot] = new Mark
            {
                Alive = true,
                Kind = kind,
                Row = row,
                Centre = centre,
                YawDegrees = yawDegrees,
                Elapsed = 0f,
                Lifetime = lifetime,
                Sequence = ++_sequence,
            };
        }

        // ---------------------------------------------------------------- stepping and drawing

        private void Update()
        {
            Step(Time.deltaTime);
            Rebuild();
        }

        /// <summary>Advances every live mark. Public so EditMode tests can drive it without a frame.</summary>
        public void Step(float deltaSeconds)
        {
            if (deltaSeconds < 0f) deltaSeconds = 0f;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (!_marks[i].Alive) continue;
                _marks[i].Elapsed += deltaSeconds;
                if (_marks[i].Elapsed >= _marks[i].Lifetime) _marks[i].Alive = false;
            }
        }

        /// <summary>Rebuilds both meshes from the live marks. Public so EditMode tests can assert on triangle counts.</summary>
        public void Rebuild()
        {
            EnsureBuilt();
            NeutraliseTransform();
            AccessibilitySettings s = accessibility != null ? accessibility.Current : null;
            bool highContrast = s != null && s.highContrastFloorCues;
            float thicknessScale = highContrast ? HighContrastThicknessScale : 1f;

            RingTriangleCount = BuildRings(thicknessScale);
            Upload(_ringMesh);
            ShardTriangleCount = BuildShards(thicknessScale);
            Upload(_shardMesh);
            SetVisible(RingTriangleCount > 0, ShardTriangleCount > 0);
        }

        private int BuildRings(float thicknessScale)
        {
            Begin();
            int tris = 0;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (!_marks[i].Alive) continue;
                Mark m = _marks[i];
                if (m.Row.shape != FloorCueShape.ExpandingRing) continue;
                float thickness = m.Row.artThicknessMetres * thicknessScale;
                if (m.Kind == FloorCueMarkKind.Tell)
                {
                    tris += FloorCueGeometry.AppendRingBand(_verts, _colors, _tris, m.Centre,
                        FloorCueGeometry.TellRadiusAt(in m.Row, m.Elapsed),
                        thickness * FloorCueGeometry.TellThicknessScale,
                        m.Row.heightMetres,
                        FloorCueGeometry.TellGapFraction,
                        FloorCuePalette.CueCore,
                        FloorCueGeometry.TellAlphaAt(in m.Row, m.Elapsed));
                }
                else
                {
                    tris += FloorCueGeometry.AppendRingBand(_verts, _colors, _tris, m.Centre,
                        FloorCueGeometry.RingRadiusAt(in m.Row, m.Elapsed),
                        thickness,
                        m.Row.heightMetres,
                        0f,                                    // the hitbox is closed, so the band that draws it is closed
                        FloorCuePalette.CueCore,
                        FloorCueGeometry.HazardAlphaAt(in m.Row, m.Elapsed));
                }
            }
            return tris;
        }

        private int BuildShards(float thicknessScale)
        {
            Begin();
            int tris = 0;
            for (int i = 0; i < _marks.Length; i++)
            {
                if (!_marks[i].Alive) continue;
                Mark m = _marks[i];
                if (m.Row.shape != FloorCueShape.ShardLanes) continue;
                float alpha = FloorCueGeometry.HazardAlphaAt(in m.Row, m.Elapsed);
                float half = m.Row.shardArtRadiusMetres * thicknessScale;
                for (int lane = 0; lane < m.Row.lanes; lane++)
                {
                    float yaw = FloorCueGeometry.LaneYawDegrees(in m.Row, lane, m.YawDegrees);
                    for (int j = 0; j < m.Row.perLane; j++)
                    {
                        float radius;
                        if (!FloorCueGeometry.TryShardRadius(in m.Row, j, m.Elapsed, out radius)) continue;
                        tris += FloorCueGeometry.AppendShard(_verts, _colors, _tris, m.Centre, yaw, radius, half,
                            m.Row.heightMetres, FloorCuePalette.Brass, alpha);
                    }
                }
            }
            return tris;
        }

        private void Begin()
        {
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();
        }

        private void Upload(Mesh mesh)
        {
            if (mesh == null) return;
            mesh.Clear();
            if (_tris.Count == 0) return;
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0, true);
        }

        private void SetVisible(bool rings, bool shards)
        {
            if (_ringRenderer != null) _ringRenderer.enabled = rings;
            if (_shardRenderer != null) _shardRenderer.enabled = shards;
        }

        // ---------------------------------------------------------------- material

        private static Material _fallback;

        /// <summary>
        /// The shared additive VFX line material, borrowed from the `vfx_TelegraphBrokenRing` prefab the content
        /// generator already builds — so the floor cue is the same additive, unlit, vertex-coloured surface as every
        /// other cue in the game and no new asset, and no generator change, is needed to make it draw.
        /// Falls back to a created material rather than to nothing: a null material renders magenta, which is at
        /// least visible, but an absent one is the defect this whole lane exists to remove.
        /// </summary>
        public static Material ResolveCueMaterial(VfxLibrary library)
        {
            if (library != null)
            {
                VfxLibraryEntry entry;
                if (library.TryGet(VfxKind.TelegraphBrokenRing, out entry) && entry.prefab != null)
                {
                    LineRenderer line = entry.prefab.GetComponentInChildren<LineRenderer>(true);
                    if (line != null && line.sharedMaterial != null) return line.sharedMaterial;
                }
            }
            if (_fallback != null) return _fallback;
            // LOUD, because a silent fallback is the exact failure shape this lane exists to remove: if the generated
            // cue prefab is missing, the floor cue is still drawn but it is no longer the same surface as every other
            // cue in the game, and somebody should know.
            Bellwrought.Core.DevLog.Warn("FloorCue",
                "no line material on vfx_TelegraphBrokenRing; falling back to a created additive material. Run regenerate_unity_content.ps1.");
            // Particles/Unlit first: it is the shader VfxPrefabGenerator uses and the one that multiplies the vertex
            // colour the geometry pre-multiplies alpha into. Sprites/Default is the next that honours vertex colour.
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;
            Material m = new Material(shader);
            m.name = "FloorCueAdditive(fallback)";
            m.hideFlags = HideFlags.DontSave;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            _fallback = m;
            return m;
        }
    }
}
