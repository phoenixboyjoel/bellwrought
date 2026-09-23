// Bellwrought.Presentation — maps presentation events to pooled VFX (SHARED_CONTRACTS §6: contact FX on HitContact,
// outcome FX on HitLanded/Guarded/PerfectGuarded). Never requests hit-stop or camera impulse: those are combat truth
// (resolver) and the camera budget service (B3). Positions come from the event or a read-only sim position.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CombatVfxBinder : MonoBehaviour, IFloorCueFacing
    {
        [SerializeField] private PresentationContext context;
        [SerializeField] private VfxPoolService pools;

        [Header("Floor cues (Wave J / J2)")]
        [Tooltip("Left empty on purpose: the binder CREATES the surface at OnEnable. A serialized reference would be null in every scene that was generated before this field existed, which is exactly how the floor cue came to be authored and invisible.")]
        [SerializeField] private FloorCueSurface floorCueSurface;
        [SerializeField] private FloorCueTable floorCueTable = new FloorCueTable();

        [Header("Heavy-contact gate (Wave H; see OnLanded)")]
        [Tooltip("Applied Break damage at which a contact stops being a tap. Morrowfang: BreakRecoveryPerSecond = 30 (§16.4).")]
        [SerializeField] private float joltBreakDamage = VictimReaction.JoltBreakDamage;
        [Tooltip("Applied Break damage at which the cue reaches its authored ceiling. Morrowfang: 30/s x 3.2 s = 96 (§16.4).")]
        [SerializeField] private float staggerBreakDamage = VictimReaction.StaggerBreakDamage;

        /// <summary>Heavy contacts spawned since OnEnable — the count the lab measured at 1-in-11 before Wave H.</summary>
        public int HeavyContacts { get; private set; }

        private IDisposable[] _subs;
        private FloorCueDirector _floorCues;
        private CombatantId _playerId;
        private CombatantId _targetId;
        private Vector3 _lastTargetContact;
        // The broken ring held on the boss for the whole riposte window (critic defect 6: the burst faded at the tick
        // the 2.4 s window OPENED and nothing marked the boss as broken for the rest of it).
        private VfxCue _breakRing;

        public bool BreakRingHeld => _breakRing != null;

        public VfxPoolService Pools => pools;

        /// <summary>The floor-cue surface this binder owns; created at OnEnable, never scene-wired.</summary>
        public FloorCueSurface FloorCues => floorCueSurface;
        /// <summary>The floor-cue director, for evidence and for tests. Null before OnEnable.</summary>
        public FloorCueDirector FloorCueDirector => _floorCues;

        /// <summary>IFloorCueFacing: the boss's own yaw, which is the only thing the shard lanes need and no event carries.</summary>
        public float YawDegrees
        {
            get
            {
                ICombatant t = context != null ? context.Target : null;
                return t != null ? t.FacingYawDegrees : 0f;
            }
        }

        private void OnEnable()
        {
            HeavyContacts = 0;
            if (context == null || context.Events == null || pools == null) return;
            _playerId = context.PlayerId;
            _targetId = context.TargetId;
            IPresentationEventSource ev = context.Events;
            _subs = new IDisposable[]
            {
                ev.Subscribe<HitContact>(OnContact),
                ev.Subscribe<HitLanded>(OnLanded),
                ev.Subscribe<Guarded>(OnGuarded),
                ev.Subscribe<PerfectGuarded>(OnPerfect),
                ev.Subscribe<Dodged>(OnDodged),
                ev.Subscribe<BreakOccurred>(OnBreak),
                ev.Subscribe<BreakEnded>(OnBreakEnded),
                ev.Subscribe<TollChanged>(OnToll),
                ev.Subscribe<PhialEvent>(OnPhial),
                ev.Subscribe<WeaponArtStarted>(OnArt),
                ev.Subscribe<PlayerStateChanged>(OnPlayerState),
                ev.Subscribe<TelegraphStarted>(OnTelegraph),
            };
            EnsureFloorCues(ev);
        }

        /// <summary>
        /// Builds the floor-cue surface and its director. The surface is CREATED, not looked up and not serialized:
        /// every scene in the repo was generated before it existed, so a serialized reference would be null in all of
        /// them and the ring would be invisible again — the same failure this lane is here to fix.
        /// </summary>
        private void EnsureFloorCues(IPresentationEventSource ev)
        {
            if (floorCueSurface == null)
            {
                GameObject go = new GameObject("FloorCues");
                go.transform.SetParent(transform, false);
                floorCueSurface = go.AddComponent<FloorCueSurface>();
            }
            floorCueSurface.EnsureBuilt();
            Material cue = FloorCueSurface.ResolveCueMaterial(pools != null ? pools.Library : null);
            floorCueSurface.Bind(cue, cue, pools != null ? pools.Accessibility : null);
            // A serialized field added after every scene in the repo was generated comes back EMPTY from those
            // scenes' YAML. Refusing to run on an empty table would reproduce the defect exactly, so an empty table
            // is refilled with the authored defaults rather than trusted.
            if (floorCueTable == null) floorCueTable = new FloorCueTable();
            if (floorCueTable.Count == 0) floorCueTable.SetRows(FloorCueTable.MorrowfangDefaults());
            if (_floorCues != null) _floorCues.Dispose();
            _floorCues = new FloorCueDirector(ev, floorCueTable, floorCueSurface, _targetId, this);
        }

        private void OnDisable()
        {
            if (_floorCues != null) { _floorCues.Dispose(); _floorCues = null; }
            if (floorCueSurface != null) floorCueSurface.ClearAll();
            if (_subs == null) return;
            for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
            _subs = null;
        }

        private bool IsPlayer(CombatantId id)
        {
            if (!_playerId.IsNone) return id == _playerId;
            if (!_targetId.IsNone) return id != _targetId;
            return true;
        }

        private bool TryPlayerPosition(out Vector3 pos)
        {
            ICombatant p = context.Player;
            if (p != null) { pos = p.SimPosition; return true; }
            pos = Vector3.zero;
            return false;
        }

        private Vector3 TargetPosition()
        {
            ICombatant t = context.Target;
            return t != null ? t.SimPosition : _lastTargetContact;
        }

        private void OnContact(HitContact e)
        {
            if (!IsPlayer(e.Target)) _lastTargetContact = e.Point;
            float intensity = e.Band == ContactBand.Blade || e.Band == ContactBand.Head ? 1f : 0.6f;
            pools.Spawn(VfxKind.ContactLight, e.Point, e.Normal, intensity, e.Tick);
        }

        /// <summary>
        /// WAVE H (lane H2, SOULSLIKE_SPEC §5.4). The shipped gate was `Severity >= Heavy || reaction is
        /// HeavyStagger/Knockdown`. A boss reaction is ALWAYS ReactionKind.None — BossHealth is hyperarmoured against
        /// every interrupt class — so the second half of that test was dead on every boss hit and the whole gate
        /// collapsed to `InterruptClass == Heavy`, which none of the three weapons' uncharged heavies reach. Measured
        /// in the lab: 11 hits, 1 ContactHeavy. `maul.heavy` (70 damage / 96 Break) threw the same ten sparks as a
        /// 15-Break glaive jab.
        ///
        /// It now gates on the same applied-Break ladder every other victim channel uses, and the cue's intensity
        /// varies continuously inside it. NO NEW PARTICLE SYSTEM AND NO RAISED EMITTER COUNT (SOULSLIKE_SPEC §11,
        /// D-016): VfxCue.Play scales the prefab's AUTHORED burst by Lerp(0.6, 1, intensity), so the ceiling is the
        /// 18 particles the ContactHeavy prefab already authors and the floor is 60% of it.
        /// </summary>
        private void OnLanded(HitLanded e)
        {
            VictimReactionTier tier = VictimReaction.TierFor(e.BreakDamage, e.HealthDamage, e.Severity,
                joltBreakDamage, staggerBreakDamage);
            // The gate is a SUPERSET of the shipped one: the InterruptClass and reaction clauses are kept so nothing
            // that used to spawn a heavy contact stops doing so, on any target.
            if (!VictimReaction.WantsHeavyContact(tier, e.Severity, e.Reaction)) return;
            float intensity = VictimReaction.HeavyContactIntensity(e.BreakDamage, joltBreakDamage, staggerBreakDamage);
            HeavyContacts++;
            pools.Spawn(VfxKind.ContactHeavy, e.Point, e.Normal, intensity, e.Tick);
        }

        private void OnGuarded(Guarded e)
        {
            pools.Spawn(VfxKind.GuardImpact, e.Point, Vector3.up, 1f, e.Tick);
        }

        private void OnPerfect(PerfectGuarded e)
        {
            pools.Spawn(VfxKind.PerfectGuardRing, e.Point, Vector3.up, 1f, e.Tick);
        }

        private void OnDodged(Dodged e)
        {
            // Deliberately empty: the dust is spawned from PlayerState.Dodge, which fires on EVERY dodge. Dodged only
            // fires when an incoming attack was beaten, and the practice effigy never attacks — which is why
            // vfx_DodgeDust never appeared once in the VFX ledger of any of the three captures.
        }

        private void OnBreak(BreakOccurred e)
        {
            Vector3 target = TargetPosition();
            pools.Spawn(VfxKind.BreakBurst, target + Vector3.up * 1.2f, Vector3.up, 1f, e.Tick);
            // ...and a ring that STAYS, marking the boss as broken until BreakEnded closes the punish window.
            if (_breakRing != null) _breakRing.End();
            _breakRing = pools.Spawn(VfxKind.BreakRing, target, Vector3.up, 1f, e.Tick);
        }

        private void OnBreakEnded(BreakEnded e)
        {
            if (_breakRing == null) return;
            _breakRing.End();
            _breakRing = null;
        }

        private void LateUpdate()
        {
            // Keep the held ring on the boss while it settles out of the stagger; drop the reference once the pool has
            // recycled the cue (a new Break must not steal someone else's live effect).
            if (_breakRing == null) return;
            if (!_breakRing.IsPlaying) { _breakRing = null; return; }
            _breakRing.transform.position = TargetPosition();
        }

        private void OnToll(TollChanged e)
        {
            if (e.ThresholdCrossed <= 0) return;
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.TollThreshold, pos, Vector3.up, e.ThresholdCrossed / 100f, e.Tick);
        }

        private void OnPhial(PhialEvent e)
        {
            if (e.Phase != PhialPhase.Applied) return;
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.PhialHeal, pos + Vector3.up * 1.6f, Vector3.up, 1f, e.Tick);
        }

        private void OnArt(WeaponArtStarted e)
        {
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.ArtCue, pos, Vector3.up, 1f, e.Tick);
        }

        private void OnPlayerState(PlayerStateChanged e)
        {
            Vector3 pos;
            switch (e.To)
            {
                case PlayerState.ChargeHold:
                    if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.ChargedCue, pos, Vector3.up, 1f, e.Tick);
                    break;
                case PlayerState.Dodge:
                    if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.DodgeDust, pos, Vector3.up, 0.8f, e.Tick);
                    break;
                case PlayerState.ArtMaulLand:
                    // The Funeral Drop's landing ring and sparks were centred ~0.7 m south-east of the landed feet
                    // because they were spawned from the last contact point. Spawn at the attacker's own root.
                    if (TryPlayerPosition(out pos))
                    {
                        pools.Spawn(VfxKind.ContactHeavy, pos, Vector3.up, 1f, e.Tick);
                        pools.Spawn(VfxKind.TelegraphRing, pos, Vector3.forward, 0.8f, e.Tick);
                    }
                    break;
            }
        }

        private void OnTelegraph(TelegraphStarted e)
        {
            // Handled by the floor-cue surface, which draws a mark the player can actually see AND, unlike this
            // pooled cue, keeps drawing the ring after the collar lands. Spawning both would put two rings of
            // different sizes under the same hound in the same second, which reads as two attacks.
            if (_floorCues != null && _floorCues.Handles(e.AttackIdHash)) return;

            Vector3 toPlayer = Vector3.forward;
            Vector3 playerPos;
            if (TryPlayerPosition(out playerPos))
            {
                toPlayer = playerPos - e.WorldPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 1e-4f) toPlayer = Vector3.forward;
            }
            if (e.Tag == AccessibilityTag.Undeflectable)
            {
                // Broken ring: 12 segments, 3 missing on the attacker's side (A5 §1.4) → the gap faces the boss, so +Z = -toPlayer.
                pools.Spawn(VfxKind.TelegraphBrokenRing, e.WorldPos, -toPlayer, 1f, e.Tick);
            }
            else if (e.Tag == AccessibilityTag.FloorRing || e.Tag == AccessibilityTag.FloorLane || e.Tag == AccessibilityTag.FloorStrip || e.Tag == AccessibilityTag.FloorScar)
            {
                pools.Spawn(VfxKind.TelegraphRing, e.WorldPos, toPlayer, 1f, e.Tick);
            }
        }

        public void Bind(PresentationContext ctx, VfxPoolService service)
        {
            context = ctx;
            pools = service;
            HeavyContacts = 0;
        }

        /// <summary>Generator seam: a warden with its own poise numbers gates its contact cue on its own ladder.</summary>
        public void SetHeavyContactLadder(float joltBreak, float staggerBreak)
        {
            if (joltBreak > 0f) joltBreakDamage = joltBreak;
            if (staggerBreak > 0f) staggerBreakDamage = staggerBreak;
        }
    }
}
