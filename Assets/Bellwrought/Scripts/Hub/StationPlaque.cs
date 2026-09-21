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
        /// The lectern angle the stone leans back at.
        /// <para>
        /// RE-DERIVED for D-024a. The old −55° came with its own justification - "a face normal 55° above horizontal
        /// under a 52° camera pitch reads at dot 0.999" - and that premise is retired with the camera. At 55° the
        /// stone is nearly horizontal and faces the sky; in E1's `cloister_03_centre_rest.png` the plaques read as
        /// blank white tables, which is what a lectern looks like from a 2.49 m eye.
        /// </para>
        /// <para>
        /// The new number is the angle the sight line actually arrives at, measured at all three plaque geometries the
        /// cloister builds. Camera eye 2.49 m (hub rest pose), plaque face centre at <see cref="MountHeight"/> =
        /// 0.62 m, so a 1.87 m drop; horizontal camera-to-plaque distance is the 4.44 m camera arm plus the plaque's
        /// own offset from the reach point. Inner station: 4.98 m → 20.6°. Warden Door: 5.25 m → 19.6°. The Silent
        /// Bell: 4.99 m → 20.6°. All three land within a degree of each other, so one authored value serves: 20°, and
        /// it is also simply what a real lectern leans at.
        /// </para>
        /// </summary>
        public const float DefaultLeanDegrees = -20f;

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
        /// <summary>Degrees of yaw the plaque tolerates before it turns. Keeps a hand on the stick from nudging a slab every frame.</summary>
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
        [SerializeField, Tooltip("Turn the stone on its post to face the camera WHILE THE PLAYER IS AT IT. Off leaves the authored yaw.")]
        private bool faceCamera = true;
        [SerializeField, Tooltip("The yaw the stone rests at when nobody is reading it: its placement's own inward facing.")]
        private float authoredYawDegrees;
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
        /// <summary>The yaw the stone rests at when it is not the focused station.</summary>
        public float AuthoredYawDegrees => authoredYawDegrees;

        public void Configure(HubStation owner, TextMeshPro title, TextMeshPro status, TextMeshPro prompt, GameObject focus)
        {
            Configure(owner, title, status, prompt, focus, DefaultLeanDegrees, true, 0f);
        }

        /// <summary>The yaw this stone rests at when it is not being read. Authored by the generator from the placement.</summary>
        public void SetAuthoredYaw(float yawDegrees)
        {
            authoredYawDegrees = yawDegrees;
            if (float.IsNaN(_facingYaw)) { _facingYaw = yawDegrees; transform.rotation = Quaternion.Euler(leanDegrees, _facingYaw, 0f); }
        }

        /// <summary>The rendering camera this stone turns to. Serialized by the generator so the plaque never depends on
        /// <c>Camera.main</c> picking the right one when scenes are loaded additively.</summary>
        public void SetFacingCamera(Transform camera)
        {
            facingCamera = camera;
        }

        public void Configure(HubStation owner, TextMeshPro title, TextMeshPro status, TextMeshPro prompt, GameObject focus, float lean, bool billboard, float authoredYaw)
        {
            station = owner;
            titleText = title;
            statusText = status;
            promptText = prompt;
            focusObject = focus;
            leanDegrees = lean;
            faceCamera = billboard;
            authoredYawDegrees = authoredYaw;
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
        /// Turns the stone on its post: to the camera while the player is standing at this station, and back to its
        /// authored yaw otherwise.
        /// <para>
        /// WHY IT IS NOW FOCUS-ONLY (D-024a). Wave D made every plaque billboard because the camera sat at one fixed
        /// azimuth: the stones were yawed inward at the cloister centre, so the near south-west arc went nearly
        /// edge-on and the 0.15 m title fell from 14.6 rendered pixels at the Echo Ledger to 1.9 at the Return Plinth.
        /// That fix was correct for a camera the player could not turn. Under a free 360° orbit it becomes a
        /// different artefact: a fast orbit visibly drags all sixteen slabs around with it, and the cloister looks
        /// like it is watching you.
        /// </para>
        /// <para>
        /// The reason the far-arc problem is gone is the pose, not this code. At 4.5 m the player stands IN FRONT OF
        /// the stone they are reading and the camera is behind the player, so the focused plaque is face-on by
        /// construction; the other fifteen are 6-25 m away and are scenery, whose job is to read as carved stone
        /// rather than as legible text. So the stone that turns is the one being read, and it is the only one.
        /// </para>
        /// </summary>
        public void UpdateFacing(float deltaSeconds)
        {
            if (!faceCamera) { TurnToward(authoredYawDegrees, deltaSeconds); return; }
            float yaw;
            // The stone's +Z (its face) points back down the view direction.
            if (_focused && TryCameraYaw(facingCamera, out yaw)) TurnToward(yaw + 180f, deltaSeconds);
            else TurnToward(authoredYawDegrees, deltaSeconds);
        }

        /// <summary>
        /// Points the stone at a camera whose floor-projected forward has the given yaw. <paramref name="deltaSeconds"/>
        /// ≤ 0 snaps (edit-mode renders, the first frame, tests); anything larger turns at
        /// <see cref="FacingDegreesPerSecond"/>.
        /// </summary>
        public void ApplyFacing(float cameraPlanarYawDegrees, float deltaSeconds)
        {
            TurnToward(cameraPlanarYawDegrees + 180f, deltaSeconds);
        }

        private void TurnToward(float target, float deltaSeconds)
        {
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
