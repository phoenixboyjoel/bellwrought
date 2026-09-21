// Bellwrought.Hub — the single source of truth for the shape of The Unrung Cloister (§14.2: "a circular cloister
// approximately 28 meters across", eight required stations, "the player should reach any active station within 12
// seconds"). The scene generator places geometry from this table and nothing else; the reachability tests measure
// against this table with the real PlayerMotor. Changing the hub layout means changing this file.
//
// Angles are degrees clockwise from +Z (north), matching Unity yaw, so OnCircle(deg, r) = (sin·r, 0, cos·r).
// The six Warden Doors sit at 30/90/…/330 (WardenTable rows); the six other free-standing stations sit at 0/60/…/300
// on the inner ring, with the Silent Bell in the middle. Nothing but the Bell stands inside the walking area, so the
// only obstacle the walk model has to respect is the Bell plinth — WalkDistance routes around it exactly.
//
// Prompt radii are per station and the spacing is deliberate: two stations of different kinds are never close enough
// for both prompts to be live at once (CloisterLayoutTests.PromptsDoNotOverlap). Several props of the SAME kind — the
// three Reliquaries, the effigy and its rehearsal arch — may share a neighbourhood; nearest-wins selects between them.
using System;
using UnityEngine;

namespace Bellwrought.Hub
{
    /// <summary>The eight required stations of §14.2, in spec order.</summary>
    public enum StationKind : byte
    {
        SilentBell = 0,
        Reliquaries = 1,
        PracticeEffigy = 2,
        WardenDoor = 3,
        EchoLedger = 4,
        VowTable = 5,
        SettingsAlcove = 6,
        ReturnPlinth = 7,
    }

    /// <summary>Where one station stands and where the player must stand to use it.</summary>
    public readonly struct StationPlacement
    {
        public readonly StationKind Kind;
        /// <summary>Warden this placement belongs to (WardenDoor rows only; None elsewhere).</summary>
        public readonly WardenId Warden;
        public readonly float AngleDegrees;
        /// <summary>Where the prop's root sits.</summary>
        public readonly Vector3 Prop;
        /// <summary>Where the player must stand for the prompt to appear — what the 12 s budget is measured to.</summary>
        public readonly Vector3 Reach;
        /// <summary>Prompt radius around <see cref="Reach"/>.</summary>
        public readonly float Radius;
        /// <summary>Yaw the prop faces (inward, so the player reads it front-on).</summary>
        public readonly float PropYaw;
        /// <summary>Stable name used by the generator to find a specific placement of a repeated kind.</summary>
        public readonly string Label;

        public StationPlacement(StationKind kind, WardenId warden, float angleDegrees, Vector3 prop, Vector3 reach, float radius, float propYaw, string label)
        {
            Kind = kind;
            Warden = warden;
            AngleDegrees = angleDegrees;
            Prop = prop;
            Reach = reach;
            Radius = radius;
            PropYaw = propYaw;
            Label = label;
        }
    }

    public static class CloisterLayout
    {
        // ---------------------------------------------------------------- dimensions (§14.2)

        /// <summary>"approximately 28 meters across" — the floor disc's diameter.</summary>
        public const float Diameter = 28f;
        public const float Radius = Diameter * 0.5f;

        /// <summary>Colonnade ring: twelve columns, outside every walking line, between the doors and the alcoves.</summary>
        public const float ColonnadeRadius = 12.6f;
        public const float ColumnRadius = 0.34f;
        public const float ColumnHeight = 4.6f;
        /// <summary>Cloister wall just inside the floor edge, broken by six door bays.</summary>
        public const float WallRadius = 13.45f;
        public const float WallHeight = 3.6f;

        /// <summary>Plane of a Warden Door leaf, set into the wall.</summary>
        public const float DoorRadius = 13.2f;
        /// <summary>Where the player stands to read and open a door.</summary>
        public const float DoorReachRadius = 11.4f;
        public const float DoorWidth = 2.4f;
        public const float DoorHeight = 4.0f;

