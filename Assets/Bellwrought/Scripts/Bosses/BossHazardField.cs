// Bellwrought.Bosses — the small pool of live BossHazards an encounter owns, and the only thing that puts them into
// and takes them out of the combat kernel. D-7 (Wave D).
//
// Lifecycle, and why the order matters. A hazard is spawned from IBossStateListener.OnStepActiveStart, which runs in
// SimulationPhase.BossBrains — BEFORE HitDetection in the same tick — so a ring is swept from the tick the collar hit
// the floor. It is EXPIRED (stops hurting, reports IsDead) at the end of its authored life and only UNREGISTERED on the
// following tick, because HitDetection owes every HitboxActivated a HitboxDeactivated and it can only close the windows
// of a combatant it can still see. Unregistering a hazard the same tick it stops is how you leak a hitbox event — the
// exact defect D-6 fixed for a boss that dies mid-swing.
//
// Capacity is deliberately small and hard: CombatResolver.MaxCombatants is 16 for the whole fight, and a boss that can
// quietly fill it would break the player's registration, not its own. A refused spawn is logged, not silently dropped.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Bosses
{
    public sealed class BossHazardField
    {
        /// <summary>Live spawned volumes one encounter may hold at once. Broken Toll's ring + shards + ring is three.</summary>
        public const int Capacity = 4;
        /// <summary>First combatant id handed to a hazard. Well clear of player (1) and boss ids, and stable per slot.</summary>
        public const int CombatantIdBase = 900;

        private readonly BossHazard[] _slots = new BossHazard[Capacity];
        private readonly bool[] _registered = new bool[Capacity];
        private readonly ProjectileBudget _budget;
        private readonly string _ownerLabel;
        private ICombatantRegistry _registry;

        public BossHazardField(ProjectileBudget budget, int combatantIdBase, string ownerLabel)
        {
            _budget = budget;
            _ownerLabel = ownerLabel ?? "Boss";
            for (int i = 0; i < Capacity; i++) _slots[i] = new BossHazard(new CombatantId(combatantIdBase + i));
        }

        public int LiveCount
        {
            get { int n = 0; for (int i = 0; i < Capacity; i++) if (_slots[i].IsLive && !_slots[i].IsExpired) n++; return n; }
        }

        /// <summary>Spawns refused because the field or the §15.9 projectile budget was full. A non-zero value is a finding.</summary>
        public int Refusals { get; private set; }

        /// <summary>The world this encounter was registered in, handed over by CombatWorld.Register. Null retires everything.</summary>
        public void AttachRegistry(ICombatantRegistry registry)
        {
            if (ReferenceEquals(_registry, registry)) return;
            RetireAll();
            _registry = registry;
        }

        public ICombatantRegistry Registry => _registry;

        /// <summary>
        /// Puts one volume into the world at <paramref name="position"/> / <paramref name="yawDegrees"/>, carrying
        /// <paramref name="definition"/>'s authored numbers and its parent step's <paramref name="instance"/>.
        /// False when there was no room; the caller must treat that as an attack that did not happen, never as one that did.
        /// </summary>
        public bool Spawn(AttackDefinition definition, AttackInstanceId instance, long tick, int lifeTicks, int projectiles,
            bool usesPeakBudget, Vector3 position, float yawDegrees)
        {
            if (_registry == null || definition == null || lifeTicks <= 0) return false;
            int slot = -1;
            for (int i = 0; i < Capacity; i++) if (!_slots[i].IsLive) { slot = i; break; }
            if (slot < 0)
            {
                Refusals++;
                Debug.LogWarning("[Boss] " + _ownerLabel + ": no room for the volume '" + definition.Id + "' spawned at tick " + tick
                    + " (" + Capacity + " already live). It does not exist, and nothing it would have hit was hit.");
                return false;
            }
            if (projectiles > 0 && !_budget.TryReserve(projectiles, usesPeakBudget))
            {
                Refusals++;
                Debug.LogWarning("[Boss] " + _ownerLabel + ": the projectile budget refused " + projectiles + " shards for '"
                    + definition.Id + "' (live " + _budget.Live + ", cap " + _budget.NormalCap + "); the volley does not exist.");
                return false;
            }
            for (int p = 0; p < projectiles; p++) _budget.OnSpawned();
            _slots[slot].Spawn(definition, instance, tick, lifeTicks, projectiles, position, yawDegrees);
            _registry.Register(_slots[slot]);
            _registered[slot] = true;
            return true;
        }

        /// <summary>
        /// Once per tick, in the encounter's own BossBrains step and BEFORE the machine advances: unregister whatever
        /// expired on the previous tick (HitDetection has since closed its windows), then expire whatever ends now.
        /// </summary>
        public void Tick(long tick)
        {
            for (int i = 0; i < Capacity; i++)
            {
                BossHazard h = _slots[i];
                if (!h.IsLive) continue;
                if (h.IsExpired) { Release(i); continue; }
                if (tick >= h.EndTick) h.Expire();
            }
        }

        /// <summary>
        /// Capsules the live volumes are presenting right now, in a stable slot order. D-7: the QA TrackSampler asks the
        /// ENCOUNTER what it is swinging (IActiveHitShapeSource) while HitDetection sweeps each hazard as its own
        /// combatant, and if those two disagree the overlay and the analysis ledger stop describing the same fight —
        /// which is the exact drift D-6 went out of its way to close. So the encounter reports these too.
        /// </summary>
        public int ActiveShapeCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Capacity; i++)
                {
                    BossHazard h = _slots[i];
                    if (!h.IsLive || h.IsExpired) continue;
                    AttackDefinition def = h.ActiveDefinition;
                    HitShapeTrack track = def != null ? def.HitShapes : null;
                    if (track != null && !track.IsEmpty) n += track.ChainLength;
                }
                return n;
            }
        }

        /// <summary>The <paramref name="ordinal"/>-th live spawned capsule in world space at <paramref name="tick"/>. False past the end.</summary>
        public bool TryGetActiveShape(int ordinal, long tick, float subTick, out Capsule capsule, out ContactBand band)
        {
            capsule = default;
            band = ContactBand.Shaft;
            if (ordinal < 0) return false;
            for (int i = 0; i < Capacity; i++)
            {
                BossHazard h = _slots[i];
                if (!h.IsLive || h.IsExpired) continue;
                AttackDefinition def = h.ActiveDefinition;
                HitShapeTrack track = def != null ? def.HitShapes : null;
                if (track == null || track.IsEmpty) continue;
                if (ordinal >= track.ChainLength) { ordinal -= track.ChainLength; continue; }
                Vector3 pos; float yaw;
                h.GetRootPose(tick, out pos, out yaw);
                int local = (int)(tick - h.ActiveAttackStartTick);
                if (local < 0) local = 0;
                Capsule here;
                if (!track.TryGetLocal(local, ordinal, out here, out band)) return false;
                capsule = CapsuleMath.ToWorld(in here, pos, yaw);
                if (subTick > 0f)
                {
                    Capsule next; ContactBand nextBand;
                    if (track.TryGetLocal(local + 1, ordinal, out next, out nextBand))
                        capsule = CapsuleMath.Lerp(in capsule, CapsuleMath.ToWorld(in next, pos, yaw), subTick > 1f ? 1f : subTick);
                }
                return true;
            }
            return false;
        }

        /// <summary>Encounter reset, boss death, or the world going away: every volume returns (A4 §9 "pool returns all on Death").</summary>
        public void RetireAll()
        {
            for (int i = 0; i < Capacity; i++) if (_slots[i].IsLive) Release(i);
        }

        private void Release(int slot)
        {
            BossHazard h = _slots[slot];
            if (_registered[slot] && _registry != null) _registry.Unregister(h);
            _registered[slot] = false;
            for (int p = 0; p < h.ProjectileCount; p++) _budget.OnDespawned();
            h.Clear();
        }
    }
}
