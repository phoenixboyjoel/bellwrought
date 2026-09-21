// Bellwrought.Combat — closed vocabularies and serializable value types shared by the attack data, HitDetection and
// the CombatResolver (A3 §4.1, SHARED_CONTRACTS §4). Authored seconds live in data; ticks are derived at load with
// Sim.TicksFromSeconds. Nothing here reads UnityEngine.Time.
using System;
using UnityEngine;

namespace Bellwrought.Combat
{
    public enum AttackOwner : byte { Player, Boss }

    /// <summary>Player move families (§13) plus the shared player actions and a single Boss bucket (boss families are A4 data).</summary>
    public enum AttackCategory : byte
    {
        Light1, Light2, Light3, Heavy, ChargedHeavy, DodgeAttack, GuardCounter, Utility,
        ArtStance, ArtStrike, ArtLeap, ArtLand, ArtPart1, ArtPart2, ArtPart3,
        Dodge, Phial, Guard, Boss
    }

    /// <summary>Which buffered inputs a cancel window admits (A3 §1.2 cancel table, §4.1 CancelWindow).</summary>
    [Flags]
    public enum CancelMask : byte
    {
        None = 0,
        Dodge = 1,
        Guard = 2,
        Light = 4,
        Heavy = 8,
        Utility = 16,
        Art = 32,
        Phial = 64,
        All = 127
    }

    /// <summary>D-009: player attacks against boss guard meters use a class table (light 10, heavy 30, charged 45, shove 40, guard-counter 35).</summary>
    public enum GuardDamageClass : byte { None, Light, Heavy, Charged, Shove, GuardCounter }

    public enum UtilityBehaviour : byte { Strike, Shove, Hook }

    /// <summary>Wake Cut / Rising Stone strike along facing; Passing Thorn preserves the dodge travel direction (§13.3).</summary>
    public enum DodgeAttackDirection : byte { Facing, Travel }

    /// <summary>Placeholder motion family used to synthesise a capsule track until the HitShapeBaker has a clip (D-006).</summary>
    public enum ArcKind : byte { None, Swing, Thrust, Overhead, Sweep, Slam, Radial }

    public enum HitShapeSource : byte { None, Synthesized, Baked }

    /// <summary>One active window. Times are seconds from state entry. shapeSetIndex selects the capsules of the chain that hit.</summary>
    [Serializable]
    public struct HitWindow
    {
        public float start;
        public float end;
        public int shapeSetIndex;
        public float damageScale;
        public float breakScale;
        /// <summary>Mint a fresh AttackInstanceId when this window opens (multi-hit flurries, Deadfall debris, Funeral Drop outer ring).</summary>
        public bool newInstance;
        /// <summary>Targets already hit by the parent instance are skipped (outer debris never doubles the direct hit).</summary>
        public bool skipTargetsHitByParent;
    }

    [Serializable]
    public struct CancelWindow
    {
        public float start;
        public float end;
        public CancelMask allowed;
    }

    /// <summary>Hyperarmor / invulnerability window; <see cref="resists"/> is the highest InterruptClass the window absorbs.</summary>
    [Serializable]
    public struct TickWindow
    {
        public float start;
        public float end;
        public InterruptClass resists;
    }

    /// <summary>Serializable twin of the Contracts KnockbackSpec (readonly structs do not serialize).</summary>
    [Serializable]
    public struct KnockbackData
    {
        public float metres;
        public float seconds;
        public KnockbackDirection direction;
        public Vector3 authored;

        public KnockbackSpec ToSpec()
        {
            return new KnockbackSpec(metres, seconds, direction, authored);
        }
    }

    /// <summary>
    /// Authored displacement (A3 §3.5): cumulative forward/lateral metres reached by <see cref="end"/>, applied by the
    /// motor as a smoothstep between <see cref="start"/> and <see cref="end"/> seconds in the facing frame at acceptance.
    /// </summary>
    [Serializable]
    public struct MotionSpec
    {
        public float forwardMetres;
        public float lateralMetres;
        public float start;
        public float end;

        public bool IsZero => forwardMetres == 0f && lateralMetres == 0f;

        /// <summary>Fraction of the total displacement reached at <paramref name="seconds"/> (0..1, smoothstep).</summary>
        public float Progress(float seconds)
        {
            return Progress(seconds, 0f);
        }

