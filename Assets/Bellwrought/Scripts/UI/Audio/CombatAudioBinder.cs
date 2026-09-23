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
//
// Wave H (H3), the boss's voice. AUDIT_hit_feedback.md channels 1h / 1i / 8a / 8b, verbatim: "BossAudioCue is published
// by exactly one class in the project — PracticeEffigy. Morrowfang publishes none, ever. No grunt, no bell, no chain
// rattle on contact. On boss death the audio binder changes the mixer snapshot and plays NO CUE AT ALL." Phase two had
// a camera move, a snapshot and an animation, and no sound. All eleven authored Morrowfang tell ids were absent from
// the library, so every tell fell through to telegraph.generic.
// What changed here:
//   * a telegraph now plays the BOSS'S OWN cue id when the library has it, and the shared undeflectable pulse is layered
//     ON TOP rather than instead of it — the pulse is an accessibility signal and is never removed;
//   * being hit on FLESH makes the boss speak, in the same three weight buckets the body cue already uses, so a jab and
//     a maul differ through audio alone (acceptance criterion 6) and hitting its iron forelegs or brass collar does not;
//   * Break, phase two and death have voices;
//   * the bed and the theme are driven from here through AmbienceDirector, because this component is the one piece of
//     audio presentation that every scene generator already places and ArenaSceneRoot already binds.
// The vocal cue ids are built from IBossEncounter.BossId, so nothing in Presentation names a boss: the Practice Effigy
// reaches this code too, asks for "effigy.cue.hurt_light", the router does not have it, and the dummy stays mute.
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

        // ---- the boss's own voice. Suffixes, not ids: the id is <IBossEncounter.BossId> + suffix, resolved once per
        // encounter in BossVoice(). The *values* a shipping boss resolves to are listed in MorrowfangVoiceIds below so
        // AudioLibraryGenerator.BinderCueIds() (reflection over public static string / string[]) still checks them
        // against the manifest and AudioManifestTests still fails when one is missing.
        // PRIVATE on purpose: AudioLibraryGenerator.BinderCueIds() reflects over the public static strings on this
        // class and checks every one against the manifest, and ".cue.hurt_light" is a suffix, not a cue id. The ids a
        // shipping boss resolves to are listed publicly below, where that check does apply.
        private const string BossHurtLightSuffix = ".cue.hurt_light";
        private const string BossHurtHeavySuffix = ".cue.hurt_heavy";
        private const string BossHurtBreakSuffix = ".cue.hurt_break";
        private const string BossPhaseTwoSuffix = ".cue.phase_two";
        private const string BossDeathSuffix = ".cue.death";

        /// <summary>The ids the only shipping boss resolves to, so the generator and the manifest test can see them.</summary>
        public static readonly string[] MorrowfangVoiceIds =
        {
            "morrowfang.cue.hurt_light", "morrowfang.cue.hurt_heavy", "morrowfang.cue.hurt_break",
            "morrowfang.cue.phase_two", "morrowfang.cue.death",
        };

        /// <summary>Morrowfang's eleven authored telegraph cues (MorrowfangIds.cs:56-66). Presentation never publishes
        /// these — the boss does, on TelegraphStarted.CueId — but listing them here is what makes the generator warn and
        /// the manifest test fail if the assets behind them ever go missing again.</summary>
        public static readonly string[] MorrowfangTellIds =
        {
            "morrowfang.cue.collar_click_one", "morrowfang.cue.collar_click_two", "morrowfang.cue.shoulder_rise",
            "morrowfang.cue.chest_low", "morrowfang.cue.chain_taut", "morrowfang.cue.chain_drag",
            "morrowfang.cue.chain_snag", "morrowfang.cue.paw_scrape", "morrowfang.cue.two_bell",
            "morrowfang.cue.first_toll_frenzy", "morrowfang.cue.collar_break",
        };

        /// <summary>The bed, the sparse room events and the two themes (see AmbienceDirector).</summary>
        public static readonly string[] AtmosphereIds =
        {
            AmbienceDirector.ArenaBed, AmbienceDirector.HubBed, AmbienceDirector.BellDistant,
            AmbienceDirector.StoneSettle, AmbienceDirector.ChainShift,
            AmbienceDirector.MusicPhaseOne, AmbienceDirector.MusicPhaseTwo,
        };

        [SerializeField] private PresentationContext context;
        [SerializeField] private AudioRouter router;
        [SerializeField] private WeaponId initialWeapon = WeaponId.VigilBlade;

        /// <summary>Impulse categories the attack catalog uses (Docs/ATTACK_CATALOG.md via Data/Weapons/attacks.json).</summary>
        public const byte CategoryLight = 0;
        public const byte CategoryHeavy = 1;
        public const byte CategoryArt = 4;

        private readonly PresentationCueLog _log = new PresentationCueLog(512);
        private readonly AmbienceDirector _ambience = new AmbienceDirector();
        private IDisposable[] _subs;
        // One parked landed-hit per frame; a second hit in the same frame emits the first immediately (see OnLanded).
        private bool _hasPendingBody;
        private long _pendingBodyTick;
        private Vector3 _pendingBodyPoint;
        private bool _pendingBodyResolved;
        private SurfaceFamily _pendingBodySurface;
        private WeaponId _weapon;
        private CombatantId _playerId;
        private CombatantId _targetId;
        // The boss's vocal ids, built once from IBossEncounter.BossId. The encounter is injected by ArenaSceneRoot
        // AFTER this component's OnEnable, so it is resolved lazily and re-tried until it exists.
        private string _bossId;
        private string _hurtLight, _hurtHeavy, _hurtBreak, _phaseTwo, _bossDeath;

        public PresentationCueLog Log => _log;
        public WeaponId Weapon => _weapon;
        public AmbienceDirector Ambience => _ambience;

        private void OnEnable()
        {
            _weapon = initialWeapon;
            if (context == null || context.Events == null || router == null) return;
            _ambience.Bind(router);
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
                ev.Subscribe<BossStateChanged>(OnBossState),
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
            _ambience.LeaveScene();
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

        /// <summary>
        /// The boss's cue-id prefix, or null when there is no encounter (the Combat Lab's effigy has one, and answers
        /// "effigy", which is exactly right: the dummy asks for cues that do not exist and stays mute). Resolved lazily
        /// because ArenaSceneRoot injects the encounter at [DefaultExecutionOrder(-2000)] Awake, after our OnEnable.
        /// </summary>
        private string BossVoice()
        {
            if (_bossId != null) return _bossId;
            if (context == null) return null;
            IBossEncounter encounter = context.Encounter;
            string id = encounter != null ? encounter.BossId : null;
            if (string.IsNullOrEmpty(id)) return null;
            _bossId = id;
            _hurtLight = id + BossHurtLightSuffix;
            _hurtHeavy = id + BossHurtHeavySuffix;
            _hurtBreak = id + BossHurtBreakSuffix;
            _phaseTwo = id + BossPhaseTwoSuffix;
            _bossDeath = id + BossDeathSuffix;
            return _bossId;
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
            _pendingBodySurface = e.Surface;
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
            // Real time on purpose, exactly as AudioRouter.Update does it: the room keeps breathing through hit-stop.
            ICombatClock clock = context != null ? context.Clock : null;
            _ambience.Step(Time.unscaledDeltaTime, clock != null ? clock.Tick : 0L);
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
            PlayBossHurt(category, _pendingBodySurface, _pendingBodyPoint, _pendingBodyTick);
        }

        /// <summary>
        /// The layer this fight has never had: the thing being hit says so. Two deliberate rules.
        /// 1. It rides the SAME ImpulseCategory the body cue is chosen by, not InterruptClass — every heavy in the
        ///    catalog is InterruptClass.Medium, which is the mistake that once made every heavy landing play the light
        ///    whoosh. Light and heavy differ by 4 dB of peak, 2.2x the length and 140 Hz of centroid.
        /// 2. It fires on FLESH only. Morrowfang is authored Flesh on head / shoulder / body / haunch, Brass on the
        ///    collar and Iron on the forelegs (MorrowfangTuning.cs:101-107), so hitting the armoured parts is silent
        ///    from the animal and the surface layer alone carries it. That is information, not decoration: it tells the
        ///    player which parts of the hound are meat.
        /// </summary>
        private void PlayBossHurt(byte category, SurfaceFamily surface, Vector3 point, long tick)
        {
            if (surface != SurfaceFamily.Flesh || BossVoice() == null) return;
            if (category >= CategoryArt) Play(_hurtHeavy, point, 1f, tick, true);
            else if (category == CategoryHeavy) Play(_hurtHeavy, point, 0.9f, tick, true);
            else Play(_hurtLight, point, 0.75f, tick, true);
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
            // break.burst is the collar coming apart; this is the animal under it. Authored 3 dB below the burst so it
            // reads through the same moment rather than competing with it.
            if (BossVoice() != null) Play(_hurtBreak, Vector3.zero, 1f, e.Tick, false);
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

        /// <summary>
        /// A tell, in two independent layers.
        ///
        /// The ACCESSIBILITY layer is unchanged and unconditional: an undeflectable attack always gets
        /// audio.undeflectable_pulse, the one asset every boss shares (A4 §9 / SHARED_CONTRACTS §8). Nothing below can
        /// suppress it.
        ///
        /// The VOICE layer is new. It plays the branch's own authored cue id whenever the library has it, and it is now
        /// ADDITIVE rather than an either/or: before Wave H an undeflectable branch replaced its voice with the pulse,
        /// so six of Morrowfang's eleven branches could not have spoken even once their assets existed. telegraph.generic
        /// is the last resort and only when nothing else made a sound, which is the condition the acceptance test pins.
        /// </summary>
        private void OnTelegraph(TelegraphStarted e)
        {
            if (PlayTelegraph(router, _log, e.Tick, e.CueId, e.WorldPos, e.Tag, e.Severity) == 0) return;
            router.Duck(AudioBus.Weapons, 4f, 0.25f);
            router.Duck(AudioBus.Impacts, 4f, 0.25f);
        }

        /// <summary>
        /// The tell's whole decision, as a static over <see cref="IAudioSink"/> so an EditMode test can run it against
        /// the SHIPPED cue library for every authored branch and fail if any of them reaches telegraph.generic - which
        /// is the state Wave H found for all eleven of Morrowfang's. Returns how many cues it sounded (0 = nothing, and
        /// then the caller skips the ducks, because ducking for a tell nobody heard just makes the fight quieter).
        /// </summary>
        public static int PlayTelegraph(IAudioSink sink, PresentationCueLog log, long tick, string cueId, Vector3 worldPos, AccessibilityTag tag, CueSeverity severity)
        {
            float intensity = severity == CueSeverity.High ? 1f : 0.7f;
            int sounded = 0;
            if (tag == AccessibilityTag.Undeflectable && sink.Play(UndeflectablePulse, worldPos, intensity, tick))
            {
                if (log != null) log.Add(tick, CueStamp.KindAudio, UndeflectablePulse, worldPos);
                sounded++;
            }
            if (!string.IsNullOrEmpty(cueId) && sink.Play(cueId, worldPos, intensity, tick))
            {
                if (log != null) log.Add(tick, CueStamp.KindAudio, cueId, worldPos);
                sounded++;
            }
            if (sounded > 0) return sounded;
            // The branch named a cue the library does not have (or named none). Every tell must be audible —
            // spec §23.9, "every major attack has audio language".
            if (!sink.Play(TelegraphGeneric, worldPos, intensity, tick)) return 0;
            if (log != null) log.Add(tick, CueStamp.KindAudio, TelegraphGeneric, worldPos);
            return 1;
        }

        private void OnBossCue(BossAudioCue e)
        {
            if (string.IsNullOrEmpty(e.CueId)) return;
            if (router.Play(e.CueId, e.WorldPos, e.Severity == CueSeverity.High ? 1f : 0.7f, e.Tick)) _log.Add(e.Tick, CueStamp.KindAudio, e.CueId, e.WorldPos);
        }

        /// <summary>
        /// The theme's threshold. RESEARCH_atmosphere.md §6.3 records that in DS3 the fight (and the music) starts when
        /// the player advances into the arena, not at the fog-wall mesh — so the trigger here is the boss leaving
        /// Dormant/Intro, which is the same moment in our own terms. AmbienceDirector.BossEngaged is idempotent.
        /// </summary>
        private void OnBossState(BossStateChanged e)
        {
            switch (e.To)
            {
                case BossState.Dormant:
                case BossState.Intro:
                    // A retry-in-place (IEncounterReset, < 5 s, no scene load) puts the boss back here, and it is the
                    // only signal presentation gets that the fight is on the table again. Without it the theme would
                    // stay dead after the first death, because PlayerDied closed the encounter.
                    _ambience.EncounterReset();
                    break;
                case BossState.Death:
                case BossState.EncounterComplete:
                    break;
                default:
                    _ambience.BossEngaged(e.Tick);
                    break;
            }
        }

        private void OnPhaseStarted(PhaseTransitionStarted e)
        {
            router.TransitionTo(AudioSnapshotId.PhaseTransition);
            // AUDIT_hit_feedback.md channel 8b: the phase turn had a camera move, a snapshot and an animation, and
            // "No cue, no impulse". The cue is this.
            if (BossVoice() != null) Play(_phaseTwo, Vector3.zero, 1f, e.Tick, false);
            _ambience.PhaseTwo(e.Tick);
        }

        private void OnPhaseEnded(PhaseTransitionEnded e) { router.TransitionTo(AudioSnapshotId.Combat); }

        private void OnDied(Died e)
        {
            if (IsPlayer(e.Victim))
            {
                Play(PlayerDeath, Vector3.zero, 1f, e.Tick, false);
                router.TransitionTo(AudioSnapshotId.PlayerDeath);
                _ambience.PlayerDied();
            }
            else
            {
                // "On boss death the audio binder changes the mixer snapshot and plays no cue at all" — it does now.
                // Played BEFORE the snapshot move so the voice is admitted at the Combat gain it was authored against;
                // the BossDeath snapshot then blends over 0.6 s underneath it and silences the impacts.
                if (BossVoice() != null) Play(_bossDeath, Vector3.zero, 1f, e.Tick, false);
                router.TransitionTo(AudioSnapshotId.BossDeath);
                _ambience.BossDied();
            }
        }

        private void OnControlLock(ControlLock e)
        {
            if (e.Reason == ControlLockReason.Pause) { router.TransitionTo(AudioSnapshotId.Pause); _ambience.SetSuspended(true); }
            else if (e.Reason == ControlLockReason.ArenaIntro)
            {
                router.TransitionTo(AudioSnapshotId.ArenaIntro);
                // Belt and braces for the room. The bed normally starts on SceneFlow(SceneReady), but an arena entered
                // by an additive capture load or a retry-in-place may not publish one, and an arena with no bed is the
                // silence Wave H was called in to fix. ArenaIntro only ever happens in an arena, and EnterScene is
                // idempotent, so the worst case here is a no-op.
                if (_ambience.Bed == null) _ambience.EnterScene(true, e.Tick);
            }
        }

        private void OnControlReturn(ControlReturn e)
        {
            if (e.Reason == ControlLockReason.Pause) { router.TransitionTo(AudioSnapshotId.Combat); _ambience.SetSuspended(false); }
            else if (e.Reason == ControlLockReason.ArenaIntro) router.TransitionTo(AudioSnapshotId.Combat);
        }

        private void OnRefused(ActionRefused e) { Play(UiRefuse, Vector3.zero, 1f, e.Tick, false); }
        private void OnDeathScreen(DeathScreenRequested e) { Play(UiDeathScreen, Vector3.zero, 1f, e.Tick, false); }

        private void OnSceneFlow(SceneFlow e)
        {
            // Fade out toward the calm snapshot; when the new scene is ready pick the snapshot the scene's state calls for
            // (arenas, the Combat Lab and the Capture Stage are combat spaces; title/hub are calm). Nothing else moved the
            // snapshot back to Combat after a scene change, so the lab stayed on Hub (first PlayMode run, 2026-09-05).
            if (e.Kind == SceneFlowKind.FadeBegin)
            {
                router.TransitionTo(AudioSnapshotId.Hub, 0.6f);
                _ambience.LeaveScene();
            }
            else if (e.Kind == SceneFlowKind.SceneReady)
            {
                bool combat = IsCombatScene(e.SceneName);
                router.TransitionTo(combat ? AudioSnapshotId.Combat : AudioSnapshotId.Hub);
                // The scene changed, so the boss id must be re-resolved; a stale prefix would voice the wrong animal.
                _bossId = null;
                _ambience.EnterScene(combat, e.Tick);
            }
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
            _bossId = null;
            if (audioRouter != null) _ambience.Bind(audioRouter);
        }
    }
}
