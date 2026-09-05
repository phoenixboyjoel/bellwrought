// Bellwrought.Contracts — the single declaration file for every presentation event (SHARED_CONTRACTS §6).
// Immutable readonly structs; published by combat truth, consumed by UI/audio/VFX/camera/stats/capture.
// This file is the index: if an event is not declared here, it does not exist.
using System;
using UnityEngine;

namespace Bellwrought
{
    public interface ICombatEvent
    {
        long Tick { get; }
    }

    /// <summary>Subscribe side (presentation). Studio event-bus pattern: disposable handles, snapshot iteration, per-handler try/catch.</summary>
    public interface IPresentationEventSource
    {
        IDisposable Subscribe<T>(Action<T> handler) where T : struct, ICombatEvent;
        int HandlerCount<T>() where T : struct, ICombatEvent;
    }

    /// <summary>Publish side (combat truth). Publishing while handlers run is queued, never recursive.</summary>
    public interface IPresentationEventPublisher
    {
        void Publish<T>(in T evt) where T : struct, ICombatEvent;
    }

    // ---------------------------------------------------------------- contact and outcomes

    /// <summary>Emitted the instant a hit request is registered; presentation keys contact FX on this (outcome may finalize 2 ticks later).</summary>
    public readonly struct HitContact : ICombatEvent
    {
        public long Tick { get; }
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker, Target;
        public readonly Vector3 Point, Normal;
        public readonly SurfaceFamily Surface;
        public readonly ContactBand Band;
        public readonly float TickFraction;
        public HitContact(long tick, AttackInstanceId instance, CombatantId attacker, CombatantId target, Vector3 point, Vector3 normal, SurfaceFamily surface, ContactBand band, float tickFraction)
        { Tick = tick; Instance = instance; Attacker = attacker; Target = target; Point = point; Normal = normal; Surface = surface; Band = band; TickFraction = tickFraction; }
    }

    public readonly struct HitLanded : ICombatEvent
    {
        public long Tick { get; }
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker, Target;
        public readonly int AttackIdHash;
        public readonly float HealthDamage, BreakDamage;
        public readonly HurtZone Zone;
        public readonly SurfaceFamily Surface;
        public readonly Vector3 Point, Normal;
        public readonly ReactionKind Reaction;
        public readonly InterruptClass Severity;
        public readonly float HitStopRequested, ImpulseRequested;
        public HitLanded(long tick, AttackInstanceId instance, CombatantId attacker, CombatantId target, int attackIdHash, float healthDamage, float breakDamage, HurtZone zone, SurfaceFamily surface, Vector3 point, Vector3 normal, ReactionKind reaction, InterruptClass severity, float hitStopRequested, float impulseRequested)
        { Tick = tick; Instance = instance; Attacker = attacker; Target = target; AttackIdHash = attackIdHash; HealthDamage = healthDamage; BreakDamage = breakDamage; Zone = zone; Surface = surface; Point = point; Normal = normal; Reaction = reaction; Severity = severity; HitStopRequested = hitStopRequested; ImpulseRequested = impulseRequested; }
    }

    /// <summary>A request that produced no damage (analyzer MISS_THROUGH reasons). No presentation FX except through Dodged.</summary>
    public readonly struct HitRejected : ICombatEvent
    {
        public long Tick { get; }
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker, Target;
        public readonly DamageReason Reason;
        public HitRejected(long tick, AttackInstanceId instance, CombatantId attacker, CombatantId target, DamageReason reason)
        { Tick = tick; Instance = instance; Attacker = attacker; Target = target; Reason = reason; }
    }

    public readonly struct Guarded : ICombatEvent
    {
        public long Tick { get; }
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker, Target;
        public readonly float HealthDamage, StaminaDamage;
        public readonly Vector3 Point;
        public readonly bool CounterWindowOpened;
        public Guarded(long tick, AttackInstanceId instance, CombatantId attacker, CombatantId target, float healthDamage, float staminaDamage, Vector3 point, bool counterWindowOpened)
        { Tick = tick; Instance = instance; Attacker = attacker; Target = target; HealthDamage = healthDamage; StaminaDamage = staminaDamage; Point = point; CounterWindowOpened = counterWindowOpened; }
    }

