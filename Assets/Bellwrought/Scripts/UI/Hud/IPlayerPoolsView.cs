// Bellwrought.Presentation — read-only snapshot of the player's pools for HUD binding (fix wave 2, critic defect 4: a seeded Toll
// never reached the ring because presentation is event-only and the scenario seeds pools without events). Presentation still
// never mutates combat truth: the scene root (Capture) adapts PlayerResources to this view and bumps Revision after a seed.
namespace Bellwrought.Presentation
{
    public interface IPlayerPoolsView
    {
        float Health { get; }
        float MaxHealth { get; }
        float Stamina { get; }
        float MaxStamina { get; }
        float Toll { get; }
        float MaxToll { get; }
        int Phials { get; }
        /// <summary>Changes whenever the pools were set outside the event stream (scenario seed); consumers re-sample when it moves.</summary>
        int Revision { get; }
    }
}
