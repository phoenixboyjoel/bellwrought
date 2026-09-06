// Bellwrought.Presentation — maps presentation events to audio cues (A3 §12.4 / SHARED_CONTRACTS §6: contact cues key on
// HitContact, outcome cues on HitLanded/Guarded/PerfectGuarded). Cue ids are static strings so no event allocates.
//
// Fix wave 2 (critic defect 7). What the ledger used to show and what it shows now:
//   * "t75 swing_light (state), swing_light + impact.iron (landed)" — the swing whoosh RE-FIRED at contact, so every
//     landed hit played its whoosh twice. HitLanded now plays a per-weapon CONTACT BODY, never a swing.
//   * Every heavy landing played the LIGHT whoosh (t354 vigil, t366 maul, t355 glaive) because the branch tested
//     InterruptClass >= Heavy while heavies are Medium. The body family is chosen by the attack's ImpulseCategory
//     (0 light / 1 heavy / 4 Art — the only three the catalog uses), which is what the weight actually is.
//   * Zero-damage contacts "sounded like full hits". A hit that applied no health and no Break is silent here.
//   * Dodge, guard enter/exit, charge-ready, the Art cuts and equip were silent; Toll cues never fired. All present.
//
// ImpulseCategory reaches presentation on CameraImpulseRequested, which the resolver publishes immediately AFTER the
// HitLanded it belongs to. Rather than guess the weight from InterruptClass again, the landed hit is parked for the rest
// of the frame and emitted once the category is known (or at the end of the frame with the light body if no impulse
// followed, which is what a hit with zero admitted impulse is). The cue is stamped with the hit's own tick either way,
// so the ledger and the analyzer see no drift — see the shared-contract request for putting the category on HitLanded.
using System;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CombatAudioBinder : MonoBehaviour
    {
        // ---- cue ids (must match Tools/audio/synth_sfx.py manifest ids; the generator warns on any missing cue)
        public static readonly string[] ImpactBySurface =
        {
            "impact.flesh", "impact.iron", "impact.brass", "impact.glass", "impact.root", "impact.bone", "impact.wax", "impact.stone", "impact.cloth", "impact.mud",
        };
        public static readonly string[] SwingLightByWeapon = { "weapon.vigil.swing_light", "weapon.vigil.swing_light", "weapon.maul.swing_light", "weapon.glaive.swing_light" };
        /// <summary>The contact body, indexed by WeaponId. What the weapon sounds like when it lands, before the surface colours it.</summary>
        public static readonly string[] BodyLightByWeapon = { "weapon.vigil.body_light", "weapon.vigil.body_light", "weapon.maul.body_light", "weapon.glaive.body_light" };
        public static readonly string[] BodyHeavyByWeapon = { "weapon.vigil.body_heavy", "weapon.vigil.body_heavy", "weapon.maul.body_heavy", "weapon.glaive.body_heavy" };
        public static readonly string[] BodyArtByWeapon = { "weapon.vigil.body_art", "weapon.vigil.body_art", "weapon.maul.body_art", "weapon.glaive.body_art" };
        public static readonly string[] ArtCutByWeapon = { "weapon.vigil.art_cut", "weapon.vigil.art_cut", "weapon.maul.art_cut", "weapon.glaive.art_cut" };
        public static readonly string[] SwingHeavyByWeapon = { "weapon.vigil.swing_heavy", "weapon.vigil.swing_heavy", "weapon.maul.swing_heavy", "weapon.glaive.swing_heavy" };
        public static readonly string[] MissByWeapon = { "weapon.vigil.miss", "weapon.vigil.miss", "weapon.maul.miss", "weapon.glaive.miss" };
        public static readonly string[] GuardImpactByWeapon = { "weapon.vigil.guard_impact", "weapon.vigil.guard_impact", "weapon.maul.guard_impact", "weapon.glaive.guard_impact" };
        public static readonly string[] PerfectGuardByWeapon = { "weapon.vigil.perfect_guard", "weapon.vigil.perfect_guard", "weapon.maul.perfect_guard", "weapon.glaive.perfect_guard" };
        public static readonly string[] UtilityByWeapon = { "weapon.vigil.utility", "weapon.vigil.utility", "weapon.maul.utility", "weapon.glaive.utility" };
        public static readonly string[] ArtByWeapon = { "weapon.vigil.art", "weapon.vigil.art", "weapon.maul.art", "weapon.glaive.art" };
        public static readonly string[] EquipByWeapon = { "weapon.vigil.equip", "weapon.vigil.equip", "weapon.maul.equip", "weapon.glaive.equip" };
        public static readonly string[] TollByThreshold = { "toll.25", "toll.50", "toll.75", "toll.100" };
        public const string PlayerHurt = "player.hurt";
        public const string PlayerDodge = "player.dodge";
        public const string PlayerGuardEnter = "player.guard_enter";
        public const string PlayerGuardExit = "player.guard_exit";
        public const string PlayerChargeReady = "player.charge_ready";
        public const string PlayerGuardBreak = "player.guard_break";
        public const string PlayerPhialStart = "player.phial_start";
        public const string PlayerPhialApply = "player.phial_apply";
        public const string PlayerDeath = "player.death";
        public const string BreakBurst = "break.burst";
        public const string UndeflectablePulse = "audio.undeflectable_pulse"; // one asset everywhere (A4/A5)
        public const string TelegraphGeneric = "telegraph.generic";
        public const string UiRefuse = "ui.refuse";
        public const string UiDeathScreen = "ui.death_screen";
        public const string UiConfirm = "ui.confirm";
        public const string UiMove = "ui.move";

        [SerializeField] private PresentationContext context;
        [SerializeField] private AudioRouter router;
        [SerializeField] private WeaponId initialWeapon = WeaponId.VigilBlade;

        /// <summary>Impulse categories the attack catalog uses (Docs/ATTACK_CATALOG.md via Data/Weapons/attacks.json).</summary>
        public const byte CategoryLight = 0;
        public const byte CategoryHeavy = 1;
        public const byte CategoryArt = 4;

        private readonly PresentationCueLog _log = new PresentationCueLog(512);
        private IDisposable[] _subs;
        // One parked landed-hit per frame; a second hit in the same frame emits the first immediately (see OnLanded).
        private bool _hasPendingBody;
        private long _pendingBodyTick;
        private Vector3 _pendingBodyPoint;
        private bool _pendingBodyResolved;
        private WeaponId _weapon;
        private CombatantId _playerId;
        private CombatantId _targetId;

        public PresentationCueLog Log => _log;
        public WeaponId Weapon => _weapon;

        private void OnEnable()
        {
            _weapon = initialWeapon;
            if (context == null || context.Events == null || router == null) return;
            _playerId = context.PlayerId;
            _targetId = context.TargetId;
            IPresentationEventSource ev = context.Events;
            _subs = new IDisposable[]
            {
                ev.Subscribe<HitContact>(OnContact),
                ev.Subscribe<HitLanded>(OnLanded),
                ev.Subscribe<CameraImpulseRequested>(OnImpulse),
                ev.Subscribe<WeaponArtResolved>(OnArtResolved),
                ev.Subscribe<Guarded>(OnGuarded),
                ev.Subscribe<PerfectGuarded>(OnPerfect),
                ev.Subscribe<GuardBroken>(OnGuardBroken),
                ev.Subscribe<Dodged>(OnDodged),
                ev.Subscribe<BreakOccurred>(OnBreak),
                ev.Subscribe<TollChanged>(OnToll),
                ev.Subscribe<PlayerStateChanged>(OnPlayerState),
                ev.Subscribe<PhialEvent>(OnPhial),
                ev.Subscribe<WeaponArtStarted>(OnArt),
                ev.Subscribe<TelegraphStarted>(OnTelegraph),
                ev.Subscribe<BossAudioCue>(OnBossCue),
                ev.Subscribe<PhaseTransitionStarted>(OnPhaseStarted),
                ev.Subscribe<PhaseTransitionEnded>(OnPhaseEnded),
                ev.Subscribe<Died>(OnDied),
                ev.Subscribe<ControlLock>(OnControlLock),
                ev.Subscribe<ControlReturn>(OnControlReturn),
                ev.Subscribe<ActionRefused>(OnRefused),
                ev.Subscribe<DeathScreenRequested>(OnDeathScreen),
                ev.Subscribe<SceneFlow>(OnSceneFlow),
            };
        }

        private void OnDisable()
        {
            if (_subs == null) return;
            for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
            _subs = null;
        }

        /// <summary>Lab / dev seam until a WeaponEquipped event exists.</summary>
        public void SetWeapon(WeaponId weapon, long tick)
        {
            _weapon = weapon;
            Play(EquipByWeapon[WeaponIndex(weapon)], Vector3.zero, 1f, tick, false);
        }

        private static int WeaponIndex(WeaponId w)
        {
            int i = (int)w;
            return i < 0 || i > 3 ? 1 : i;
        }

        private bool IsPlayer(CombatantId id)
        {
            if (!_playerId.IsNone) return id == _playerId;
            if (!_targetId.IsNone) return id != _targetId;
            return true;
        }

        private void Play(string cue, Vector3 pos, float intensity, long tick, bool positional)
        {
            bool ok = positional ? router.Play(cue, pos, intensity, tick) : router.PlayUi(cue, tick);
            if (ok) _log.Add(tick, CueStamp.KindAudio, cue, pos);
        }

        // ---------------------------------------------------------------- handlers

        private void OnContact(HitContact e)
        {
            // The surface layer only: what the thing being struck is made of. The weapon's own weight arrives on
            // HitLanded as the body cue, and only if the hit actually did something.
            int s = (int)e.Surface;
            string cue = s >= 0 && s < ImpactBySurface.Length ? ImpactBySurface[s] : ImpactBySurface[0];
            float intensity = e.Band == ContactBand.Blade || e.Band == ContactBand.Head ? 1f : 0.6f;
            Play(cue, e.Point, intensity, e.Tick, true);
        }

        private void OnLanded(HitLanded e)
        {
            if (IsPlayer(e.Target))
            {
                Play(PlayerHurt, e.Point, e.Severity >= InterruptClass.Heavy ? 1f : 0.7f, e.Tick, true);
                return;
            }
            // A contact that applied nothing is not a hit and must not sound like one (critic defect 7 / defect 2: the
            // maul's haft taps played impact.stone + a whoosh + hit-stop for 0 damage five times in one capture).
            if (e.HealthDamage <= 0f && e.BreakDamage <= 0f) return;
            if (_hasPendingBody) FlushPendingBody(CategoryLight);   // two hits in one frame: the older one takes the light body
            _hasPendingBody = true;
            _pendingBodyTick = e.Tick;
            _pendingBodyPoint = e.Point;
            _pendingBodyResolved = false;
        }

        /// <summary>
        /// The resolver publishes this right after the HitLanded it belongs to, carrying the attack's ImpulseCategory.
        /// That is the weight of the blow — InterruptClass is not (every heavy in the catalog is Medium).
        /// </summary>
        private void OnImpulse(CameraImpulseRequested e)
        {
            if (!_hasPendingBody || _pendingBodyResolved || e.Tick != _pendingBodyTick) return;
            FlushPendingBody(e.Category);
        }

        private void LateUpdate()
        {
            // Nothing followed the hit this frame (zero admitted impulse): it was a light contact.
            if (_hasPendingBody) FlushPendingBody(CategoryLight);
        }

        private void FlushPendingBody(byte category)
        {
            if (!_hasPendingBody) return;
            _hasPendingBody = false;
            _pendingBodyResolved = true;
            int w = WeaponIndex(_weapon);
            string cue;
            float intensity;
            if (category >= CategoryArt) { cue = BodyArtByWeapon[w]; intensity = 1f; }
            else if (category == CategoryHeavy) { cue = BodyHeavyByWeapon[w]; intensity = 0.9f; }
            else { cue = BodyLightByWeapon[w]; intensity = 0.7f; }
            Play(cue, _pendingBodyPoint, intensity, _pendingBodyTick, true);
        }

        private void OnGuarded(Guarded e)
        {
            Play(GuardImpactByWeapon[WeaponIndex(_weapon)], e.Point, 1f, e.Tick, true);
            router.Duck(AudioBus.Weapons, 3f, 0.25f);
        }

        private void OnPerfect(PerfectGuarded e)
        {
            Play(PerfectGuardByWeapon[WeaponIndex(_weapon)], e.Point, 1f, e.Tick, true);
        }

        private void OnGuardBroken(GuardBroken e)
        {
            if (!IsPlayer(e.Target)) return;
            Play(PlayerGuardBreak, Vector3.zero, 1f, e.Tick, false);
        }

        private void OnDodged(Dodged e)
        {
            // Deliberately silent. The dodge itself is cued from PlayerState.Dodge, which fires on EVERY dodge - Dodged
            // only fires when an incoming attack was beaten, and the practice effigy never attacks, which is why the
            // dodge was silent in all three captures. Cueing here as well would put two cues on one tick, which is the
            // doubled-whoosh mistake this pass exists to remove. The clean dodge's own reward is the Toll window it
            // opens, and that arrives as TollChanged.
        }

        /// <summary>Every Art part after the first, and the Answering Cut's two resolutions, get their own cut.</summary>
        private void OnArtResolved(WeaponArtResolved e)
        {
            Play(ArtCutByWeapon[WeaponIndex(e.Weapon)], Vector3.zero, 1f, e.Tick, false);
        }

        private void OnBreak(BreakOccurred e)
        {
            Play(BreakBurst, Vector3.zero, 1f, e.Tick, false);
        }

        private void OnToll(TollChanged e)
        {
            int t = e.ThresholdCrossed;
            if (t <= 0) return;
            int index = t / 25 - 1;
            if (index < 0 || index >= TollByThreshold.Length) return;
            Play(TollByThreshold[index], Vector3.zero, 1f, e.Tick, false);
        }

        private void OnPlayerState(PlayerStateChanged e)
        {
            Vector3 pos = Vector3.zero;
            ICombatant player = context.Player;
            if (player != null) pos = player.SimPosition;
            switch (e.To)
            {
                case PlayerState.Light1:
                case PlayerState.Light2:
                case PlayerState.Light3:
                case PlayerState.DodgeAttack:
                case PlayerState.GuardCounter:
                    Play(SwingLightByWeapon[WeaponIndex(_weapon)], pos, 0.8f, e.Tick, true);
                    break;
                case PlayerState.HeavyActive:
                case PlayerState.ChargedRelease:
                    Play(SwingHeavyByWeapon[WeaponIndex(_weapon)], pos, 1f, e.Tick, true);
                    break;
                case PlayerState.Utility:
                    Play(UtilityByWeapon[WeaponIndex(_weapon)], pos, 0.8f, e.Tick, true);
                    break;
                case PlayerState.Dodge:
                    Play(PlayerDodge, pos, 0.9f, e.Tick, true);
                    break;
                case PlayerState.GuardEnter:
                    Play(PlayerGuardEnter, pos, 0.8f, e.Tick, true);
                    break;
                case PlayerState.GuardExit:
                    Play(PlayerGuardExit, pos, 0.7f, e.Tick, true);
                    break;
                case PlayerState.ChargeHold:
                    // The charge is being held: the bloom says "full, holding longer buys nothing" (t437/447/435 had
                    // the ChargedCue VFX and no audio at all).
                    Play(PlayerChargeReady, pos, 0.9f, e.Tick, true);
                    break;
                case PlayerState.ArtVigilStance:
                case PlayerState.ArtMaulLeap:
                case PlayerState.ArtGlaivePart1:
                    Play(ArtByWeapon[WeaponIndex(_weapon)], pos, 1f, e.Tick, true);
                    break;
                case PlayerState.ArtVigilDeflectCut:
                case PlayerState.ArtVigilTimeoutCut:
                case PlayerState.ArtMaulLand:
                case PlayerState.ArtGlaivePart2:
                case PlayerState.ArtGlaivePart3:
                    Play(ArtCutByWeapon[WeaponIndex(_weapon)], pos, 1f, e.Tick, true);
                    break;
                case PlayerState.Death:
                    router.TransitionTo(AudioSnapshotId.PlayerDeath);
                    break;
            }
        }

        private void OnPhial(PhialEvent e)
        {
            if (e.Phase == PhialPhase.Started) Play(PlayerPhialStart, Vector3.zero, 1f, e.Tick, false);
            else if (e.Phase == PhialPhase.Applied) Play(PlayerPhialApply, Vector3.zero, 1f, e.Tick, false);
        }

        private void OnArt(WeaponArtStarted e)
        {
            _weapon = e.Weapon;
            // Part 1 is the Art itself; every later part is a cut. Nothing is silent any more.
            Play(e.Part <= 1 ? ArtByWeapon[WeaponIndex(e.Weapon)] : ArtCutByWeapon[WeaponIndex(e.Weapon)], Vector3.zero, 1f, e.Tick, false);
        }

        private void OnTelegraph(TelegraphStarted e)
        {
            string cue = e.Tag == AccessibilityTag.Undeflectable ? UndeflectablePulse : (string.IsNullOrEmpty(e.CueId) ? TelegraphGeneric : e.CueId);
            if (!router.Play(cue, e.WorldPos, e.Severity == CueSeverity.High ? 1f : 0.7f, e.Tick) && !ReferenceEquals(cue, TelegraphGeneric))
            {
                // Unknown authored cue id: fall back so every tell is audible (spec §23.9 "every major attack has audio language").
                cue = TelegraphGeneric;
                if (!router.Play(cue, e.WorldPos, 0.7f, e.Tick)) return;
            }
            _log.Add(e.Tick, CueStamp.KindAudio, cue, e.WorldPos);
            router.Duck(AudioBus.Weapons, 4f, 0.25f);
            router.Duck(AudioBus.Impacts, 4f, 0.25f);
        }

        private void OnBossCue(BossAudioCue e)
        {
            if (string.IsNullOrEmpty(e.CueId)) return;
            if (router.Play(e.CueId, e.WorldPos, e.Severity == CueSeverity.High ? 1f : 0.7f, e.Tick)) _log.Add(e.Tick, CueStamp.KindAudio, e.CueId, e.WorldPos);
        }

        private void OnPhaseStarted(PhaseTransitionStarted e) { router.TransitionTo(AudioSnapshotId.PhaseTransition); }
        private void OnPhaseEnded(PhaseTransitionEnded e) { router.TransitionTo(AudioSnapshotId.Combat); }

        private void OnDied(Died e)
        {
            if (IsPlayer(e.Victim))
            {
                Play(PlayerDeath, Vector3.zero, 1f, e.Tick, false);
                router.TransitionTo(AudioSnapshotId.PlayerDeath);
            }
            else
            {
                router.TransitionTo(AudioSnapshotId.BossDeath);
            }
        }

        private void OnControlLock(ControlLock e)
        {
            if (e.Reason == ControlLockReason.Pause) router.TransitionTo(AudioSnapshotId.Pause);
            else if (e.Reason == ControlLockReason.ArenaIntro) router.TransitionTo(AudioSnapshotId.ArenaIntro);
        }

        private void OnControlReturn(ControlReturn e)
        {
            if (e.Reason == ControlLockReason.Pause || e.Reason == ControlLockReason.ArenaIntro) router.TransitionTo(AudioSnapshotId.Combat);
        }

        private void OnRefused(ActionRefused e) { Play(UiRefuse, Vector3.zero, 1f, e.Tick, false); }
        private void OnDeathScreen(DeathScreenRequested e) { Play(UiDeathScreen, Vector3.zero, 1f, e.Tick, false); }

        private void OnSceneFlow(SceneFlow e)
        {
            // Fade out toward the calm snapshot; when the new scene is ready pick the snapshot the scene's state calls for
            // (arenas, the Combat Lab and the Capture Stage are combat spaces; title/hub are calm). Nothing else moved the
            // snapshot back to Combat after a scene change, so the lab stayed on Hub (first PlayMode run, 2026-09-05).
            if (e.Kind == SceneFlowKind.FadeBegin) router.TransitionTo(AudioSnapshotId.Hub, 0.6f);
            else if (e.Kind == SceneFlowKind.SceneReady) router.TransitionTo(IsCombatScene(e.SceneName) ? AudioSnapshotId.Combat : AudioSnapshotId.Hub);
        }

        private static bool IsCombatScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return false;
            string[] all = ScenePaths.All;
            for (int i = 0; i < all.Length; i++)
            {
                if (!string.Equals(ScenePaths.NameOf(all[i]), sceneName, System.StringComparison.Ordinal)) continue;
                GameFlowState state = ScenePaths.StateOf(all[i]);
                return state == GameFlowState.Arena || state == GameFlowState.CombatLab || state == GameFlowState.CaptureStage;
            }
            return false;
        }

        public void Bind(PresentationContext ctx, AudioRouter audioRouter)
        {
            context = ctx;
            router = audioRouter;
        }
    }
}
