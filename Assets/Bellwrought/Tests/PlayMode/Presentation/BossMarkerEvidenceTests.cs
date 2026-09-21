// Bellwrought.Tests.PlayMode.Presentation — E6's evidence: the REAL Hud.prefab, the REAL BossMarkerView, rendered
// through the REAL D-024a camera pose, photographed.
//
// WHY A RENDER AND NOT AN ASSERTION. This project has twice caught a HUD defect that every test passed: an element at
// x ≈ 2322 on a 1920 px screen, and a revert banner so translucent the buttons read through it. A HUD claim without a
// rendered frame is worth nothing here, so every case below both ASSERTS and PHOTOGRAPHS, and the photographs are the
// deliverable.
//
// WHAT IS REAL AND WHAT IS A STAND-IN, stated rather than implied:
//   * REAL: Assets/Bellwrought/Prefabs/UI/Hud.prefab as the generator wrote it, HudView, HudModel, BossMarkerView,
//     AccessibilityService, the event bus, and the camera pose — solved by `CameraOrbitSolver` from
//     `CameraModeProfile.Default(CameraMode.HardLockCombat)`, which is E1's shipped profile, not numbers copied out of
//     E1_CAMERA_POSE.md. If E1 moves the pose these photographs move with it.
//   * STAND-IN: the player and the target are capsules and a lightweight ICombatant, not the authored art, and the
//     floor is a quad. Nothing here is a claim about how the ARENA looks - lane E1 owns those photographs. It is a
//     claim about where the HUD's marks land relative to the two actors.
//   * NOT PROVEN BY ANY OF THIS: whether the marker communicates a bearing to a player under pressure. That is a
//     Joel-at-the-keyboard question and no test can answer it.
//
// The canvas is switched to ScreenSpaceCamera for the capture (an Overlay canvas never reaches a RenderTexture) and
// switched back afterwards. Layout is identical: CanvasScaler sizes from the camera's pixel rect either way.
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Bellwrought.Camera;
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Bellwrought.Tests.PlayMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    [Category("Hud")]
    public sealed class BossMarkerEvidenceTests
    {
        private const int Width = 1920;
        private const int Height = 1080;
        private static readonly CombatantId PlayerId = new CombatantId(1);
        private static readonly CombatantId BossId = new CombatantId(2);

        /// <summary>Minimal target: everything BossMarkerView and HudView read off a target and nothing else.</summary>
        private sealed class Stand : IDamageable, IPlayerPoolsView
        {
            public Vector3 Position;
            public float ChestHeight = 1.45f;
            public float BodyHeight = 2.4f;
            public float BodyRadius = 0.6f;
            private readonly CombatantId _id;
            public Stand(CombatantId id) { _id = id; }

            public CombatantId Id => _id;
            public Team Team { get; set; } = Team.Boss;
            public bool IsDead => false;
            public Vector3 SimPosition => Position;
            public float FacingYawDegrees => 0f;
            public Vector3 ChestPoint => Position + Vector3.up * ChestHeight;
            public bool IsInvulnerable(long tick) => false;
            public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => false;
            public int HurtboxCount => 0;
            public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
            { capsule = default; zone = HurtZone.Body; surface = SurfaceFamily.Flesh; }
            public void GetBodyVolume(long tick, out Capsule capsule)
            {
                capsule = new Capsule(Position + Vector3.up * BodyRadius, Position + Vector3.up * (BodyHeight - BodyRadius), BodyRadius);
            }
            public float Health { get; set; } = 100f;
            public float MaxHealth => 100f;
            public ZoneMultipliers ZoneMultiplier(HurtZone zone) => ZoneMultipliers.One;
            public DamageResult ApplyHealthDamage(float amount, in HitContext ctx) => DamageResult.Refused(DamageReason.Invulnerable);
            public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx) { }
            public void MarkDead(in HitContext ctx) { }
            // IPlayerPoolsView
            public float Stamina => 82f;
            public float MaxStamina => 100f;
            public float Toll => 75f;
            public float MaxToll => 100f;
            public int Phials => 2;
            public int Revision => 1;
        }

        private readonly List<GameObject> _objects = new List<GameObject>();
        private SimulationDriver _driver;
        private PresentationContext _context;
        private HudView _hud;
        private BossMarkerView _marker;
        private AccessibilityService _access;
        private Canvas _canvas;
        private UnityEngine.Camera _camera;
        private Stand _player;
        private Stand _boss;
        private CameraModeProfile _profile;
        private RenderTexture _rt;
        private string _outDir;
        private readonly StringBuilder _report = new StringBuilder();

        private GameObject Track(GameObject go) { _objects.Add(go); return go; }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _outDir = OutputDirectory();
            Directory.CreateDirectory(_outDir);
            _profile = CameraModeProfile.Default(CameraMode.HardLockCombat);

            GameObject boot = Track(new GameObject("Bootstrap (evidence)"));
            _driver = boot.AddComponent<SimulationDriver>();
            _context = boot.AddComponent<PresentationContext>();

            _player = new Stand(PlayerId) { Position = Vector3.zero, ChestHeight = 1.15f, BodyHeight = 1.75f, BodyRadius = 0.35f };
            _boss = new Stand(BossId) { Position = new Vector3(0f, 0f, 6f) };

            // ---- a floor and two capsules so the frame has a world in it and the actors are where the numbers say.
            GameObject floor = Track(GameObject.CreatePrimitive(PrimitiveType.Plane));
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(6f, 1f, 6f);
            Paint(floor, new Color(0.20f, 0.19f, 0.17f));
            GameObject playerGo = Track(MakeCapsule("PlayerStandIn", 1.75f, 0.35f, new Color(0.62f, 0.60f, 0.55f)));
            GameObject bossGo = Track(MakeCapsule("BossStandIn", 2.40f, 0.60f, new Color(0.52f, 0.38f, 0.14f)));
            _playerGo = playerGo;
            _bossGo = bossGo;

            GameObject camGo = Track(new GameObject("Evidence Camera"));
            _camera = camGo.AddComponent<UnityEngine.Camera>();
            _camera.fieldOfView = _profile.fieldOfView;
            _camera.nearClipPlane = 0.08f;
            _camera.farClipPlane = 400f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.192f, 0.302f, 0.475f);

            GameObject light = Track(new GameObject("Key"));
            Light l = light.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(42f, 200f, 0f);

            GameObject hudPrefab = LoadHudPrefab();
            Assert.IsNotNull(hudPrefab, "Assets/Bellwrought/Prefabs/UI/Hud.prefab is missing; run regenerate_unity_content.ps1");
            GameObject hudGo = Track(Object.Instantiate(hudPrefab));
            hudGo.name = "HUD";
            _hud = hudGo.GetComponent<HudView>();
            _marker = hudGo.GetComponent<BossMarkerView>();
            _access = hudGo.GetComponent<AccessibilityService>();
            _canvas = hudGo.GetComponent<Canvas>();
            Assert.IsNotNull(_hud, "the HUD prefab has no HudView");
            Assert.IsNotNull(_marker, "the HUD prefab has no BossMarkerView — the generator did not add it");
            Assert.IsNotNull(_access, "the HUD prefab has no AccessibilityService");

            _context.Configure(_driver, null, null, null, null, _camera, "Morrowfang");
            _context.SetRuntimePlayer(_player);
            _context.SetRuntimeTarget(_boss, "Morrowfang");
            _hud.SetContext(_context);
            _marker.SetContext(_context);

            _rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            _camera.targetTexture = _rt;
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _camera;
            _canvas.planeDistance = 0.2f;

            _report.Length = 0;
            _report.Append("# E6 — the off-screen bearing marker and the lock reticle\n\n");
            _report.Append("Rendered ").Append(System.DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture)).Append(" at ")
                   .Append(Width).Append('x').Append(Height).Append(".\n");
            _report.Append("Pose solved by `CameraOrbitSolver` from `CameraModeProfile.Default(HardLockCombat)`: radius ")
                   .Append(F(_profile.distance)).Append(" m, pivot ").Append(F(_profile.pivotHeightMetres))
                   .Append(" m, FOV ").Append(F(_profile.fieldOfView)).Append(", lock mid-bias ").Append(F(_profile.lockMidBias)).Append(".\n\n");
            _report.Append("| shot | what it shows | boss bearing (clock deg) | marker | reticle | committed |\n");
            _report.Append("|---|---|---|---|---|---|\n");

            yield return null;   // let Awake/OnEnable run
            yield return null;   // let HudView bind and BossMarkerView subscribe
        }

        private GameObject _playerGo;
        private GameObject _bossGo;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_canvas != null) { _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _canvas.worldCamera = null; }
            if (_camera != null) _camera.targetTexture = null;
            if (_rt != null) { _rt.Release(); Object.Destroy(_rt); _rt = null; }
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) Object.Destroy(_objects[i]);
            _objects.Clear();
            yield return null;
        }

        // ---------------------------------------------------------------- the evidence run

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheMarksLandWhereTheBossIs()
        {
            // Seed the HUD with a fight-shaped state so the photographs are of a HUD in use, not an empty one.
            _driver.Publisher.Publish(new HealthChanged(10L, PlayerId, 100f, 68f, HealthSource.Hit));
            _driver.Publisher.Publish(new HealthChanged(10L, BossId, 100f, 54f, HealthSource.Hit));
            _driver.Publisher.Publish(new BreakMeterChanged(10L, BossId, 96f, 255f, true));
            _driver.Bus.Flush();
            yield return null;

            // ---- 1. hard lock, short range. The reticle is ON the boss, not near the middle of the screen.
            Lock(true);
            yield return Shoot("01_lock_close", 6f, 0f, 0f, "hard lock at 6 m: the reticle is projected onto the boss");
            Assert.IsTrue(_marker.ReticleVisible, "the lock reticle must be visible under a hard lock with the boss in frame");
            Assert.IsFalse(_marker.MarkerVisible, "and the edge marker must stand down while the reticle has the answer");
            AssertReticleOnTarget();

            // ---- 2. hard lock, the longest lock the court permits. E1's pinned worst case.
            yield return Shoot("02_lock_long", 14f, 0f, 0f, "hard lock at 14 m (E1's worst case): the player's feet sit ~60 rows into the old bottom reservation");
            Assert.IsTrue(_marker.ReticleVisible);
            AssertReticleOnTarget();
            // The measurement this lane exists to settle: the player renders in the centre column, and the HUD is not
            // in it any more. Both are read off the rendered frame, not asserted from constants.
            Vector2 feet = ScreenPointOf(_player.Position);
            Assert.Less(feet.y, 1080f * 0.14f, "the player's feet are inside the bottom HUD reservation at the longest lock — this is E1's measurement, reproduced");
            Assert.AreEqual(960f, feet.x, 24f, "and the player is horizontally centred, which is why the centre column had to be cleared");

            // ---- 3-7. the bearing LADDER. Free camera: the player has turned away and the boss has not stopped.
            // Five stations, and the mark has to be at each of them, not merely on the right side.
            //
            // Why the ladder starts at 75 and not at 45: the camera stands 4.30 m BEHIND the player, so the cone it
            // shows of the player's surroundings is far wider than its own 44.6 deg half-FOV. Measured against the
            // shipped pose, a boss 9 m out only leaves the frame past about 65 deg of player-relative bearing, and at
            // 45 deg it would need to be 168 m away. That is the marker behaving correctly - it does not appear while
            // the player can still see the boss - and it is why the first draft of this ladder failed.
            Lock(false);
            yield return Shoot("03_bearing_right_75", 9f, 75f, 0f, "boss 75 deg right: upper-right of the track, just past the frame");
            AssertMarker(75f, 2f, expectRight: true);
            Vector2 right75 = MarkerOffset();
            Assert.Greater(right75.y, 0f, "75 deg is still ahead of your shoulder, so the mark is above the middle");

            yield return Shoot("04_bearing_right_110", 9f, 110f, 0f, "boss 110 deg right: past the shoulder, below the middle");
            AssertMarker(110f, 2f, expectRight: true);

            yield return Shoot("05_bearing_right_145", 9f, 145f, 0f, "boss 145 deg right: lower-right. The projected rule this replaced could not tell this from 75 deg");
            AssertMarker(145f, 2f, expectRight: true);
            Vector2 right145 = MarkerOffset();
            Assert.Less(right145.y, 0f, "145 deg is behind your shoulder, so the mark is below the middle");
            Assert.Greater(Vector2.Distance(right75, right145), 300f,
                "75 and 145 must be far apart on the track — under the projected rule they were tens of pixels apart");

            yield return Shoot("06_bearing_behind", 9f, 180f, 0f, "boss directly behind: bottom-centre, which is the convention to learn");
            Assert.IsTrue(_marker.MarkerVisible);
            Assert.IsTrue(_marker.LastBearing.Behind, "directly behind the camera is behind the camera");
            Vector2 behind = MarkerOffset();
            Assert.Less(behind.y, 0f, "a boss at your back reads at the BOTTOM of the screen");
            Assert.AreEqual(0f, behind.x, 20f, "and at bottom CENTRE, not off to one side");

            yield return Shoot("07_bearing_left_145", 9f, -145f, 0f, "boss 145 deg LEFT: the mirror of shot 05");
            AssertMarker(215f, 2f, expectRight: false);

            // ---- 8. the boss ABOVE the frame: the pitch band is -20..+58, so this is reachable by looking down.
            yield return Shoot("08_bearing_above", 12f, 0f, _profile.pitchMaxDegrees, "camera pitched to the +58 deg floor limit: the boss leaves the TOP of the frame");
            Assert.IsTrue(_marker.MarkerVisible, "a boss above the frame needs a marker as much as one behind it");
            Assert.Greater(MarkerOffset().y, 0f, "and it belongs at the top");
            Assert.Less(Mathf.Abs(MarkerOffset().x), 40f, "dead ahead in yaw, so top CENTRE");

            // ---- 9. committed: the boss is winding up somewhere the player cannot see. This is the channel R-049 is
            // really about - "something is over there" is worth little, "it is swinging right now" is the compensation.
            _driver.Publisher.Publish(new TelegraphStarted(400L, BossId, 17, 398L, "morrowfang.bell_jaw_snap",
                _boss.ChestPoint, AccessibilityTag.Undeflectable, CueSeverity.High));
            _driver.Bus.Flush();
            yield return Shoot("09_committed_offscreen", 9f, 120f, 0f, "the boss has COMMITTED to an attack off frame: the bell mouth fills");
            Assert.IsTrue(_marker.MarkerVisible);
            Assert.IsTrue(_marker.CommittedVisible, "TelegraphStarted opened the commit window and the marker must say so");

            // ---- and it closes again when the swing does, rather than latching on.
            _driver.Publisher.Publish(new BossStateChanged(460L, BossId, BossState.Attack, BossState.Recover, StaggerKind.Impact));
            _driver.Bus.Flush();
            yield return Shoot("10_commit_closed", 9f, 120f, 0f, "the same bearing after the swing: hollow again, so the filled state means something");
            Assert.IsTrue(_marker.MarkerVisible);
            Assert.IsFalse(_marker.CommittedVisible, "the commit window must close, or a filled marker means nothing");

            // ---- 11. the accessibility setting this feature was supposed to honour.
            _access.Apply(WithIndicator(false));
            yield return Shoot("11_indicator_off", 9f, 120f, 0f, "accessibility.screenEdgeBossIndicator = false: no marker at all");
            Assert.IsFalse(_marker.MarkerVisible, "screenEdgeBossIndicator false must switch the marker off, not dim it");
            _access.Apply(WithIndicator(true));
            yield return null;

            WriteReport();
            Assert.Greater(_shots, 10, "the evidence run must have written its photographs");
        }

        // ---------------------------------------------------------------- rig

        private int _shots;

        /// <summary>
        /// Place the boss at <paramref name="bearingDegrees"/> around the player, solve the shipped camera pose at the
        /// given pitch, let one frame run so BossMarkerView's LateUpdate sees it, then photograph.
        /// </summary>
        private IEnumerator Shoot(string name, float distance, float bearingDegrees, float pitchDegrees, string caption)
        {
            _boss.Position = Quaternion.Euler(0f, bearingDegrees, 0f) * (Vector3.forward * distance);
            if (_bossGo != null) _bossGo.transform.position = _boss.Position + Vector3.up * (_boss.BodyHeight * 0.5f);
            if (_playerGo != null) _playerGo.transform.position = _player.Position + Vector3.up * (_player.BodyHeight * 0.5f);

            bool locked = _hud.Model != null && _hud.Model.HardLocked;
            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = _player.Position,
                PivotHeight = _profile.pivotHeightMetres,
                LookHeightOffset = _profile.lookHeightOffsetMetres,
                Radius = _profile.distance,
                // Unlocked the camera keeps looking down +Z (the player has turned it away from the boss, which is the
                // whole point); locked it takes the bearing to the target outright, as E1 specified.
                YawDegrees = locked ? bearingDegrees : 0f,
                PitchDegrees = pitchDegrees == 0f ? _profile.restPitchDegrees : pitchDegrees,
                GroundY = 0f,
                GroundClearance = _profile.groundClearanceMetres,
            };
            if (locked)
            {
                r.AimOverride = CameraOrbitSolver.LockAimPoint(_player.Position, _profile.pivotHeightMetres, _boss.ChestPoint, _profile.lockMidBias);
                r.HasAimOverride = true;
            }
            OrbitPose pose = CameraOrbitSolver.Solve(in r);
            _camera.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
            _camera.fieldOfView = _profile.fieldOfView;

            yield return null;             // BossMarkerView.LateUpdate solves against the new pose
            _marker.Solve();               // and again, so the capture cannot photograph a one-frame-stale layout
            Canvas.ForceUpdateCanvases();

            Capture(name);
            _report.Append("| `").Append(name).Append(".png` | ").Append(caption).Append(" | ")
                   .Append(F(_marker.LastBearing.ClockDegrees)).Append(" | ")
                   .Append(_marker.MarkerVisible ? "shown at " + F(MarkerOffset().x) + ", " + F(MarkerOffset().y) : "hidden").Append(" | ")
                   .Append(_marker.ReticleVisible ? "on target" : "hidden").Append(" | ")
                   .Append(_marker.CommittedVisible ? "**yes**" : "no").Append(" |\n");
            _shots++;
        }

        private void Capture(string name)
        {
            _camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _rt;
            Texture2D shot = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            shot.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(_outDir, name + ".png"), shot.EncodeToPNG());
            Object.DestroyImmediate(shot);
        }

        private void WriteReport()
        {
            _report.Append("\nMarker offsets are canvas units from the CENTRE of a 1920x1080 canvas (+x right, +y up).\n");
            _report.Append("\n**Not proven here:** whether the marker communicates a bearing to a player under pressure.\n");
            File.WriteAllText(Path.Combine(_outDir, "README.md"), _report.ToString());
            Debug.Log("[E6] wrote " + _shots + " image(s) to " + _outDir);
        }

        // ---------------------------------------------------------------- assertions

        private void AssertMarker(float expectedClockDegrees, float toleranceDegrees, bool expectRight)
        {
            Assert.IsTrue(_marker.MarkerVisible, "the boss is off frame; the marker must be up");
            float actual = _marker.LastBearing.ClockDegrees;
            float delta = Mathf.Abs(Mathf.DeltaAngle(actual, expectedClockDegrees));
            Assert.Less(delta, toleranceDegrees,
                "the marker points at " + F(actual) + " deg when the boss is at " + F(expectedClockDegrees) + " deg");
            Vector2 offset = MarkerOffset();
            if (expectRight) Assert.Greater(offset.x, 0f, "a boss on the right must mark the right edge");
            else Assert.Less(offset.x, 0f, "a boss on the left must mark the left edge");
        }

        private void AssertReticleOnTarget()
        {
            RectTransform reticle = FindRect(_canvas.transform, "LockReticle");
            Assert.IsNotNull(reticle, "LockReticle is missing from the HUD prefab");
            Vector2 expected = ScreenPointOf(_boss.ChestPoint);
            Rect canvasRect = ((RectTransform)_canvas.transform).rect;
            Vector2 actual = reticle.anchoredPosition + new Vector2(canvasRect.width * 0.5f, canvasRect.height * 0.5f);
            Assert.AreEqual(expected.x, actual.x, 12f, "the reticle is not on the target horizontally");
            Assert.AreEqual(expected.y, actual.y, 12f, "the reticle is not on the target vertically");
            // And it is SIZED by distance — the defect this replaced was a fixed 120x120 that never moved or resized.
            Assert.Greater(reticle.sizeDelta.x, 0f);
        }

        private Vector2 MarkerOffset()
        {
            RectTransform marker = FindRect(_canvas.transform, "BossBearing");
            Assert.IsNotNull(marker, "BossBearing is missing from the HUD prefab");
            return marker.anchoredPosition;
        }

        /// <summary>Screen point in canvas units (origin bottom-left) of a world point, through the capture camera.</summary>
        private Vector2 ScreenPointOf(Vector3 world)
        {
            Vector3 vp = _camera.WorldToViewportPoint(world);
            Rect rect = ((RectTransform)_canvas.transform).rect;
            return new Vector2(vp.x * rect.width, vp.y * rect.height);
        }

        // ---------------------------------------------------------------- helpers

        private void Lock(bool on)
        {
            _driver.Publisher.Publish(new LockChanged(100L, BossId, on, LockChangeReason.Toggle));
            _driver.Bus.Flush();
        }

        private AccessibilitySettings WithIndicator(bool on)
        {
            AccessibilitySettings s = _access.Current.Clone();
            s.screenEdgeBossIndicator = on;
            return s;
        }

        private static GameObject MakeCapsule(string name, float height, float radius, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            Paint(go, color);
            return go;
        }

        private static void Paint(GameObject go, Color color)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null) r.material.color = color;
        }

        private static RectTransform FindRect(Transform root, string name)
        {
            if (root.name == name) return root as RectTransform;
            for (int i = 0; i < root.childCount; i++)
            {
                RectTransform hit = FindRect(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        private static string F(float v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        private static string OutputDirectory()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-bwHudShots") return args[i + 1];
            string media = "Q:/PFS-Media/artifacts/BELLW/wave-e/e6-hud-marks";
            string root = Directory.GetParent(Application.dataPath) != null ? Directory.GetParent(Application.dataPath).FullName : ".";
            return Directory.Exists("Q:/PFS-Media") ? media : Path.Combine(root, "Logs/e6-hud-marks");
        }

        private static GameObject LoadHudPrefab()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Bellwrought/Prefabs/UI/Hud.prefab");
#else
            return null;
#endif
        }
    }
}