        /// <summary>
        /// Fraction of the total displacement reached at <paramref name="seconds"/> (0..1), shaped by
        /// <paramref name="easeExponent"/>.
        ///
        /// Wave F (F-7): <c>dodgeEaseExponent</c> was serialized, exposed on the player baseline and read by nothing,
        /// because this method hard-coded smoothstep. It now means something: the curve is the rational sigmoid
        /// t^e / (t^e + (1-t)^e), which is linear at e = 1 and sharpens as e grows, with zero slope at both ends for
        /// e &gt; 1 exactly like smoothstep. <paramref name="easeExponent"/> &lt;= 0 keeps the original smoothstep, so
        /// every caller that does not pass one (every attack lunge, every boss move) is bit-for-bit unchanged.
        ///
        /// Why it matters for the roll: the fraction of the travel that happens INSIDE the authored i-frame window is
        /// the curve. Over the roll's 0 - 0.49 s travel with i-frames at ticks 10-23, smoothstep puts 61.0% of the
        /// distance inside the window (0.2684 -> 0.8785); e = 2 puts 71.8% (0.2100 -> 0.9281). Same distance, same
        /// i-frames, more of the roll spent crossing the attack rather than winding up to it or coasting out of it.
        /// </summary>
        public float Progress(float seconds, float easeExponent)
        {
            if (end <= start) return seconds >= end ? 1f : 0f;
            float t = (seconds - start) / (end - start);
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            if (easeExponent <= 0f) return t * t * (3f - 2f * t);
            if (easeExponent == 1f) return t;
            double a = Math.Pow(t, easeExponent);
            double b = Math.Pow(1f - t, easeExponent);
            double sum = a + b;
            return sum <= 0d ? t : (float)(a / sum);
        }
    }

    /// <summary>Per-band damage/Break scalars (Funeral Pin blade vs shaft; Maul haft deals nothing).</summary>
    [Serializable]
    public struct ContactBandRule
    {
        public float bladeDamage, bladeBreak;
        public float shaftDamage, shaftBreak;
        public float headDamage, headBreak;
        public float haftDamage, haftBreak;

        public static ContactBandRule Uniform => new ContactBandRule
        {
            bladeDamage = 1f, bladeBreak = 1f, shaftDamage = 1f, shaftBreak = 1f,
            headDamage = 1f, headBreak = 1f, haftDamage = 1f, haftBreak = 1f
        };

        public void Scale(ContactBand band, out float damage, out float brk)
        {
            switch (band)
            {
                case ContactBand.Shaft: damage = shaftDamage; brk = shaftBreak; return;
                case ContactBand.Head: damage = headDamage; brk = headBreak; return;
                case ContactBand.Haft: damage = haftDamage; brk = haftBreak; return;
                default: damage = bladeDamage; brk = bladeBreak; return;
            }
        }
    }

    [Serializable]
    public struct PresentationCue
    {
        public float time;
        public string cueId;
    }

    /// <summary>
    /// Placeholder motion description for <see cref="HitShapeSynthesizer"/>: the weapon chain rotates from
    /// (startYaw, startPitch) to (endYaw, endPitch) degrees across the active window. Replaced by baked tracks when
    /// B4's clips land; the source flag on the track says which one is in use.
    /// </summary>
    [Serializable]
    public struct ProceduralArc
    {
        public ArcKind kind;
        public float startYaw;
        public float endYaw;
        public float startPitch;
        public float endPitch;
        /// <summary>Height of the grip above the floor, metres.</summary>
        public float gripHeight;
        /// <summary>Radial reach multiplier on the chain rest length (1 = authored reach).</summary>
        public float reachScale;
        /// <summary>Radial kinds only: radius of the ground disc, metres.</summary>
        public float radialMetres;
    }

    /// <summary>One capsule of a weapon chain at rest, in the wielder's root frame (+Z forward, +Y up).</summary>
    [Serializable]
    public struct CapsuleChainLink
    {
        public string fromSocket;
        public string toSocket;
        public float radius;
        public ContactBand band;
        public Vector3 restA;
        public Vector3 restB;
        /// <summary>Which shape set the capsule belongs to (HitWindow.shapeSetIndex). 0 = the main chain.</summary>
        public int shapeSet;
    }
}