    public readonly struct PerfectGuarded : ICombatEvent
    {
        public long Tick { get; }
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker, Target;
        public readonly float StaminaCost, BreakDealt, TollGained;
        public readonly bool ProjectileRedirected;
        public readonly Vector3 Point;
        public PerfectGuarded(long tick, AttackInstanceId instance, CombatantId attacker, CombatantId target, float staminaCost, float breakDealt, float tollGained, bool projectileRedirected, Vector3 point)
        { Tick = tick; Instance = instance; Attacker = attacker; Target = target; StaminaCost = staminaCost; BreakDealt = breakDealt; TollGained = tollGained; ProjectileRedirected = projectileRedirected; Point = point; }
    }

    public readonly struct GuardBroken : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Target;
        public readonly AttackInstanceId ByInstance;
        public GuardBroken(long tick, CombatantId target, AttackInstanceId byInstance) { Tick = tick; Target = target; ByInstance = byInstance; }
    }

    /// <summary>IFrame = true is a "clean dodge" (Toll +6 follow-up window); false is a close call.</summary>
    public readonly struct Dodged : ICombatEvent
    {
        public long Tick { get; }
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Target;
        public readonly bool IFrame;
        public readonly float ClosestDistance;
        public Dodged(long tick, AttackInstanceId instance, CombatantId target, bool iFrame, float closestDistance)
        { Tick = tick; Instance = instance; Target = target; IFrame = iFrame; ClosestDistance = closestDistance; }
    }

    // ---------------------------------------------------------------- resources

    public readonly struct BreakOccurred : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly float PunishSeconds;
        public readonly AttackInstanceId ByInstance;
        public BreakOccurred(long tick, CombatantId boss, float punishSeconds, AttackInstanceId byInstance) { Tick = tick; Boss = boss; PunishSeconds = punishSeconds; ByInstance = byInstance; }
    }

    /// <summary>The RiposteWindow closed (boss begins its get-up); presentation ends Break-state visuals here.</summary>
    public readonly struct BreakEnded : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly float PunishSecondsUsed;
        public BreakEnded(long tick, CombatantId boss, float punishSecondsUsed) { Tick = tick; Boss = boss; PunishSecondsUsed = punishSecondsUsed; }
    }

    public readonly struct BreakMeterChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly float Value, Threshold;
        public readonly bool FirstMeaningful;
        public BreakMeterChanged(long tick, CombatantId boss, float value, float threshold, bool firstMeaningful) { Tick = tick; Boss = boss; Value = value; Threshold = threshold; FirstMeaningful = firstMeaningful; }
    }

    public readonly struct TollChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly float Previous, Current;
        public readonly TollSource Source;
        /// <summary>0 when no threshold crossed; else 25/50/75/100.</summary>
        public readonly int ThresholdCrossed;
        public TollChanged(long tick, float previous, float current, TollSource source, int thresholdCrossed) { Tick = tick; Previous = previous; Current = current; Source = source; ThresholdCrossed = thresholdCrossed; }
    }

    public readonly struct StaminaChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Owner;
        public readonly float Previous, Current;
        public readonly StaminaSource Source;
        public readonly bool Exhausted;
        public StaminaChanged(long tick, CombatantId owner, float previous, float current, StaminaSource source, bool exhausted) { Tick = tick; Owner = owner; Previous = previous; Current = current; Source = source; Exhausted = exhausted; }
    }

    public readonly struct HealthChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Owner;
        public readonly float Previous, Current;
        public readonly HealthSource Source;
        public HealthChanged(long tick, CombatantId owner, float previous, float current, HealthSource source) { Tick = tick; Owner = owner; Previous = previous; Current = current; Source = source; }
    }

    public readonly struct Died : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Victim, Killer;
        public readonly int AttackIdHash;
        public Died(long tick, CombatantId victim, CombatantId killer, int attackIdHash) { Tick = tick; Victim = victim; Killer = killer; AttackIdHash = attackIdHash; }
    }

    // ---------------------------------------------------------------- player

    public readonly struct PlayerStateChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly PlayerState From, To;
        public readonly int AttackIdHash;
        public readonly AttackInstanceId Instance;
        public readonly Vector3 Direction;
        public PlayerStateChanged(long tick, PlayerState from, PlayerState to, int attackIdHash, AttackInstanceId instance, Vector3 direction) { Tick = tick; From = from; To = to; AttackIdHash = attackIdHash; Instance = instance; Direction = direction; }
    }

    public readonly struct AttackStarted : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Attacker;
        public readonly int AttackIdHash;
        public readonly AttackInstanceId Instance;
        public readonly float ChargeFraction;
        public AttackStarted(long tick, CombatantId attacker, int attackIdHash, AttackInstanceId instance, float chargeFraction) { Tick = tick; Attacker = attacker; AttackIdHash = attackIdHash; Instance = instance; ChargeFraction = chargeFraction; }
    }

    public readonly struct ActionAccepted : ICombatEvent
    {
        public long Tick { get; }
        public readonly PlayerAction Action;
        public readonly long PressTick;
        public readonly float StaminaCommitted;
        public ActionAccepted(long tick, PlayerAction action, long pressTick, float staminaCommitted) { Tick = tick; Action = action; PressTick = pressTick; StaminaCommitted = staminaCommitted; }
    }

    public readonly struct ActionRefused : ICombatEvent
    {
        public long Tick { get; }
        public readonly PlayerAction Action;
        public readonly RefusalReason Reason;
        public ActionRefused(long tick, PlayerAction action, RefusalReason reason) { Tick = tick; Action = action; Reason = reason; }
    }

    public readonly struct WeaponArtStarted : ICombatEvent
    {
        public long Tick { get; }
        public readonly WeaponId Weapon;
        public readonly int Part;
        public WeaponArtStarted(long tick, WeaponId weapon, int part) { Tick = tick; Weapon = weapon; Part = part; }
    }

    public readonly struct WeaponArtResolved : ICombatEvent
    {
        public long Tick { get; }
        public readonly WeaponId Weapon;
        public readonly WeaponArtResult Result;
        public WeaponArtResolved(long tick, WeaponId weapon, WeaponArtResult result) { Tick = tick; Weapon = weapon; Result = result; }
    }

    public readonly struct PhialEvent : ICombatEvent
    {
        public long Tick { get; }
        public readonly PhialPhase Phase;
        public readonly int ChargesLeft;
        public readonly float Healed;
        public PhialEvent(long tick, PhialPhase phase, int chargesLeft, float healed) { Tick = tick; Phase = phase; ChargesLeft = chargesLeft; Healed = healed; }
    }

    public readonly struct LockChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Target;
        public readonly bool Locked;
        public readonly LockChangeReason Reason;
        public LockChanged(long tick, CombatantId target, bool locked, LockChangeReason reason) { Tick = tick; Target = target; Locked = locked; Reason = reason; }
    }

    public readonly struct HitStopRequested : ICombatEvent
    {
        public long Tick { get; }
        public readonly float Seconds;
        public readonly byte Severity;
        public HitStopRequested(long tick, float seconds, byte severity) { Tick = tick; Seconds = seconds; Severity = severity; }
    }

    /// <summary>Category: 0 light hit, 1 heavy hit, 2 perfect guard, 3 Break, 4 Weapon Art, 5 boss phase (budget §24.8).</summary>
    public readonly struct CameraImpulseRequested : ICombatEvent
    {
        public long Tick { get; }
        public readonly float Trauma;
        public readonly Vector3 Direction;
        public readonly byte Category;
        public CameraImpulseRequested(long tick, float trauma, Vector3 direction, byte category) { Tick = tick; Trauma = trauma; Direction = direction; Category = category; }
    }

    public readonly struct BodyOverlapPersisting : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss, Player;
        public readonly float Seconds;
        public BodyOverlapPersisting(long tick, CombatantId boss, CombatantId player, float seconds) { Tick = tick; Boss = boss; Player = player; Seconds = seconds; }
    }

    /// <summary>THE BELL DOES NOT ANSWER.</summary>
    public readonly struct DeathScreenRequested : ICombatEvent
    {
        public long Tick { get; }
        public readonly int PhaseReached;
        public readonly int CauseAttackIdHash;
        public DeathScreenRequested(long tick, int phaseReached, int causeAttackIdHash) { Tick = tick; PhaseReached = phaseReached; CauseAttackIdHash = causeAttackIdHash; }
    }

    public readonly struct VictoryResolved : ICombatEvent
    {
        public long Tick { get; }
        public readonly string BossId;
        public readonly bool Practice;
        public readonly float Seconds, DamageTaken;
        public readonly int PhialsUsed, Breaks, PerfectGuards;
        public VictoryResolved(long tick, string bossId, bool practice, float seconds, float damageTaken, int phialsUsed, int breaks, int perfectGuards)
        { Tick = tick; BossId = bossId; Practice = practice; Seconds = seconds; DamageTaken = damageTaken; PhialsUsed = phialsUsed; Breaks = breaks; PerfectGuards = perfectGuards; }
    }

    // ---------------------------------------------------------------- hitboxes and bosses

    public readonly struct HitboxActivated : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Owner;
        public readonly int AttackIdHash;
        public readonly AttackInstanceId Instance;
        public readonly Capsule Shape;
        public HitboxActivated(long tick, CombatantId owner, int attackIdHash, AttackInstanceId instance, Capsule shape) { Tick = tick; Owner = owner; AttackIdHash = attackIdHash; Instance = instance; Shape = shape; }
    }

    public readonly struct HitboxDeactivated : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Owner;
        public readonly AttackInstanceId Instance;
        public HitboxDeactivated(long tick, CombatantId owner, AttackInstanceId instance) { Tick = tick; Owner = owner; Instance = instance; }
    }

    /// <summary>Emitted at tell start with the branch already frozen (A4 §3.2, CR-9).</summary>
    public readonly struct TelegraphStarted : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly int AttackIdHash;
        public readonly long BranchSelectedTick;
        public readonly string CueId;
        public readonly Vector3 WorldPos;
        public readonly AccessibilityTag Tag;
        public readonly CueSeverity Severity;
        public TelegraphStarted(long tick, CombatantId boss, int attackIdHash, long branchSelectedTick, string cueId, Vector3 worldPos, AccessibilityTag tag, CueSeverity severity)
        { Tick = tick; Boss = boss; AttackIdHash = attackIdHash; BranchSelectedTick = branchSelectedTick; CueId = cueId; WorldPos = worldPos; Tag = tag; Severity = severity; }
    }

    public readonly struct BossStateChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly BossState From, To;
        public readonly StaggerKind Stagger;
        public BossStateChanged(long tick, CombatantId boss, BossState from, BossState to, StaggerKind stagger) { Tick = tick; Boss = boss; From = from; To = to; Stagger = stagger; }
    }

    public readonly struct PhaseThresholdReached : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly int NextPhase;
        public PhaseThresholdReached(long tick, CombatantId boss, int nextPhase) { Tick = tick; Boss = boss; NextPhase = nextPhase; }
    }

    public readonly struct PhaseTransitionStarted : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly int Phase;
        public readonly bool FirstView;
        public PhaseTransitionStarted(long tick, CombatantId boss, int phase, bool firstView) { Tick = tick; Boss = boss; Phase = phase; FirstView = firstView; }
    }

    public readonly struct PhaseTransitionEnded : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly int Phase;
        public readonly bool Skipped;
        public PhaseTransitionEnded(long tick, CombatantId boss, int phase, bool skipped) { Tick = tick; Boss = boss; Phase = phase; Skipped = skipped; }
    }

    /// <summary>Boss audio cue with caption support (§23.9 "captions identify offscreen boss sounds").</summary>
    public readonly struct BossAudioCue : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Boss;
        public readonly string CueId;
        public readonly Vector3 WorldPos;
        public readonly bool IsOffscreen;
        public readonly string CaptionKey;
        public readonly CueSeverity Severity;
        public BossAudioCue(long tick, CombatantId boss, string cueId, Vector3 worldPos, bool isOffscreen, string captionKey, CueSeverity severity)
        { Tick = tick; Boss = boss; CueId = cueId; WorldPos = worldPos; IsOffscreen = isOffscreen; CaptionKey = captionKey; Severity = severity; }
    }

    public readonly struct TokenHandoff : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId From, To;
        public readonly float SinceLastHandoff;
        public TokenHandoff(long tick, CombatantId from, CombatantId to, float sinceLastHandoff) { Tick = tick; From = from; To = to; SinceLastHandoff = sinceLastHandoff; }
    }

    public readonly struct ProjectileSpawned : ICombatEvent
    {
        public long Tick { get; }
        public readonly int ProjectileId;
        public readonly CombatantId Owner;
        public readonly AttackInstanceId Instance;
        public readonly int LiveCount;
        public ProjectileSpawned(long tick, int projectileId, CombatantId owner, AttackInstanceId instance, int liveCount) { Tick = tick; ProjectileId = projectileId; Owner = owner; Instance = instance; LiveCount = liveCount; }
    }

    public readonly struct ProjectileDespawned : ICombatEvent
    {
        public long Tick { get; }
        public readonly int ProjectileId;
        public readonly int LiveCount;
        public ProjectileDespawned(long tick, int projectileId, int liveCount) { Tick = tick; ProjectileId = projectileId; LiveCount = liveCount; }
    }

    // ---------------------------------------------------------------- flow and presentation

    public readonly struct ControlLock : ICombatEvent
    {
        public long Tick { get; }
        public readonly ControlLockReason Reason;
        public ControlLock(long tick, ControlLockReason reason) { Tick = tick; Reason = reason; }
    }

    public readonly struct ControlReturn : ICombatEvent
    {
        public long Tick { get; }
        public readonly ControlLockReason Reason;
        public ControlReturn(long tick, ControlLockReason reason) { Tick = tick; Reason = reason; }
    }

    public readonly struct GlyphSetChanged : ICombatEvent
    {
        public long Tick { get; }
        public readonly string ControlScheme;
        public GlyphSetChanged(long tick, string controlScheme) { Tick = tick; ControlScheme = controlScheme; }
    }

    public readonly struct SceneFlow : ICombatEvent
    {
        public long Tick { get; }
        public readonly SceneFlowKind Kind;
        public readonly string SceneName;
        public SceneFlow(long tick, SceneFlowKind kind, string sceneName) { Tick = tick; Kind = kind; SceneName = sceneName; }
    }

    // ---------------------------------------------------------------- settings and animation cues (D-019)

    /// <summary>Published by SettingsService after a settings apply; subscribers read the new values from SettingsService.Current.</summary>
    public readonly struct SettingsChanged : ICombatEvent
    {
        public long Tick { get; }
        /// <summary>Sections whose values differ from the previously applied settings.</summary>
        public readonly SettingsSection Sections;
        /// <summary>Monotonic apply counter (1 on the boot load), so late subscribers can detect a missed change.</summary>
        public readonly int Revision;
        public SettingsChanged(long tick, SettingsSection sections, int revision) { Tick = tick; Sections = sections; Revision = revision; }
    }

    /// <summary>
    /// Published by the player at every state entry with the clip the state plays, so Presentation drives the Animator from the bus
    /// without referencing Player (weapon-specific clips included). DurationTicks is 0 for looping/untimed states.
    /// </summary>
    public readonly struct PlayerAnimationCue : ICombatEvent
    {
        public long Tick { get; }
        public readonly CombatantId Owner;
        public readonly PlayerState State;
        public readonly string ClipName;
        public readonly int DurationTicks;
        public readonly bool Loop;
        public PlayerAnimationCue(long tick, CombatantId owner, PlayerState state, string clipName, int durationTicks, bool loop)
        {
            Tick = tick; Owner = owner; State = state; ClipName = clipName; DurationTicks = durationTicks; Loop = loop;
        }
    }
}
