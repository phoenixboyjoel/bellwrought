// Bellwrought.Capture — draws hurtboxes (cyan), active hitboxes (red), the last contact marker and the root trajectories
// onto the "hitbox" and "root" review cameras only (A6 §2.5). Reads ICombatant.GetHurtbox and the EventLedger; never
// touches the gameplay camera unless Diagnostics asks for it (Frame Lab).
using System.Collections.Generic;
using Bellwrought.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bellwrought.Capture
{
    using Camera = UnityEngine.Camera;
    [DisallowMultipleComponent]
    public sealed class CaptureHitShapeOverlay : MonoBehaviour
    {
        public const int TrajectorySamples = 300;
        public static readonly Color HurtboxColor = new Color(0.25f, 0.85f, 0.95f, 0.9f);
        public static readonly Color HitboxColor = new Color(0.95f, 0.25f, 0.20f, 0.95f);
        /// <summary>Previous-tick pose of a swept shape (and the fallback colour for an unmeasured activation pose).</summary>
        public static readonly Color HitboxPrevColor = new Color(0.60f, 0.16f, 0.13f, 0.75f);
        /// <summary>The hull edges joining the previous pose to the current one.</summary>
        public static readonly Color HitboxSweepColor = new Color(0.95f, 0.45f, 0.25f, 0.85f);
        public static readonly Color ContactColor = new Color(1f, 0.95f, 0.6f, 1f);
        public static readonly Color PlayerPathColor = new Color(0.85f, 0.80f, 0.70f, 0.9f);
        public static readonly Color TargetPathColor = new Color(0.78f, 0.62f, 0.30f, 0.9f);
        public static readonly Color TrackingColor = new Color(0.9f, 0.5f, 0.9f, 0.9f);

        [SerializeField] private PresentationContext context;

        private readonly GizmoLines _lines = new GizmoLines();
        private readonly HashSet<Camera> _cameras = new HashSet<Camera>();
        private readonly List<Vector3> _playerPath = new List<Vector3>(TrajectorySamples);
        private readonly List<Vector3> _targetPath = new List<Vector3>(TrajectorySamples);
        private EventLedger _ledger;
        private Vector3 _lastContact;
        private long _lastContactTick = -1000;
        private bool _hooked;
        private bool _showShapes = true;
        private bool _showPaths = true;
        private bool _showTracking = true;

        public bool ShowShapes { get { return _showShapes; } set { _showShapes = value; } }
        public bool ShowPaths { get { return _showPaths; } set { _showPaths = value; } }
        public bool ShowTracking { get { return _showTracking; } set { _showTracking = value; } }
        public int LineCount => _lines.Count;

        public void Attach(EventLedger ledger)
        {
            _ledger = ledger;
        }

        public void AddCamera(Camera cam)
        {
            if (cam != null) _cameras.Add(cam);
        }

        public void RemoveCamera(Camera cam)
        {
            if (cam != null) _cameras.Remove(cam);
        }

        private void OnEnable()
        {
            if (!_hooked) { RenderPipelineManager.endCameraRendering += OnEndCamera; _hooked = true; }
        }

        private void OnDisable()
        {
            if (_hooked) { RenderPipelineManager.endCameraRendering -= OnEndCamera; _hooked = false; }
            _lines.Dispose();
        }

        /// <summary>Samples trajectories once per tick (the runner calls it from OnTick).</summary>
        public void SampleTick(long tick)
        {
            ICombatant p = context != null ? context.Player : null;
            ICombatant t = context != null ? context.Target : null;
            if (p != null) Push(_playerPath, p.SimPosition + Vector3.up * 0.05f);
            if (t != null) Push(_targetPath, t.SimPosition + Vector3.up * 0.05f);
            if (_ledger != null && _ledger.Contacts.Count > 0)
            {
                _lastContact = _ledger.Contacts[0].Point;
                _lastContactTick = tick;
            }
        }

        private static void Push(List<Vector3> path, Vector3 p)
        {
            if (path.Count >= TrajectorySamples) path.RemoveAt(0);
            path.Add(p);
        }

        /// <summary>Rebuilds the line batch for the current frame (call from LateUpdate or before rendering).</summary>
        public void Rebuild(long tick, float subTick)
        {
            _lines.Clear();
            if (context == null) return;
            if (_showShapes)
            {
                DrawHurtboxes(context.Player, tick, subTick);
                DrawHurtboxes(context.Target, tick, subTick);
                if (_ledger != null) DrawActiveShapes(tick);
                if (tick - _lastContactTick <= 30) _lines.Cross(_lastContact, 0.15f, ContactColor);
            }
            if (_showPaths)
            {
                _lines.Polyline(_playerPath, PlayerPathColor);
                _lines.Polyline(_targetPath, TargetPathColor);
            }
            if (_showTracking)
            {
                ICombatant t = context.Target;
                ICombatant p = context.Player;
                if (t != null && p != null)
                {
                    Vector3 c = t.SimPosition + Vector3.up * 0.1f;
                    Vector3 to = p.SimPosition - t.SimPosition;
                    to.y = 0f;
                    float toDeg = to.sqrMagnitude > 1e-4f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : t.FacingYawDegrees;
                    _lines.Arc(c, t.FacingYawDegrees, toDeg, 1.5f, TrackingColor, 8);
                }
            }
        }

        /// <summary>
        /// Draws the swept capsule for the current tick: the previous pose in a dimmer red, the current pose in full red, and
        /// the four hull edges between them, so the frame shows the volume the detector tested rather than the pose the window
        /// opened with (fix wave 2, critic defect 3b). Falls back to the activation pose, drawn in the dim colour and marked by
        /// having no sweep edges, when nothing sampled this tick.
        /// </summary>
        private void DrawActiveShapes(long tick)
        {
            if (_ledger.SweptTick == tick && _ledger.SweptHitboxes.Count > 0)
            {
                for (int i = 0; i < _ledger.SweptHitboxes.Count; i++)
                {
                    EventLedger.ActiveHitbox hb = _ledger.SweptHitboxes[i];
                    _lines.Capsule(hb.Previous, HitboxPrevColor);
                    _lines.Capsule(hb.Shape, HitboxColor);
                    _lines.Add(hb.Previous.A, hb.Shape.A, HitboxSweepColor);
                    _lines.Add(hb.Previous.B, hb.Shape.B, HitboxSweepColor);
                }
                return;
            }
            for (int i = 0; i < _ledger.ActiveHitboxes.Count; i++) _lines.Capsule(_ledger.ActiveHitboxes[i].Shape, HitboxPrevColor);
        }

        private void DrawHurtboxes(ICombatant c, long tick, float subTick)
        {
            if (c == null) return;
            int n = c.HurtboxCount;
            for (int i = 0; i < n; i++)
            {
                Capsule cap; HurtZone zone; SurfaceFamily surface;
                c.GetHurtbox(i, tick, subTick, out cap, out zone, out surface);
                if (cap.Radius <= 0f) continue;
                _lines.Capsule(cap, HurtboxColor);
            }
        }

        private void LateUpdate()
        {
            if (_cameras.Count == 0 || context == null || context.Clock == null) return;
            Rebuild(context.Clock.Tick, context.HasDriver ? context.Driver.InterpolationAlpha : 0f);
        }

        private void OnEndCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (!_cameras.Contains(cam)) return;
            _lines.Render();
        }

        public void Bind(PresentationContext ctx)
        {
            context = ctx;
        }
    }
}
