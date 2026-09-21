// Bellwrought.Combat — the seam a spawned hostile volume (a floor ring, a shard volley, thrown debris) uses to join and
// leave the live combatant set, so that it resolves through the ONE CombatResolver instead of a second damage path.
//
// D-7 (Wave D). SHARED_CONTRACTS §4 already contemplates these: "spawned debris/rings share the parent instance unless
// newInstance", and §8 gives bosses a ProjectilePool with a Reserve(count) budget. What did not exist was any way for
// the spawned thing to REACH HitDetection: CombatWorld.Register is called once per body by the scene composition root,
// and a boss has no reference to the world it was registered in.
//
// Rather than add a new call to every composition root (an arena root, a lab root and three test rigs, in three lanes'
// ownership), registration hands the registry BACK to any combatant that says it spawns volumes. The composition root
// is unchanged; the attacker learns its world at exactly the moment the world learns the attacker.
//
// What a spawned volume is NOT allowed to be: a second sweep, a second resolver, or a second place an outcome is
// decided. It is an ICombatant like any other, HitDetection sweeps its track like any other, and CombatResolver.Resolve
// is the only thing that turns a request into damage.
namespace Bellwrought.Combat
{
    /// <summary>The live combatant set, as seen by something that adds and removes members during a fight.</summary>
    public interface ICombatantRegistry
    {
        void Register(ICombatant combatant);
        void Unregister(ICombatant combatant);
        /// <summary>The one resolver. Spawners read instance facts from it (e.g. <see cref="CombatResolver.HasHitAnything"/>); they never call Resolve.</summary>
        CombatResolver Resolver { get; }
    }

    /// <summary>
    /// A combatant that can put additional short-lived hostile volumes into the world while it fights. Implementors
    /// receive the registry when they are registered and null when they are unregistered; they must retire every volume
    /// they spawned on the null.
    /// </summary>
    public interface ISpawnsHostileVolumes
    {
        void AttachCombatRegistry(ICombatantRegistry registry);
    }
}