        /// <summary>Inner ring the six free-standing stations sit on.</summary>
        public const float InnerStationRadius = 6.6f;
        /// <summary>Where the player stands at an inner station.</summary>
        public const float InnerReachRadius = 5.4f;
        /// <summary>The Practice Effigy stands further out so its swing apron stays clear of the Bell and the ring.</summary>
        public const float EffigyRadius = 7.4f;
        public const float EffigyReachRadius = 6.0f;
        /// <summary>The rehearsal arch into the Combat Lab, in the effigy's alcove (§14.2 station 3).</summary>
        public const float RehearsalAngle = 270f;
        public const float RehearsalRadius = 8.4f;
        public const float RehearsalReachRadius = 7.0f;
        /// <summary>Angular spread of the outer two Reliquary plinths around the station's angle.</summary>
        public const float ReliquarySpreadDegrees = 18f;

        /// <summary>Radius of the Silent Bell plinth — the only obstacle inside the walking area.</summary>
        public const float BellPlinthRadius = 1.10f;
        /// <summary>Clearance the walk model keeps from the plinth (player capsule radius + margin).</summary>
        public const float BellClearance = 0.45f;
        public static float BellObstacleRadius { get { return BellPlinthRadius + BellClearance; } }
        /// <summary>Where the player stands to read the Bell — south face, on the entrance axis.</summary>
        public const float BellReachRadius = 2.4f;
        public const float BellReachAngle = 180f;

        /// <summary>Default prompt radius: inside this distance of a station's reach point the station is usable.</summary>
        public const float InteractRadius = 1.6f;
        /// <summary>The Bell has no action, only an inscription; its prompt is small so it never shadows the plinth behind it.</summary>
        public const float BellInteractRadius = 0.9f;
        /// <summary>Three plinths in a row need a tighter prompt so each is separately selectable.</summary>
        public const float ReliquaryInteractRadius = 1.2f;

        /// <summary>
        /// Where the player appears on entering the hub — south, behind the Return plinth, facing the Bell.
        /// <para>
        /// MOVED 1.2 m inward for D-024a. E1's `cloister_01_spawn_rest.png` is a blank grey frame: arriving in the
        /// cloister the camera stands inside `WallBlocker_18` and the player sees the inside of a stone slab. The
        /// runtime deoccluder would pull out of that, so it is not a shipping frame, but the first frame after the
        /// title screen should not be one the deoccluder has to rescue. The arithmetic: the hub camera sits 4.5 m
        /// behind the player at a 9.5 deg rest pitch, so 4.44 m of that is horizontal; the wall's inner face is at
        /// 13.45 - 0.275 = 13.175 m; the deoccluder spherecasts at 0.25 m. At the old -8.6 the camera landed at
        /// -13.04, which is 0.135 m INSIDE the room and therefore already inside the cast radius. At -7.9 it lands at
        /// -12.34, which is 0.835 m clear of the face and 0.585 m clear of the cast.
        /// </para>
        /// <para>
        /// Everything about the placement's meaning survives: the Return plinth prop is at z = -6.6 and its reach
        /// point at -5.4, so the player still arrives behind the plinth on the entrance axis, and moving toward every
        /// station can only shorten the §14.2 twelve-second reach budget.
        /// </para>
        /// </summary>
        public static readonly Vector3 Spawn = new Vector3(0f, 0f, -7.9f);
        public const float SpawnYaw = 0f; // looking north, up the axis: Return plinth, Bell, Vow Table

        /// <summary>The floor is flat; every station sits on it.</summary>
        public const float FloorY = 0f;

        /// <summary>§14.2's budget, and the number the reachability tests assert against.</summary>
        public const float ReachBudgetSeconds = 12f;

        public const string RehearsalLabel = "Rehearsal Arch";

        // ---------------------------------------------------------------- placements

