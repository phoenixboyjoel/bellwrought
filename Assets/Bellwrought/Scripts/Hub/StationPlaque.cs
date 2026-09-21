// Bellwrought.Hub — the inscription on a station: name (Alegreya SC, D-015 display face), current state (Inter, body
// face) and, while the player stands in range, the prompt line. World-space TextMeshPro on the prop itself, not HUD:
// Scripts/UI belongs to another agent and the hub must be readable without one. §14.1 asks for "short inscriptions"
// rather than a dialogue system, which is exactly this.
// Text is rebuilt only when the station raises Changed or focus flips, plus a slow poll while focused (the effigy's
// swing counters move); it never rebuilds per frame.
using TMPro;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class StationPlaque : MonoBehaviour
    {
        /// <summary>Seconds between refreshes while the player stands at this station (the live counters move).</summary>
        public const float FocusedPollSeconds = 0.25f;

        /// <summary>
        /// The lectern angle the stone leans back at. It was already right: a face normal 55° above horizontal under a
        /// 52° camera pitch reads at dot 0.999. The defect was never the lean, it was the YAW — see <see cref="ApplyFacing"/>.
        /// </summary>
        public const float DefaultLeanDegrees = -55f;

        // ---- stone geometry. These live here rather than in the generator so the framing tests measure the plaque the
        // generator actually builds instead of a copy of its numbers that can drift.
        /// <summary>Where the stone stands between its prop and the spot the player stands, as a fraction of that gap.</summary>
        public const float GapFraction = 0.55f;
        public const float Width = 2.30f;
        public const float Height = 0.88f;
        /// <summary>Height of the post the stone is mounted on (reading height, not floating).</summary>
        public const float MountHeight = 0.62f;
        /// <summary>Em height of the title line in world metres (HubSceneGenerator's Text(..., 0.150f, ...)).</summary>
        public const float TitleEmMetres = 0.150f;

        /// <summary>
        /// Where a station's inscription stands, given the prop and the spot the player stands. Derived from the placement
        /// rather than from the world origin: the Silent Bell's prop IS the origin and "toward the centre" is degenerate
        /// there, which once put the Bell's slab straight through the Bell.
        /// </summary>
        public static Vector3 PositionFor(Vector3 prop, Vector3 reach, float minimumGap)
        {
            Vector3 gap = reach - prop;
            gap.y = 0f;
            float length = gap.magnitude;
            Vector3 outward = length > 1e-4f ? gap / length : Vector3.back;
            if (length < 1e-4f) length = 1.8f;
            float distance = Mathf.Max(length * GapFraction, minimumGap);
            return prop + outward * distance + Vector3.up * MountHeight;
        }

        /// <summary>The four corners of the stone's face for a given facing yaw — what a legibility measurement projects.</summary>
        public static void FaceCorners(Vector3 position, float facingYawDegrees, float leanDegrees, Vector3[] into)
        {
            Quaternion rot = Quaternion.Euler(leanDegrees, facingYawDegrees, 0f);
            into[0] = position + rot * new Vector3(-Width * 0.5f, -Height * 0.5f, 0f);
            into[1] = position + rot * new Vector3(Width * 0.5f, -Height * 0.5f, 0f);
            into[2] = position + rot * new Vector3(-Width * 0.5f, Height * 0.5f, 0f);
            into[3] = position + rot * new Vector3(Width * 0.5f, Height * 0.5f, 0f);
        }
        /// <summary>Degrees of camera yaw the plaque tolerates before it turns. Keeps a hand on the stick from nudging 16 slabs every frame.</summary>
        public const float FacingDeadZoneDegrees = 0.75f;
        /// <summary>How fast the stone swivels on its post, degrees per second.</summary>
        public const float FacingDegreesPerSecond = 220f;

        /// <summary>
        /// Editor and capture tools render through a camera that is not <c>Camera.main</c>; point this at it so the
        /// inscriptions face the shot. Null at runtime, where <c>Camera.main</c> is the rig's MainCamera.
        /// </summary>
        public static Transform FacingCameraOverride;

        [SerializeField] private HubStation station;
        [SerializeField] private TextMeshPro titleText;
        [SerializeField] private TextMeshPro statusText;
        [SerializeField] private TextMeshPro promptText;
        [SerializeField, Tooltip("Enabled while the player is in range (the focus glow).")]
        private GameObject focusObject;
        [SerializeField, Tooltip("Lectern lean about X, degrees. The yaw is driven by the camera; this is not.")]
        private float leanDegrees = DefaultLeanDegrees;
        [SerializeField, Tooltip("Turn the stone on its post to face the camera. Off leaves the authored inward yaw.")]
        private bool faceCamera = true;
        [SerializeField, Tooltip("The rendering camera this stone turns to. Wired by the generator; falls back to Camera.main.")]
        private Transform facingCamera;

        private bool _focused;
        private float _nextPoll;
        private bool _subscribed;
        private float _facingYaw = float.NaN;

        private static UnityEngine.Camera _cachedCamera;
        private static int _cameraFrame = -1;

        public HubStation Station => station;
        public bool IsFocused => _focused;
        /// <summary>The yaw the stone currently presents, degrees. NaN until the first facing pass.</summary>
        public float FacingYawDegrees => _facingYaw;
        public float LeanDegrees => leanDegrees;

        public void Configure(HubStation owner, TextMeshPro title, TextMeshPro status, TextMeshPro prompt, GameObject focus)
        {
            Configure(owner, title, status, prompt, focus, DefaultLeanDegrees, true);
        }

        /// <summary>The rendering camera this stone turns to. Serialized by the generator so the plaque never depends on
        /// <c>Camera.main</c> picking the right one when scenes are loaded additively.</summary>
        public void SetFacingCamera(Transform camera)
        {
            facingCamera = camera;
        }

        public void Configure(HubStation owner, TextMeshPro title, TextMeshPro status, TextMeshPro prompt, GameObject focus, float lean, bool billboard)
        {
            station = owner;
            titleText = title;
            statusText = status;
            promptText = prompt;
            focusObject = focus;
            leanDegrees = lean;
            faceCamera = billboard;
        }

        private void OnEnable()
        {
            if (station != null && !_subscribed) { station.Changed += Redraw; _subscribed = true; }
            Redraw();
        }

        private void OnDisable()
        {
            if (station != null && _subscribed) { station.Changed -= Redraw; _subscribed = false; }
        }

        private void Update()
        {
            UpdateFacing(Time.deltaTime);
            // Presentation only: a wall-clock poll here is not gameplay time (SHARED_CONTRACTS §2 forbids Time.* for
            // combat, camera impulse, hit-stop and UI *timers*, not for a text refresh cadence).
            if (!_focused) return;
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + FocusedPollSeconds;
            Redraw();
        }

        // ---------------------------------------------------------------- facing (Wave D / D-3)

        /// <summary>
        /// Turns the stone on its post so its face meets the camera.
        /// <para>
        /// The shipped plaques were yawed INWARD — every station's stone faced the cloister centre — while the camera sits
        /// at one fixed azimuth. On the far arc that reads face-on; on the near south-west arc it is nearly edge-on, and the
        /// 0.15 m title collapses from 14.6 rendered pixels at the Echo Ledger to 1.9 at the Return Plinth and 2.0 at the
        /// 270° Warden Door. Thirteen per cent of the far-arc height is not "small", it is a blank slab, which is what
        /// "signs are out of view oddly" looks like from inside the cloister.
        /// </para>
        /// <para>
        /// Yawing the stone to the camera puts every inscription between 14.8 and 15.7 px, measured, at every station — and
        /// keeps them there through the free hub orbit, which a static re-lean could not. The lean is untouched: it was
        /// already correct for the authored pitch.
        /// </para>
        /// </summary>
        public void UpdateFacing(float deltaSeconds)
        {
            if (!faceCamera) return;
            float yaw;
            if (!TryCameraYaw(facingCamera, out yaw)) return;
            ApplyFacing(yaw, deltaSeconds);
        }

        /// <summary>
        /// Points the stone at a camera whose floor-projected forward has the given yaw. <paramref name="deltaSeconds"/>
        /// ≤ 0 snaps (edit-mode renders, the first frame, tests); anything larger turns at
        /// <see cref="FacingDegreesPerSecond"/>.
        /// </summary>
        public void ApplyFacing(float cameraPlanarYawDegrees, float deltaSeconds)
        {
            float target = cameraPlanarYawDegrees + 180f; // the stone's +Z (its face) points back down the view direction
            if (float.IsNaN(_facingYaw) || deltaSeconds <= 0f)
            {
                _facingYaw = target;
            }
            else
            {
                float delta = Mathf.DeltaAngle(_facingYaw, target);
                if (Mathf.Abs(delta) < FacingDeadZoneDegrees) return;
                _facingYaw = Mathf.MoveTowardsAngle(_facingYaw, target, FacingDegreesPerSecond * deltaSeconds);
            }
            transform.rotation = Quaternion.Euler(leanDegrees, _facingYaw, 0f);
        }

        /// <summary>
        /// Resolves the rendering camera: the editor/capture override, then the serialized rig camera, then
        /// <c>Camera.main</c> (resolved at most once per frame for every plaque in the cloister).
        /// </summary>
        private static bool TryCameraYaw(Transform wired, out float yawDegrees)
        {
            yawDegrees = 0f;
            Transform t = FacingCameraOverride;
            if (t == null) t = wired;
            if (t == null)
            {
                int frame = Time.frameCount;
                if (_cameraFrame != frame || _cachedCamera == null)
                {
                    _cachedCamera = UnityEngine.Camera.main;
                    _cameraFrame = frame;
                }
                if (_cachedCamera == null) return false;
                t = _cachedCamera.transform;
            }
            Vector3 f = t.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-8f) return false;
            yawDegrees = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return true;
        }

        public void SetFocused(bool focused)
        {
            if (_focused == focused) return;
            _focused = focused;
            if (focusObject != null && focusObject.activeSelf != focused) focusObject.SetActive(focused);
            _nextPoll = 0f;
            Redraw();
        }

        public void Redraw()
        {
            if (station == null) return;
            Set(titleText, station.Title);
            Set(statusText, station.StatusLine);
            if (promptText != null)
            {
                string prompt = _focused ? station.PromptLine : "";
                bool show = prompt.Length > 0;
                if (promptText.gameObject.activeSelf != show) promptText.gameObject.SetActive(show);
                Set(promptText, prompt);
            }
        }

        /// <summary>
        /// ForceMeshUpdate, not just `.text`: TMP normally rebuilds its mesh in its own late update, which never runs in
        /// edit mode. Without this the inscriptions are blank in any editor render (the preview capture found exactly
        /// that), and a scene opened in the editor looks like a cloister of unlabelled slabs. Redraw runs on change and
        /// at 4 Hz on the one focused plaque, so the immediate rebuild is not a per-frame cost.
        /// </summary>
        private static void Set(TextMeshPro text, string value)
        {
            if (text == null || text.text == value) return;
            text.text = value;
            text.ForceMeshUpdate();
        }
    }
}
