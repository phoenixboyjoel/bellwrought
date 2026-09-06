// Bellwrought.Combat — the pure half of the hit-shape bake (F1-08, R-027). Engine-free: it takes the weapon socket
// motion that was sampled off the animation clip and turns it into the HitShapeTrack HitDetection sweeps, so the
// simulated capsule at tick N IS the rendered weapon at tick N.
//
// Why this exists at all: HitShapeSynthesizer builds a capsule from the authored ProceduralArc — an idealised grip
// and a linear-in-u yaw/pitch ramp. The rendered weapon is the FBX socket chain (wpn_root/base/mid/tip/hook) driven
// by the clip. Those two disagree in timing (linear vs eased) and in geometry (CapsuleChainLink.restA/restB.z vs
// where the weapon rig actually puts its sockets), and both errors grow with the speed of the arc — which is exactly
// the shape of the measured contact lead (0 / -1 / -2 ticks by arc speed, capture 2026-09-06_3914926).
//
// The Unity half (sampling the clip on the rig) is Bellwrought.Combat.Editor.HitShapeBaker. It lives there and this
// lives here so the bake maths is testable in EditMode without an editor, a scene, or an imported FBX.
//
// Contact bands are B2's data and pass straight through: band and shapeSet come from the CapsuleChainLink, so the
// zero-scale pass-through segments (the Maul haft) keep behaving exactly as fix wave 2 made them.
using System;
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>
    /// Weapon socket positions per simulation tick, in the wielder's root frame (+Z forward, +Y up, origin at the feet) —
    /// the same frame <see cref="HitShapeTrack"/> stores and <see cref="CapsuleMath.ToWorld(in Capsule,Vector3,float)"/>
    /// transforms. Sockets are addressed by the names the weapon chain uses ("wpn_base", "wpn_mid", "wpn_tip", "wpn_hook").
    /// </summary>
    public sealed class SocketMotion
    {
        private readonly string[] _names;
        private readonly Vector3[] _positions;   // [tick * SocketCount + socket]
        private readonly bool[] _present;
        private readonly int _tickCount;

        public SocketMotion(string[] socketNames, int tickCount)
        {
            if (socketNames == null) throw new ArgumentNullException(nameof(socketNames));
            if (tickCount < 0) throw new ArgumentOutOfRangeException(nameof(tickCount));
            _names = new string[socketNames.Length];
            for (int i = 0; i < socketNames.Length; i++) _names[i] = socketNames[i] ?? "";
            _tickCount = tickCount;
            _positions = new Vector3[socketNames.Length * tickCount];
            _present = new bool[socketNames.Length];
        }

        public int SocketCount => _names.Length;
        public int TickCount => _tickCount;
        public string SocketName(int socket) => _names[socket];

        /// <summary>Index of a socket by name, or -1.</summary>
        public int IndexOf(string socketName)
        {
            for (int i = 0; i < _names.Length; i++) if (string.Equals(_names[i], socketName, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>True when the sampler found this socket on the rig (a socket that was never set stays absent).</summary>
        public bool IsPresent(int socket) => socket >= 0 && socket < _present.Length && _present[socket];

        public bool IsPresent(string socketName)
        {
            int i = IndexOf(socketName);
            return i >= 0 && _present[i];
        }

        /// <summary>Records one sampled socket position and marks the socket present.</summary>
        public void Set(int tick, int socket, Vector3 rootSpace)
        {
            if (tick < 0 || tick >= _tickCount) throw new ArgumentOutOfRangeException(nameof(tick));
            if (socket < 0 || socket >= _names.Length) throw new ArgumentOutOfRangeException(nameof(socket));
            _positions[tick * _names.Length + socket] = rootSpace;
            _present[socket] = true;
        }

        /// <summary>Socket position at a tick (clamped to the sampled range, matching HitShapeTrack's clamp).</summary>
        public Vector3 Get(int tick, int socket)
        {
            if (_tickCount == 0) return Vector3.zero;
            if (tick < 0) tick = 0;
            else if (tick >= _tickCount) tick = _tickCount - 1;
            return _positions[tick * _names.Length + socket];
        }

        /// <summary>True when every sample is finite (a NaN from a broken clip must never reach a track).</summary>
        public bool AllFinite(out int badIndex)
        {
            for (int i = 0; i < _positions.Length; i++)
            {
                Vector3 v = _positions[i];
                if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                    float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z))
                {
                    badIndex = i;
                    return false;
                }
            }
            badIndex = -1;
            return true;
        }
    }

    /// <summary>Why a bake produced no track (reported per attack; the caller falls back to the synthesized placeholder).</summary>
    public enum BakeOutcome : byte
    {
        /// <summary>A baked track was produced.</summary>
        Baked,
        /// <summary>The attack has no hitting capsules at all (stance, dodge, phial): an empty track is the honest answer.</summary>
        NoShapes,
        /// <summary>The clip could not be sampled or a socket the chain needs is missing from the rig.</summary>
        Fallback,
    }

    public static class HitShapeBake
    {
        /// <summary>
        /// Ticks a track covers for an attack: every tick the timeline can reach, the same rule
        /// <see cref="HitShapeSynthesizer"/> uses, so a baked track and a synthesized one are interchangeable.
        /// </summary>
        public static int SampleCountFor(AttackDefinition def)
        {
            if (def == null) return 0;
            AttackTicks t = def.Ticks;
            int last = t.RecoveryEndMax > t.RecoveryEnd ? t.RecoveryEndMax : t.RecoveryEnd;
            if (t.LastActiveEnd > last) last = t.LastActiveEnd;
            return last + 1;
        }

        /// <summary>True when the attack has no capsules to bake (no weapon chain and no radial disc, or no arc at all).</summary>
        public static bool HasNoShapes(AttackDefinition def, WeaponDefinition weapon)
        {
            if (def == null) return true;
            int chainLength = weapon != null ? weapon.ChainLength : 0;
            bool radial = def.Arc.radialMetres > 0f;
            return (chainLength + (radial ? 1 : 0)) == 0 || def.Arc.kind == ArcKind.None;
        }

        /// <summary>
        /// Builds the baked track. Capsule <c>c</c> at tick <c>t</c> is the segment between the two sockets link <c>c</c>
        /// names, at the pose the clip put them in on tick <c>t</c> — with the link's own radius, band and shape set.
        /// Returns null and sets <paramref name="problem"/> when the motion cannot support the chain; the caller then
        /// falls back to the synthesized track and reports it rather than shipping a wrong capsule.
        /// </summary>
        public static HitShapeTrack Build(AttackDefinition def, WeaponDefinition weapon, SocketMotion motion, string clipName, out string problem, out BakeOutcome outcome)
        {
            problem = null;
            outcome = BakeOutcome.Fallback;
            if (def == null) { problem = "attack definition is null"; return null; }
            if (HasNoShapes(def, weapon))
            {
                outcome = BakeOutcome.NoShapes;
                return new HitShapeTrack();
            }
            if (motion == null) { problem = "no socket motion was sampled"; return null; }

            int sampleCount = SampleCountFor(def);
            if (sampleCount <= 0) { problem = "attack timeline is empty (sampleCount " + sampleCount + ")"; return null; }
            if (motion.TickCount <= 0) { problem = "socket motion has no samples"; return null; }
            int bad;
            if (!motion.AllFinite(out bad)) { problem = "socket motion has a non-finite sample at index " + bad; return null; }

            int chainLength = weapon != null ? weapon.ChainLength : 0;
            bool radial = def.Arc.radialMetres > 0f;
            int total = chainLength + (radial ? 1 : 0);

            // Resolve every link's two sockets up front: a missing socket is a bake failure, never a guessed capsule.
            int[] from = new int[chainLength];
            int[] to = new int[chainLength];
            for (int c = 0; c < chainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                from[c] = motion.IndexOf(link.fromSocket);
                to[c] = motion.IndexOf(link.toSocket);
                if (from[c] < 0 || !motion.IsPresent(from[c])) { problem = "socket '" + link.fromSocket + "' (chain link " + c + ") is not on the rendered rig"; return null; }
                if (to[c] < 0 || !motion.IsPresent(to[c])) { problem = "socket '" + link.toSocket + "' (chain link " + c + ") is not on the rendered rig"; return null; }
                if (link.radius <= 0f) { problem = "chain link " + c + " has radius " + link.radius + " (must be > 0)"; return null; }
            }

            int n = total * sampleCount;
            Vector3[] a = new Vector3[n];
            Vector3[] b = new Vector3[n];
            float[] r = new float[n];
            ContactBand[] bands = new ContactBand[total];
            int[] sets = new int[total];
            for (int c = 0; c < chainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                bands[c] = link.band;
                sets[c] = link.shapeSet;
            }
            if (radial)
            {
                // The radial disc is a shockwave on the ground, not a segment of the weapon: it has no socket to bake
                // from and keeps the synthesizer's placement so Maul/Glaive radial windows are unchanged by this bake.
                bands[total - 1] = ContactBand.Head;
                sets[total - 1] = 1;
            }

            float reach = def.Arc.reachScale > 0f ? def.Arc.reachScale : 1f;
            Vector3 radialCentre = new Vector3(0f, HitShapeSynthesizer.RadialCentreHeight, HitShapeSynthesizer.RadialCentreForward * reach);
            for (int tick = 0; tick < sampleCount; tick++)
            {
                for (int c = 0; c < chainLength; c++)
                {
                    int k = tick * total + c;
                    a[k] = motion.Get(tick, from[c]);
                    b[k] = motion.Get(tick, to[c]);
                    r[k] = weapon.ChainLink(c).radius;
                }
                if (radial)
                {
                    int k = tick * total + (total - 1);
                    a[k] = radialCentre;
                    b[k] = radialCentre;
                    r[k] = def.Arc.radialMetres;
                }
            }

            HitShapeTrack track = new HitShapeTrack();
            track.Set(total, sampleCount, a, b, r, bands, sets, HitShapeSource.Baked, clipName ?? "");
            outcome = BakeOutcome.Baked;
            return track;
        }

        /// <summary>
        /// Largest distance between a baked capsule endpoint and the socket it was baked from, over the whole track.
        /// A correct bake returns 0; the baker asserts on it so a silent frame-offset in the sampler cannot ship.
        /// </summary>
        public static float MaxSocketError(HitShapeTrack track, WeaponDefinition weapon, SocketMotion motion)
        {
            if (track == null || track.IsEmpty || weapon == null || motion == null) return 0f;
            float worst = 0f;
            int chainLength = weapon.ChainLength;
            for (int c = 0; c < chainLength && c < track.ChainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                int f = motion.IndexOf(link.fromSocket);
                int t = motion.IndexOf(link.toSocket);
                if (f < 0 || t < 0) continue;
                for (int tick = 0; tick < track.SampleCount; tick++)
                {
                    Capsule cap; ContactBand band;
                    if (!track.TryGetLocal(tick, c, out cap, out band)) continue;
                    float da = (cap.A - motion.Get(tick, f)).magnitude;
                    float db = (cap.B - motion.Get(tick, t)).magnitude;
                    if (da > worst) worst = da;
                    if (db > worst) worst = db;
                }
            }
            return worst;
        }
    }
}