        public static Vector3 OnCircle(float degrees, float radius)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r) * radius, FloorY, Mathf.Cos(r) * radius);
        }

        /// <summary>Angle of the inner station of a given kind (degrees clockwise from north). -1 for the Bell and doors.</summary>
        public static float InnerAngle(StationKind kind)
        {
            switch (kind)
            {
                case StationKind.VowTable: return 0f;        // north, under the Bell's shadow: sealed until the six fall
                case StationKind.EchoLedger: return 60f;
                case StationKind.Reliquaries: return 120f;
                case StationKind.ReturnPlinth: return 180f;  // south, on the entrance axis: retry is one step from arriving
                case StationKind.PracticeEffigy: return 240f;
                case StationKind.SettingsAlcove: return 300f;
                default: return -1f;
            }
        }

        private static StationPlacement Inner(StationKind kind, string label)
        {
            float a = InnerAngle(kind);
            bool effigy = kind == StationKind.PracticeEffigy;
            float propR = effigy ? EffigyRadius : InnerStationRadius;
            float reachR = effigy ? EffigyReachRadius : InnerReachRadius;
            // Inward-facing: a prop at angle a faces the centre, i.e. yaw a + 180.
            return new StationPlacement(kind, WardenId.None, a, OnCircle(a, propR), OnCircle(a, reachR), InteractRadius, a + 180f, label);
        }

        /// <summary>Every station placement: the Bell, the six inner stations, the rehearsal arch, three Reliquaries and six Warden Doors.</summary>
        public static StationPlacement[] BuildAll()
        {
            StationPlacement[] all = new StationPlacement[WardenTable.Count + 10];
            int n = 0;
            all[n++] = new StationPlacement(StationKind.SilentBell, WardenId.None, 0f, new Vector3(0f, FloorY, 0f),
                OnCircle(BellReachAngle, BellReachRadius), BellInteractRadius, BellReachAngle, "The Silent Bell");
            for (int i = 0; i < 3; i++)
            {
                float a = InnerAngle(StationKind.Reliquaries) + (i - 1) * ReliquarySpreadDegrees;
                all[n++] = new StationPlacement(StationKind.Reliquaries, WardenId.None, a,
                    OnCircle(a, InnerStationRadius), OnCircle(a, InnerReachRadius), ReliquaryInteractRadius, a + 180f,
                    i == 0 ? "Vigil Reliquary" : i == 1 ? "Maul Reliquary" : "Glaive Reliquary");
            }
            all[n++] = Inner(StationKind.PracticeEffigy, "The Practice Effigy");
            all[n++] = new StationPlacement(StationKind.PracticeEffigy, WardenId.None, RehearsalAngle,
                OnCircle(RehearsalAngle, RehearsalRadius), OnCircle(RehearsalAngle, RehearsalReachRadius), InteractRadius,
                RehearsalAngle + 180f, RehearsalLabel);
            all[n++] = Inner(StationKind.EchoLedger, "The Echo Ledger");
            all[n++] = Inner(StationKind.VowTable, "The Vow Table");
            all[n++] = Inner(StationKind.SettingsAlcove, "Settings and Accessibility");
            all[n++] = Inner(StationKind.ReturnPlinth, "The Return Plinth");
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                all[n++] = new StationPlacement(StationKind.WardenDoor, e.Id, e.DoorAngleDegrees,
                    OnCircle(e.DoorAngleDegrees, DoorRadius), OnCircle(e.DoorAngleDegrees, DoorReachRadius), InteractRadius,
                    e.DoorAngleDegrees + 180f, e.DisplayName);
            }
            return all;
        }

        /// <summary>The first placement of a kind (the Reliquaries and the effigy alcove hold more than one).</summary>
        public static StationPlacement First(StationKind kind)
        {
            StationPlacement[] all = BuildAll();
            for (int i = 0; i < all.Length; i++) if (all[i].Kind == kind) return all[i];
            return default(StationPlacement);
        }

        public static StationPlacement ByLabel(string label)
        {
            StationPlacement[] all = BuildAll();
            for (int i = 0; i < all.Length; i++)
                if (string.Equals(all[i].Label, label, StringComparison.Ordinal)) return all[i];
            return default(StationPlacement);
        }

        /// <summary>Position of one of the three reliquary plinths (0 Vigil, 1 Grave Maul, 2 Thorn Glaive).</summary>
        public static Vector3 ReliquaryPlinth(int index)
        {
            return OnCircle(InnerAngle(StationKind.Reliquaries) + (index - 1) * ReliquarySpreadDegrees, InnerStationRadius);
        }

        // ---------------------------------------------------------------- walking

        /// <summary>
        /// Shortest walking distance in the cloister plane, routing around the Bell plinth (the only obstacle inside the
        /// walking area). Both endpoints are expected to be outside the plinth; if one is not, the straight distance is
        /// returned (there is nothing sensible to route around from inside).
        /// </summary>
        public static float WalkDistance(Vector3 from, Vector3 to)
        {
            Vector2 a = new Vector2(from.x, from.z);
            Vector2 b = new Vector2(to.x, to.z);
            float r = BellObstacleRadius;
            float da = a.magnitude;
            float db = b.magnitude;
            if (da <= r || db <= r) return Vector2.Distance(a, b);
            float thetaA = Mathf.Acos(Mathf.Clamp(r / da, -1f, 1f));
            float thetaB = Mathf.Acos(Mathf.Clamp(r / db, -1f, 1f));
            float sweep = Mathf.Abs(SignedAngle(a, b));
            float arc = sweep - thetaA - thetaB;
            if (arc <= 0f) return Vector2.Distance(a, b); // the straight segment clears the plinth
            float tangentA = Mathf.Sqrt(da * da - r * r);
            float tangentB = Mathf.Sqrt(db * db - r * r);
            return tangentA + tangentB + r * arc;
        }

        /// <summary>
        /// The same path as a small waypoint list a motor can be steered along: from, [tangent, arc samples, tangent], to.
        /// Returns the number of waypoints written (always at least 2). <paramref name="into"/> must hold at least 12.
        /// </summary>
        public static int WalkPath(Vector3 from, Vector3 to, Vector3[] into)
        {
            if (into == null || into.Length < 12) throw new ArgumentException("WalkPath needs a buffer of at least 12", "into");
            Vector2 a = new Vector2(from.x, from.z);
            Vector2 b = new Vector2(to.x, to.z);
            float r = BellObstacleRadius;
            float da = a.magnitude;
            float db = b.magnitude;
            int n = 0;
            into[n++] = from;
            if (da > r && db > r)
            {
                float thetaA = Mathf.Acos(Mathf.Clamp(r / da, -1f, 1f));
                float thetaB = Mathf.Acos(Mathf.Clamp(r / db, -1f, 1f));
                float signed = SignedAngle(a, b);
                float arc = Mathf.Abs(signed) - thetaA - thetaB;
                if (arc > 0f)
                {
                    // Hug the plinth on the short side: when b is counter-clockwise of a the path leaves a
                    // counter-clockwise of a's radius and arrives clockwise of b's.
                    float sign = signed >= 0f ? 1f : -1f;
                    float phiA = Mathf.Atan2(a.y, a.x) + sign * thetaA;
                    float phiB = Mathf.Atan2(b.y, b.x) - sign * thetaB;
                    const int arcSamples = 5;
                    for (int i = 0; i <= arcSamples; i++)
                    {
                        float t = i / (float)arcSamples;
                        float phi = phiA + sign * arc * t;
                        into[n++] = new Vector3(Mathf.Cos(phi) * r, FloorY, Mathf.Sin(phi) * r);
                    }
                    into[n - 1] = new Vector3(Mathf.Cos(phiB) * r, FloorY, Mathf.Sin(phiB) * r);
                }
            }
            into[n++] = to;
            return n;
        }

        /// <summary>Signed angle a→b in radians, in (−π, π]. Vector2.y here carries world z.</summary>
        private static float SignedAngle(Vector2 a, Vector2 b)
        {
            return Mathf.Atan2(a.x * b.y - a.y * b.x, a.x * b.x + a.y * b.y);
        }

        /// <summary>
        /// Closed-form walk time for a distance at a constant top speed with one acceleration ramp: d/v + v/(2a).
        /// Used for the layout budget; the authoritative numbers come from stepping the real PlayerMotor
        /// (Tests/EditMode/Hub/CloisterWalkTests), which is what the report quotes.
        /// </summary>
        public static float EstimateWalkSeconds(float distance, float topSpeed, float acceleration)
        {
            if (topSpeed <= 0f) return float.PositiveInfinity;
            float ramp = acceleration > 0f ? topSpeed / (2f * acceleration) : 0f;
            return distance / topSpeed + ramp;
        }

        /// <summary>Distance the player still has to cover from <paramref name="from"/> before a station's prompt appears.</summary>
        public static float ApproachDistance(Vector3 from, StationPlacement station)
        {
            float d = WalkDistance(from, station.Reach);
            return d <= station.Radius ? 0f : d - station.Radius;
        }
    }
}
