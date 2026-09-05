// Bellwrought.Combat — validated, immutable attack data (spec §10.3, A3 §4.1, SHARED_CONTRACTS §4 amendments).
// Seconds are authored; ticks are derived once per asset with Sim.TicksFromSeconds and cached (no per-tick math).
using System;
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>Tick view of the timeline (round(t × 60)); rebuilt when the asset is applied or validated.</summary>
    public struct AttackTicks
    {
        public int WindUpEnd;
        public int TrackingStart;
        public int TrackingEnd;
        public int RecoveryEnd;
        public int RecoveryEndMax;
        public int ComboStart;
        public int ComboEnd;
        public int BranchAt;
        public int ChargeThreshold;
        public int FullCharge;
        public int FirstActiveStart;
        public int LastActiveEnd;
        public int EntryBlend;
    }

    public sealed class AttackDefinition : ScriptableObject
    {
        // identity
        [SerializeField] private string id = "";
        [SerializeField] private string displayName = "";
        [SerializeField] private string debugName = "";
        [SerializeField] private AttackOwner owner;
        [SerializeField] private string bossId = "";
        [SerializeField] private WeaponId weapon;
        [SerializeField] private AttackCategory category;

        // animation binding (V-1..V-4; clip is bound by name so B4's FBX clips attach without GUIDs)
        [SerializeField] private string clipName = "";
        [SerializeField] private float expectedClipLength;
        [SerializeField] private string expectedClipHash = "";
        [SerializeField] private float entryBlend;

        // timeline (seconds from state entry)
        [SerializeField] private float windUpEnd;
        [SerializeField] private float trackingStart;
        [SerializeField] private float trackingEnd;
        [SerializeField] private float correctionCapDegrees;
        [SerializeField] private bool sweepTracking;
        [SerializeField] private HitWindow[] activeWindows = Array.Empty<HitWindow>();
        [SerializeField] private float recoveryEnd;
        [SerializeField] private float recoveryEndMax;
        [SerializeField] private CancelWindow[] cancelWindows = Array.Empty<CancelWindow>();
        [SerializeField] private TickWindow[] hyperarmorWindows = Array.Empty<TickWindow>();
        [SerializeField] private TickWindow[] invulnerabilityWindows = Array.Empty<TickWindow>();
        [SerializeField] private float comboWindowStart;
        [SerializeField] private float comboWindowEnd;
        [SerializeField] private float chargeThreshold;
        [SerializeField] private float fullCharge;
        [SerializeField] private float branchAt;

        // motion
        [SerializeField] private MotionSpec motion;
        [SerializeField] private float turnRateDegPerSec;
        [SerializeField] private bool stopsAtArenaSolid = true;

        // hit shapes
        [SerializeField] private HitShapeTrack hitShapes = new HitShapeTrack();
        [SerializeField] private float maxSweepStepMetres;
        [SerializeField] private ProceduralArc arc;

        // outcome numbers
        [SerializeField] private float healthDamage;
        [SerializeField] private float healthDamageMax;
        [SerializeField] private float breakDamage;
        [SerializeField] private float breakDamageMax;
        [SerializeField] private float guardPressure;
        [SerializeField] private float perfectGuardBreakDamage;
        [SerializeField] private float guardPierceFraction;
        [SerializeField] private GuardDamageClass guardDamageClass;
        [SerializeField] private KnockbackData knockback;
        [SerializeField] private InterruptClass interruptClass;
        [SerializeField] private DamageClass damageClass;
        [SerializeField] private PunishClass punishClass;
        [SerializeField] private float hitStopSeconds;
        [SerializeField] private float cameraImpulse;
        [SerializeField] private byte impulseCategory;
        [SerializeField] private DeflectableBy deflectable;
        [SerializeField] private bool guardable = true;
        [SerializeField] private bool dodgeOnly;
        [SerializeField] private bool piercesPostHitProtection;
        [SerializeField] private bool onePerTargetPerInstance = true;
        [SerializeField] private ContactBandRule contactBands = ContactBandRule.Uniform;

        // cost
        [SerializeField] private float staminaCost;
        [SerializeField] private float tollCost;

        // presentation and QA
        [SerializeField] private PresentationCue[] audioCues = Array.Empty<PresentationCue>();
        [SerializeField] private PresentationCue[] vfxCues = Array.Empty<PresentationCue>();
        [SerializeField] private string accessibilityCueId = "";
        [SerializeField] private string[] contactSocketIds = Array.Empty<string>();
        [SerializeField] private string[] qaTags = Array.Empty<string>();
        [SerializeField] private string notes = "";

        [NonSerialized] private int _idHash;
        [NonSerialized] private bool _hashValid;
        [NonSerialized] private AttackTicks _ticks;
        [NonSerialized] private int[] _activeStart = Array.Empty<int>();
        [NonSerialized] private int[] _activeEnd = Array.Empty<int>();
        [NonSerialized] private int[] _cancelStart = Array.Empty<int>();
        [NonSerialized] private int[] _cancelEnd = Array.Empty<int>();
        [NonSerialized] private int[] _armorStart = Array.Empty<int>();
        [NonSerialized] private int[] _armorEnd = Array.Empty<int>();
        [NonSerialized] private int[] _invStart = Array.Empty<int>();
        [NonSerialized] private int[] _invEnd = Array.Empty<int>();
        [NonSerialized] private bool _ticksValid;

        public string Id => id;
        /// <summary>Stable FNV-1a hash of <see cref="Id"/> (the value carried by HitRequest/HitLanded).</summary>
        public int IdHash
        {
            get
            {
                if (!_hashValid) { _idHash = HashId(id); _hashValid = true; }
                return _idHash;
            }
        }
        public string DisplayName => displayName;
        public string DebugName => debugName;
        public AttackOwner Owner => owner;
        public string BossId => bossId;
        public WeaponId Weapon => weapon;
        public AttackCategory Category => category;
        public string ClipName => clipName;
        public float ExpectedClipLength => expectedClipLength;
        public string ExpectedClipHash => expectedClipHash;
        public float EntryBlend => entryBlend;
        public float WindUpEnd => windUpEnd;
        public float TrackingStart => trackingStart;
        public float TrackingEnd => trackingEnd;
        public float CorrectionCapDegrees => correctionCapDegrees;
        public bool SweepTracking => sweepTracking;
        public int ActiveWindowCount => activeWindows.Length;
        public HitWindow ActiveWindow(int index) => activeWindows[index];
        public float RecoveryEnd => recoveryEnd;
        public float RecoveryEndMax => recoveryEndMax;
        public int CancelWindowCount => cancelWindows.Length;
        public CancelWindow CancelWindowAt(int index) => cancelWindows[index];
        public int HyperarmorWindowCount => hyperarmorWindows.Length;
        public TickWindow HyperarmorWindow(int index) => hyperarmorWindows[index];
        public int InvulnerabilityWindowCount => invulnerabilityWindows.Length;
        public TickWindow InvulnerabilityWindow(int index) => invulnerabilityWindows[index];
        public float ComboWindowStart => comboWindowStart;
        public float ComboWindowEnd => comboWindowEnd;
        public bool HasComboWindow => comboWindowEnd > comboWindowStart;
        public float ChargeThreshold => chargeThreshold;
        public float FullCharge => fullCharge;
        public float BranchAt => branchAt;
        public MotionSpec Motion => motion;
        public float TurnRateDegPerSec => turnRateDegPerSec;
        public bool StopsAtArenaSolid => stopsAtArenaSolid;
        public HitShapeTrack HitShapes => hitShapes;
        public float MaxSweepStepMetres => maxSweepStepMetres;
        public ProceduralArc Arc => arc;
        public float HealthDamage => healthDamage;
        public float HealthDamageMax => healthDamageMax;
        public float BreakDamage => breakDamage;
        public float BreakDamageMax => breakDamageMax;
        public bool IsCharged => healthDamageMax > 0f || breakDamageMax > 0f;
        /// <summary>Flat stamina damage on a guarded hit (D-009); for player attacks the D-009 class value vs boss guard meters.</summary>
        public float GuardPressure => guardPressure;
        public float PerfectGuardBreakDamage => perfectGuardBreakDamage;
        public float GuardPierceFraction => guardPierceFraction;
        public GuardDamageClass GuardDamageClass => guardDamageClass;
        public KnockbackSpec Knockback => knockback.ToSpec();
        public InterruptClass InterruptClass => interruptClass;
        public DamageClass DamageClass => damageClass;
        public PunishClass PunishClass => punishClass;
        public float HitStopSeconds => hitStopSeconds;
        public float CameraImpulse => cameraImpulse;
        public byte ImpulseCategory => impulseCategory;
        public DeflectableBy Deflectable => deflectable;
        public bool Guardable => guardable;
        public bool DodgeOnly => dodgeOnly;
        public bool PiercesPostHitProtection => piercesPostHitProtection;
        public bool OnePerTargetPerInstance => onePerTargetPerInstance;
        public ContactBandRule ContactBands => contactBands;
        public float StaminaCost => staminaCost;
        public float TollCost => tollCost;
        public int AudioCueCount => audioCues.Length;
        public PresentationCue AudioCue(int index) => audioCues[index];
        public int VfxCueCount => vfxCues.Length;
        public PresentationCue VfxCue(int index) => vfxCues[index];
        public string AccessibilityCueId => accessibilityCueId;
        public int ContactSocketCount => contactSocketIds.Length;
        public string ContactSocket(int index) => contactSocketIds[index];
        public int QaTagCount => qaTags.Length;
        public string QaTag(int index) => qaTags[index];
        public string Notes => notes;

        public bool HasTag(string tag)
        {
            for (int i = 0; i < qaTags.Length; i++) if (string.Equals(qaTags[i], tag, StringComparison.Ordinal)) return true;
            return false;
        }

        // ---------------------------------------------------------------- tick view

        public AttackTicks Ticks
        {
            get
            {
                if (!_ticksValid) RebuildTicks();
                return _ticks;
            }
        }

        public int ActiveStartTick(int window)
        {
            if (!_ticksValid) RebuildTicks();
            return _activeStart[window];
        }

        public int ActiveEndTick(int window)
        {
            if (!_ticksValid) RebuildTicks();
            return _activeEnd[window];
        }

        /// <summary>True when <paramref name="localTick"/> lies in some active window [start, end); the first match wins.</summary>
        public bool IsActiveAt(int localTick, out int windowIndex)
        {
            if (!_ticksValid) RebuildTicks();
            for (int i = 0; i < _activeStart.Length; i++)
            {
                if (localTick >= _activeStart[i] && localTick < _activeEnd[i]) { windowIndex = i; return true; }
            }
            windowIndex = -1;
            return false;
        }

        public bool IsAnyWindowActiveAt(int localTick)
        {
            int w;
            return IsActiveAt(localTick, out w);
        }

        /// <summary>Union of the cancel masks whose window contains the tick.</summary>
        public CancelMask CancelAllowedAt(int localTick)
        {
            if (!_ticksValid) RebuildTicks();
            CancelMask m = CancelMask.None;
            for (int i = 0; i < _cancelStart.Length; i++)
            {
                if (localTick >= _cancelStart[i] && localTick < _cancelEnd[i]) m |= cancelWindows[i].allowed;
            }
            return m;
        }

        public bool HasHyperarmorAt(int localTick, InterruptClass against)
        {
            if (!_ticksValid) RebuildTicks();
            for (int i = 0; i < _armorStart.Length; i++)
            {
                if (localTick >= _armorStart[i] && localTick < _armorEnd[i] && against <= hyperarmorWindows[i].resists) return true;
            }
            return false;
        }

        public bool IsInvulnerableAt(int localTick)
        {
            if (!_ticksValid) RebuildTicks();
            for (int i = 0; i < _invStart.Length; i++)
            {
                if (localTick >= _invStart[i] && localTick < _invEnd[i]) return true;
            }
            return false;
        }

        public bool InComboWindow(int localTick)
        {
            if (!_ticksValid) RebuildTicks();
            return HasComboWindow && localTick >= _ticks.ComboStart && localTick < _ticks.ComboEnd;
        }

        public bool InTrackingWindow(int localTick)
        {
            if (!_ticksValid) RebuildTicks();
            return localTick >= _ticks.TrackingStart && localTick < _ticks.TrackingEnd;
        }

        /// <summary>Charged releases: recovery scales from RecoveryEnd (threshold) to RecoveryEndMax (full charge).</summary>
        public int RecoveryEndTicksFor(float chargeFraction)
        {
            if (!_ticksValid) RebuildTicks();
            if (recoveryEndMax <= recoveryEnd) return _ticks.RecoveryEnd;
            if (chargeFraction < 0f) chargeFraction = 0f; else if (chargeFraction > 1f) chargeFraction = 1f;
            return Sim.TicksFromSeconds(recoveryEnd + (recoveryEndMax - recoveryEnd) * chargeFraction);
        }

        public float HealthDamageFor(float chargeFraction)
        {
            if (healthDamageMax <= 0f) return healthDamage;
            if (chargeFraction < 0f) chargeFraction = 0f; else if (chargeFraction > 1f) chargeFraction = 1f;
            return healthDamage + (healthDamageMax - healthDamage) * chargeFraction;
        }

        public float BreakDamageFor(float chargeFraction)
        {
            if (breakDamageMax <= 0f) return breakDamage;
            if (chargeFraction < 0f) chargeFraction = 0f; else if (chargeFraction > 1f) chargeFraction = 1f;
            return breakDamage + (breakDamageMax - breakDamage) * chargeFraction;
        }

        /// <summary>Charge fraction for a hold time: 0 at the threshold, 1 at full charge (A3 §1.2 ChargeHold).</summary>
        public float ChargeFractionForHold(int heldTicks)
        {
            if (!_ticksValid) RebuildTicks();
            int span = _ticks.FullCharge - _ticks.ChargeThreshold;
            if (span <= 0) return heldTicks >= _ticks.FullCharge ? 1f : 0f;
            float f = (heldTicks - _ticks.ChargeThreshold) / (float)span;
            if (f < 0f) return 0f;
            return f > 1f ? 1f : f;
        }

        private void RebuildTicks()
        {
            _ticks.WindUpEnd = Sim.TicksFromSeconds(windUpEnd);
            _ticks.TrackingStart = Sim.TicksFromSeconds(trackingStart);
            _ticks.TrackingEnd = Sim.TicksFromSeconds(trackingEnd);
            _ticks.RecoveryEnd = Sim.TicksFromSeconds(recoveryEnd);
            _ticks.RecoveryEndMax = Sim.TicksFromSeconds(recoveryEndMax > recoveryEnd ? recoveryEndMax : recoveryEnd);
            _ticks.ComboStart = Sim.TicksFromSeconds(comboWindowStart);
            _ticks.ComboEnd = Sim.TicksFromSeconds(comboWindowEnd);
            _ticks.BranchAt = Sim.TicksFromSeconds(branchAt);
            _ticks.ChargeThreshold = Sim.TicksFromSeconds(chargeThreshold);
            _ticks.FullCharge = Sim.TicksFromSeconds(fullCharge);
            _ticks.EntryBlend = Sim.TicksFromSeconds(entryBlend);
            _activeStart = Resize(_activeStart, activeWindows.Length);
            _activeEnd = Resize(_activeEnd, activeWindows.Length);
            int first = int.MaxValue, last = 0;
            for (int i = 0; i < activeWindows.Length; i++)
            {
                _activeStart[i] = Sim.TicksFromSeconds(activeWindows[i].start);
                _activeEnd[i] = Sim.TicksFromSeconds(activeWindows[i].end);
                if (_activeStart[i] < first) first = _activeStart[i];
                if (_activeEnd[i] > last) last = _activeEnd[i];
            }
            _ticks.FirstActiveStart = activeWindows.Length == 0 ? 0 : first;
            _ticks.LastActiveEnd = last;
            _cancelStart = Resize(_cancelStart, cancelWindows.Length);
            _cancelEnd = Resize(_cancelEnd, cancelWindows.Length);
            for (int i = 0; i < cancelWindows.Length; i++)
            {
                _cancelStart[i] = Sim.TicksFromSeconds(cancelWindows[i].start);
                _cancelEnd[i] = Sim.TicksFromSeconds(cancelWindows[i].end);
            }
            _armorStart = Resize(_armorStart, hyperarmorWindows.Length);
            _armorEnd = Resize(_armorEnd, hyperarmorWindows.Length);
            for (int i = 0; i < hyperarmorWindows.Length; i++)
            {
                _armorStart[i] = Sim.TicksFromSeconds(hyperarmorWindows[i].start);
                _armorEnd[i] = Sim.TicksFromSeconds(hyperarmorWindows[i].end);
            }
            _invStart = Resize(_invStart, invulnerabilityWindows.Length);
            _invEnd = Resize(_invEnd, invulnerabilityWindows.Length);
            for (int i = 0; i < invulnerabilityWindows.Length; i++)
            {
                _invStart[i] = Sim.TicksFromSeconds(invulnerabilityWindows[i].start);
                _invEnd[i] = Sim.TicksFromSeconds(invulnerabilityWindows[i].end);
            }
            _ticksValid = true;
        }

        private static int[] Resize(int[] arr, int n)
        {
            return arr.Length == n ? arr : new int[n];
        }

        private void OnValidate()
        {
            _ticksValid = false;
            _hashValid = false;
        }

        private void OnEnable()
        {
            _ticksValid = false;
            _hashValid = false;
        }

        /// <summary>FNV-1a 32-bit over the UTF-16 code units of the id; the project-wide attack id hash.</summary>
        public static int HashId(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            uint h = 2166136261u;
            for (int i = 0; i < s.Length; i++)
            {
                h ^= s[i];
                h *= 16777619u;
            }
            return (int)h;
        }

        // ---------------------------------------------------------------- authoring

        /// <summary>Copies a catalog row into the asset (data generator, EditMode tests, boss data tooling). Hit shapes are set separately.</summary>
        public void Apply(CatalogAttack row)
        {
            id = row.id ?? "";
            displayName = row.name ?? "";
            debugName = string.IsNullOrEmpty(row.debugName) ? (row.id ?? "").ToUpperInvariant() : row.debugName;
            owner = CatalogParse.Enum(row.owner, AttackOwner.Player);
            bossId = row.bossId ?? "";
            weapon = CatalogParse.WeaponId(row.weapon);
            category = CatalogParse.Enum(row.category, AttackCategory.Boss);
            clipName = row.clip ?? "";
            expectedClipLength = row.expectedClipLength;
            expectedClipHash = row.expectedClipHash ?? "";
            entryBlend = row.entryBlend;
            windUpEnd = row.windUpEnd;
            trackingStart = row.trackingStart;
            trackingEnd = row.trackingEnd;
            correctionCapDegrees = row.correctionCap;
            sweepTracking = row.sweepTracking;
            CatalogWindow[] act = row.active ?? Array.Empty<CatalogWindow>();
            activeWindows = new HitWindow[act.Length];
            for (int i = 0; i < act.Length; i++)
            {
                activeWindows[i] = new HitWindow
                {
                    start = act[i].start,
                    end = act[i].end,
                    shapeSetIndex = act[i].shapeSet,
                    damageScale = act[i].damageScale > 0f ? act[i].damageScale : 1f,
                    breakScale = act[i].breakScale > 0f ? act[i].breakScale : 1f,
                    newInstance = act[i].newInstance,
                    skipTargetsHitByParent = act[i].skipIfParentHit,
                };
            }
            recoveryEnd = row.recoveryEnd;
            recoveryEndMax = row.recoveryEndMax;
            CatalogCancel[] can = row.cancels ?? Array.Empty<CatalogCancel>();
            cancelWindows = new CancelWindow[can.Length];
            for (int i = 0; i < can.Length; i++)
            {
                cancelWindows[i] = new CancelWindow { start = can[i].start, end = can[i].end, allowed = CatalogParse.CancelMask(can[i].allowed) };
            }
            hyperarmorWindows = ToTickWindows(row.hyperarmor);
            invulnerabilityWindows = ToTickWindows(row.invulnerability);
            comboWindowStart = row.comboStart;
            comboWindowEnd = row.comboEnd;
            chargeThreshold = row.chargeThreshold;
            fullCharge = row.fullCharge;
            branchAt = row.branchAt;
            motion = new MotionSpec { forwardMetres = row.motion.forward, lateralMetres = row.motion.lateral, start = row.motion.start, end = row.motion.end };
            turnRateDegPerSec = row.turnRate;
            stopsAtArenaSolid = !row.mayClipArenaEdges;
            maxSweepStepMetres = row.maxSweepStep;
            arc = new ProceduralArc
            {
                kind = CatalogParse.Enum(row.arc.kind, ArcKind.None),
                startYaw = row.arc.startYaw, endYaw = row.arc.endYaw, startPitch = row.arc.startPitch, endPitch = row.arc.endPitch,
                gripHeight = row.arc.gripHeight, reachScale = row.arc.reachScale > 0f ? row.arc.reachScale : 1f, radialMetres = row.arc.radialMetres,
            };
            healthDamage = row.damage;
            healthDamageMax = row.damageMax;
            breakDamage = row.breakDamage;
            breakDamageMax = row.breakDamageMax;
            guardPressure = row.guardPressure;
            perfectGuardBreakDamage = row.perfectGuardBreak;
            guardPierceFraction = row.guardPierce;
            guardDamageClass = CatalogParse.Enum(row.guardDamageClass, GuardDamageClass.None);
            knockback = new KnockbackData
            {
                metres = row.knockback.metres, seconds = row.knockback.seconds,
                direction = CatalogParse.Enum(row.knockback.direction, KnockbackDirection.AwayFromAttacker),
                authored = new Vector3(row.knockback.authoredX, 0f, row.knockback.authoredZ),
            };
            interruptClass = CatalogParse.Enum(row.interruptClass, InterruptClass.Light);
            damageClass = CatalogParse.Enum(row.damageClass, DamageClass.Low);
            punishClass = CatalogParse.Enum(row.punishClass, PunishClass.None);
            hitStopSeconds = row.hitStop;
            cameraImpulse = row.impulse;
            impulseCategory = (byte)(row.impulseCategory < 0 ? 0 : (row.impulseCategory > 5 ? 5 : row.impulseCategory));
            deflectable = CatalogParse.Enum(row.deflectable, DeflectableBy.None);
            guardable = !row.unguardable;
            dodgeOnly = row.dodgeOnly;
            piercesPostHitProtection = row.piercesPostHit;
            onePerTargetPerInstance = !row.allowRepeatHitsPerTarget;
            contactBands = row.bands.IsAuthored ? row.bands.ToRule() : ContactBandRule.Uniform;
            staminaCost = row.stamina;
            tollCost = row.toll;
            audioCues = ToCues(row.audio);
            vfxCues = ToCues(row.vfx);
            accessibilityCueId = row.accessibilityCue ?? "";
            contactSocketIds = row.contactSockets ?? Array.Empty<string>();
            qaTags = row.qaTags ?? Array.Empty<string>();
            notes = row.notes ?? "";
            _ticksValid = false;
            _hashValid = false;
        }

        /// <summary>Editor baker / synthesizer entry: replaces the track and the clip binding facts (V-1/V-2 inputs).</summary>
        public void SetHitShapes(HitShapeTrack track, float clipLength, string clipHash)
        {
            hitShapes = track ?? new HitShapeTrack();
            expectedClipLength = clipLength;
            expectedClipHash = clipHash ?? "";
        }

        private static TickWindow[] ToTickWindows(CatalogArmor[] src)
        {
            if (src == null) return Array.Empty<TickWindow>();
            TickWindow[] w = new TickWindow[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                w[i] = new TickWindow { start = src[i].start, end = src[i].end, resists = CatalogParse.Enum(src[i].resists, InterruptClass.Light) };
            }
            return w;
        }

        private static PresentationCue[] ToCues(CatalogCue[] src)
        {
            if (src == null) return Array.Empty<PresentationCue>();
            PresentationCue[] c = new PresentationCue[src.Length];
            for (int i = 0; i < src.Length; i++) c[i] = new PresentationCue { time = src[i].time, cueId = src[i].cue ?? "" };
            return c;
        }
    }
}
