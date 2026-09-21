// Bellwrought.Tests.EditMode.Camera — the arithmetic behind Wave D defect D-3, "the camera cannot see the room it is in".
// Every number quoted in CameraModes.Default(Hub), CameraRigBuilder.AddDeoccluder and HubSceneGenerator.AddPlaque is
// produced here, by the shipped CameraFramingSolver and the shipped CloisterLayout, so the comments cannot drift from the
// geometry. Nothing is eyeballed: legibility is a projected pixel height and occlusion is a segment/box intersection.
//
// The cloister: floor 28 m across, wall 3.6 m at r = 13.45 broken by six 10° door bays, Warden Doors at r = 13.2 on
// 30/90/…/330, their reach points at r = 11.4, six inner stations at r = 6.6 (effigy 7.4). Camera: yaw 45°, pitch 52°,
// FOV 32°, and the HUD-safe solver reserving 15.54% of the height at the top and 14% at the bottom.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Camera;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraHubFramingTests
    {
        private const float Pitch = CameraModeService.DefaultArenaPitchDegrees;
        private const float Yaw = CameraModeService.DefaultArenaYawDegrees;
        /// <summary>The band the hub shipped with before Wave D: fixed 19 m, no dolly.</summary>
        private const float ShippedZoomMin = 18f, ShippedZoomMax = 20f;

        private static readonly Vector3[] Corners = new Vector3[4];

        // ------------------------------------------------------------------ helpers

        private static CameraModeProfile HubProfile() => CameraModeProfile.Default(CameraMode.Hub);

        /// <summary>The pose the live hub camera converges to for a player standing at <paramref name="player"/>.</summary>
        private static CameraPose HubPose(CameraModeProfile p, Vector3 player, float yawOffset, float distance)
        {
            FramingRequest r = default;
            r.Rotation = Quaternion.Euler(Pitch, Yaw + yawOffset, 0f);
            r.FieldOfView = p.fieldOfView;
            r.Aspect = CameraFrameMath.SafeAspect;
            r.TrackingPoint = player;
            r.PreferredScreenPosition = p.screenPosition;
            r.PreferPairCentre = p.preferPairCentre;
            r.MinDistance = Mathf.Min(p.zoomMin, distance);
            r.MaxDistance = Mathf.Max(p.zoomMax, distance);
            r.Distance = distance;
            r.AllowDolly = p.allowDolly;
            r.Player = new FramingSubject(player, CameraModeService.PlayerGroupRadius,
                CameraModeService.PlayerFramingAbove, CameraModeService.PlayerFramingBelow);
            r.Limits = FramingLimits.Default;
            return CameraFramingSolver.Solve(in r).Pose;
        }

        private struct Band
        {
            public float Top, Bottom, Side;
            public static Band Hud
            {
                get
                {
                    FramingLimits l = FramingLimits.Default;
                    Band b;
                    b.Top = 1f - 2f * l.TopReserved;
                    b.Bottom = -1f + 2f * l.Bottom;
                    b.Side = 1f - 2f * l.Side;
                    return b;
                }
            }
        }

        private static Vector3 PlaquePosition(StationPlacement s)
        {
            float minimumGap = s.Kind == StationKind.SilentBell ? CloisterLayout.BellPlinthRadius + 0.75f : 0f;
            return StationPlaque.PositionFor(s.Prop, s.Reach, minimumGap);
        }

        /// <summary>Is the whole stone inside the HUD-safe band at this pose?</summary>
        private static bool PlaqueFramed(in CameraPose pose, StationPlacement s, float facingYaw)
        {
            StationPlaque.FaceCorners(PlaquePosition(s), facingYaw, StationPlaque.DefaultLeanDegrees, Corners);
            Band band = Band.Hud;
            for (int i = 0; i < 4; i++)
            {
                Vector2 ndc;
                if (!CameraFrameMath.TryProject(in pose, Corners[i], out ndc)) return false;
                if (ndc.y < band.Bottom || ndc.y > band.Top) return false;
                if (ndc.x < -band.Side || ndc.x > band.Side) return false;
            }
            return true;
        }

        /// <summary>
        /// Rendered height, in 1080p pixels, of the title line's em box on this stone. This is the legibility measurement:
        /// it folds in the distance, the lean and the azimuth at once, which "the dot product is 0.99" does not.
        /// </summary>
        private static float TitlePixels(in CameraPose pose, StationPlacement s, float facingYaw)
        {
            Vector3 position = PlaquePosition(s);
            Vector3 up = Quaternion.Euler(StationPlaque.DefaultLeanDegrees, facingYaw, 0f) * Vector3.up;
            Vector2 a, b;
            if (!CameraFrameMath.TryProject(in pose, position, out a)) return 0f;
            if (!CameraFrameMath.TryProject(in pose, position + up * StationPlaque.TitleEmMetres, out b)) return 0f;
            return Mathf.Abs(b.y - a.y) * 0.5f * FramingLimits.ReferenceHeightPixels;
        }

        private static List<StationPlacement> Doors()
        {
            List<StationPlacement> doors = new List<StationPlacement>(6);
            StationPlacement[] all = CloisterLayout.BuildAll();
            for (int i = 0; i < all.Length; i++) if (all[i].Kind == StationKind.WardenDoor) doors.Add(all[i]);
            return doors;
        }

        /// <summary>The smallest |yaw offset| that puts this door's inscription fully inside the HUD-safe band, or NaN.</summary>
        private static float OrbitOffsetThatFrames(CameraModeProfile p, StationPlacement door, float distance, out float titlePixels)
        {
            titlePixels = 0f;
            for (int step = 0; step <= 90; step++)
            {
                for (int sign = 1; sign >= -1; sign -= 2)
                {
                    float offset = step * 2f * sign;
                    CameraPose pose = HubPose(p, Vector3.zero, offset, distance);
                    float facing = CameraFrameMath.PlanarYawDegrees(pose.Rotation) + 180f;
                    if (!PlaqueFramed(in pose, door, facing)) continue;
                    titlePixels = TitlePixels(in pose, door, facing);
                    return offset;
                }
            }
            return float.NaN;
        }

        private static int DoorsReachableByOrbit(CameraModeProfile p, float distance, out float worstTitlePixels)
        {
            worstTitlePixels = float.MaxValue;
            int reachable = 0;
            List<StationPlacement> doors = Doors();
            for (int i = 0; i < doors.Count; i++)
            {
                float px;
                if (float.IsNaN(OrbitOffsetThatFrames(p, doors[i], distance, out px))) continue;
                reachable++;
                if (px < worstTitlePixels) worstTitlePixels = px;
            }
            if (reachable == 0) worstTitlePixels = 0f;
            return reachable;
        }

        // ------------------------------------------------------------------ the defect, pinned

        [Test]
        public void ShippedBand_FramedNoWardenDoorFromTheCentre_AtAnyYaw()
        {
            CameraModeProfile shipped = HubProfile();
            shipped.zoomMin = ShippedZoomMin;
            shipped.zoomMax = ShippedZoomMax;
            shipped.allowDolly = false;
            shipped.distance = 19f;

            float worst;
            int reachable = DoorsReachableByOrbit(shipped, 19f, out worst);
            Assert.AreEqual(0, reachable,
                "regression pin: the 18–20 m fixed hub band could not put a single Warden Door on screen from the cloister centre, at any camera yaw");

            // and the HUD-safe frame's own reach explains why: the doors are at 13.2 m, the plaques at 12.21 m.
            CameraPose pose = HubPose(shipped, Vector3.zero, 0f, 19f);
            Band band = Band.Hud;
            Vector3 topEdge;
            Assert.IsTrue(CameraFrameMath.TryProjectCursorToFloor(in pose,
                new Vector2(pose.PixelWidth * 0.5f, pose.PixelHeight * 0.5f * (band.Top + 1f)), 0f, out topEdge),
                "the top of the HUD-safe band must still reach the floor");
            float reach = new Vector2(topEdge.x, topEdge.z).magnitude;
            Assert.Less(reach, CloisterLayout.DoorRadius,
                "the top-centre of the HUD-safe frame reaches " + reach.ToString("F2") + " m from the centre; the doors are at " + CloisterLayout.DoorRadius + " m");
        }

        [Test]
        public void AllSixDoorsAtOnce_NeedsADistanceThatMakesTheInscriptionsUnreadable()
        {
            CameraModeProfile p = HubProfile();
            List<StationPlacement> doors = Doors();
            float found = float.NaN;
            float titleAtFound = 0f;
            for (float d = 19f; d <= 80f; d += 0.5f)
            {
                CameraPose pose = HubPose(p, Vector3.zero, 0f, d);
                float facing = CameraFrameMath.PlanarYawDegrees(pose.Rotation) + 180f;
                bool all = true;
                float worst = float.MaxValue;
                for (int i = 0; i < doors.Count && all; i++)
                {
                    if (!PlaqueFramed(in pose, doors[i], facing)) { all = false; break; }
                    worst = Mathf.Min(worst, TitlePixels(in pose, doors[i], facing));
                }
                if (!all) continue;
                found = d;
                titleAtFound = worst;
                break;
            }

            Assert.IsFalse(float.IsNaN(found), "expected SOME distance to frame all six doors at once");
            Assert.Greater(found, 50f,
                "a single fixed frame holding all six doors needs " + found.ToString("F1") + " m at the authored pitch and FOV");
            Assert.Less(titleAtFound, 5f,
                "at " + found.ToString("F1") + " m the 0.15 m inscription renders " + titleAtFound.ToString("F1") +
                " px tall — which is why 'all six doors legible at once from the centre' is impossible, not merely expensive");
        }

        // ------------------------------------------------------------------ the band that was chosen, and why

        [Test]
        public void HubZoomMax_SitsJustAboveTheMeasuredOrbitReachabilityThreshold()
        {
            CameraModeProfile p = HubProfile();
            float below, at;
            int reachableBelow = DoorsReachableByOrbit(p, 22.5f, out below);
            int reachableAt = DoorsReachableByOrbit(p, 23.0f, out at);

            Assert.AreEqual(0, reachableBelow, "at 22.5 m no yaw brings any Warden Door inside the HUD-safe band");
            Assert.AreEqual(6, reachableAt, "at 23.0 m every Warden Door is reachable — the threshold is that sharp");
            Assert.GreaterOrEqual(p.zoomMax, 23.0f, "the hub zoom band must reach the threshold");
            Assert.LessOrEqual(p.zoomMax, CameraModeProfile.HubZoomCeilingMetres, "and must stay under the documented hub ceiling");
        }

        [Test]
        public void HubZoomMax_ReachesEverySixWardenDoors_ByOrbit_AndKeepsThemReadable()
        {
            CameraModeProfile p = HubProfile();
            List<StationPlacement> doors = Doors();
            StringBuilder log = new StringBuilder("orbit offsets that frame each Warden Door from the cloister centre at ")
                .Append(p.zoomMax.ToString("F1")).Append(" m:");
            int reachable = 0;
            float worst = float.MaxValue;
            for (int i = 0; i < doors.Count; i++)
            {
                float px;
                float offset = OrbitOffsetThatFrames(p, doors[i], p.zoomMax, out px);
                log.Append("\n  ").Append(doors[i].Label.PadRight(34))
                   .Append(float.IsNaN(offset) ? "unreachable" : offset.ToString("+0;-0") + "°  title " + px.ToString("F1") + " px");
                if (float.IsNaN(offset)) continue;
                reachable++;
                worst = Mathf.Min(worst, px);
            }
            TestContext.WriteLine(log.ToString());
            Assert.AreEqual(6, reachable, "every Warden Door must be reachable by the hub orbit from the centre");
            Assert.GreaterOrEqual(worst, 9f,
                "the worst orbit-framed inscription renders " + worst.ToString("F1") + " px; below ~9 px the title stops being a word");
        }

        [Test]
        public void HubProfile_IsWithinSpec_AndTheDollyIsOn()
        {
            CameraModeProfile p = HubProfile();
            string problem;
            Assert.IsTrue(p.IsWithinSpec(out problem), problem);
            Assert.IsTrue(p.allowDolly, "D-3: the hub camera has to be able to pull back at all");
            Assert.IsTrue(p.freeOrbit, "O-D1: free orbit and zoom in the hub");
            Assert.AreEqual(19f, p.distance, 1e-3f, "arriving in the hub must look exactly as it did");
            Assert.IsTrue(p.collision, "the hub profile has always claimed collision; CM_Hub now actually has a deoccluder");

            // the arena band is untouched by the hub's wider ceiling
            CameraModeProfile combat = CameraModeProfile.Default(CameraMode.FreeCombat);
            combat.zoomMax = 23f;
            Assert.IsFalse(combat.IsWithinSpec(out problem), "a COMBAT profile must still be refused above the §11.1 22 m ceiling");
            combat.zoomMax = 18.5f;
            combat.freeOrbit = true;
            Assert.IsFalse(combat.IsWithinSpec(out problem), "free orbit is a hub rule; a fight keeps the authored angle (O-D1)");
        }

        // ------------------------------------------------------------------ legibility

        [Test]
        public void FacingTheCamera_LiftsEveryInscriptionToTheSameHeight()
        {
            CameraModeProfile p = HubProfile();
            StationPlacement[] all = CloisterLayout.BuildAll();
            float worstAuthored = float.MaxValue, bestAuthored = 0f, worstFacing = float.MaxValue;
            string worstAuthoredLabel = "", bestAuthoredLabel = "";
            StringBuilder log = new StringBuilder("title height in 1080p px, standing at each station's own reach point:");

            for (int i = 0; i < all.Length; i++)
            {
                StationPlacement s = all[i];
                CameraPose pose = HubPose(p, s.Reach, 0f, p.distance);
                float facing = CameraFrameMath.PlanarYawDegrees(pose.Rotation) + 180f;
                float authored = TitlePixels(in pose, s, s.PropYaw);   // the shipped inward yaw
                float faced = TitlePixels(in pose, s, facing);         // Wave D: the stone turns to the camera
                log.Append("\n  ").Append(s.Label.PadRight(34))
                   .Append("inward ").Append(authored.ToString("F1").PadLeft(5))
                   .Append("   facing ").Append(faced.ToString("F1").PadLeft(5));
                if (authored < worstAuthored) { worstAuthored = authored; worstAuthoredLabel = s.Label; }
                if (authored > bestAuthored) { bestAuthored = authored; bestAuthoredLabel = s.Label; }
                worstFacing = Mathf.Min(worstFacing, faced);

                Assert.IsTrue(PlaqueFramed(in pose, s, facing),
                    s.Label + ": a station's own inscription must be inside the HUD-safe band while the player stands at it");
            }
            TestContext.WriteLine(log.ToString());

            Assert.Less(worstAuthored, 3f,
                "regression pin: the shipped inward yaw left " + worstAuthoredLabel + " at " + worstAuthored.ToString("F1") + " px");
            Assert.Greater(bestAuthored, 12f,
                "and " + bestAuthoredLabel + " at " + bestAuthored.ToString("F1") + " px — a 7× spread across the same cloister");
            Assert.Greater(worstFacing, 14f,
                "facing the camera must bring the WORST station up to the far arc's height; got " + worstFacing.ToString("F1") + " px");
            Assert.Greater(worstFacing / worstAuthored, 5f,
                "the gain on the near arc is the whole point of the change");
        }

        [Test]
        public void FacingTheCamera_SurvivesTheOrbit()
        {
            CameraModeProfile p = HubProfile();
            StationPlacement door = Doors()[3]; // 210°, the near south-west arc
            for (float offset = -180f; offset < 180f; offset += 15f)
            {
                CameraPose pose = HubPose(p, door.Reach, offset, p.distance);
                float facing = CameraFrameMath.PlanarYawDegrees(pose.Rotation) + 180f;
                float px = TitlePixels(in pose, door, facing);
                Assert.Greater(px, 13f, "orbit offset " + offset + "°: the inscription must stay legible all the way round, got " + px.ToString("F1") + " px");
            }
        }

        // ------------------------------------------------------------------ occlusion

        /// <summary>Does the segment camera→player pass through the door's box, in the door's own frame?</summary>
        private static bool RayHitsDoorBox(in CameraPose pose, StationPlacement door, out float height)
        {
            Quaternion frame = Quaternion.Euler(0f, door.AngleDegrees, 0f);
            Vector3 centre = door.Prop + Vector3.up * ((CloisterLayout.DoorHeight + 0.80f) * 0.5f);
            Vector3 half = new Vector3(CloisterLayout.DoorWidth + 1.04f, CloisterLayout.DoorHeight + 0.80f, 0.90f) * 0.5f;
            Vector3 a = Quaternion.Inverse(frame) * (pose.Position - centre);
            Vector3 b = Quaternion.Inverse(frame) * (door.Reach - centre);
            height = 0f;
            const int steps = 4000;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 q = Vector3.Lerp(a, b, i / (float)steps);
                if (Mathf.Abs(q.x) <= half.x && Mathf.Abs(q.y) <= half.y && Mathf.Abs(q.z) <= half.z)
                {
                    height = (centre + frame * q).y;
                    return true;
                }
            }
            return false;
        }

        [Test]
        public void TheSouthWestWardenDoor_StandsBetweenTheCameraAndThePlayer()
        {
            CameraModeProfile p = HubProfile();
            List<StationPlacement> doors = Doors();
            List<string> occluded = new List<string>();
            StringBuilder log = new StringBuilder("camera→player segment against each Warden Door's own volume:");
            for (int i = 0; i < doors.Count; i++)
            {
                CameraPose pose = HubPose(p, doors[i].Reach, 0f, p.distance);
                float height;
                bool hit = RayHitsDoorBox(in pose, doors[i], out height);
                log.Append("\n  ").Append(doors[i].Label.PadRight(34))
                   .Append(hit ? "OCCLUDED at y = " + height.ToString("F2") + " m" : "clear");
                if (hit) occluded.Add(doors[i].Label + " (y " + height.ToString("F2") + " m)");
            }
            TestContext.WriteLine(log.ToString());
            Assert.IsNotEmpty(occluded,
                "at least one Warden Door must be measured as standing in front of the player, or CM_Hub's deoccluder has nothing to do");
            Assert.LessOrEqual(occluded.Count, 2,
                "and it must be the near arc only, not the whole ring: " + string.Join(", ", occluded.ToArray()));
        }

        [Test]
        public void PullingTheCameraForwardWouldBeWorseThanTheOcclusionItFixes()
        {
            // Why CM_Hub uses PreserveCameraDistance and CM_Arena does not (CameraRigBuilder.AddDeoccluder).
            CameraModeProfile p = HubProfile();
            StationPlacement door = Doors()[3]; // 210°
            CameraPose pose = HubPose(p, door.Reach, 0f, p.distance);
            float height;
            Assert.IsTrue(RayHitsDoorBox(in pose, door, out height), "the 210° door must be the occluded one");

            // where a PullCameraForward resolution would have to put the camera: just inside the obstruction.
            Vector3 toPlayer = door.Reach - pose.Position;
            float total = toPlayer.magnitude;
            float clear = 0f;
            const int steps = 4000;
            for (int i = steps; i >= 0; i--)
            {
                Vector3 q = pose.Position + toPlayer * (i / (float)steps);
                Quaternion frame = Quaternion.Euler(0f, door.AngleDegrees, 0f);
                Vector3 centre = door.Prop + Vector3.up * ((CloisterLayout.DoorHeight + 0.80f) * 0.5f);
                Vector3 half = new Vector3(CloisterLayout.DoorWidth + 1.04f, CloisterLayout.DoorHeight + 0.80f, 0.90f) * 0.5f;
                Vector3 local = Quaternion.Inverse(frame) * (q - centre);
                if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z)
                {
                    clear = (door.Reach - q).magnitude;
                    break;
                }
            }
            TestContext.WriteLine("a pull-forward resolution at the 210° door would drop the camera from "
                + total.ToString("F1") + " m to " + clear.ToString("F1") + " m");
            Assert.Less(clear, 6f, "the pull is drastic, which is the point");
            Assert.Greater(total - clear, 10f,
                "a plain PullCameraForward would yank the camera " + (total - clear).ToString("F1")
                + " m every time the player walks up to the south-west door — a worse defect than the one it fixes");
        }
    }
}
