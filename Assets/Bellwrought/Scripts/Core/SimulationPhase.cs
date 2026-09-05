// Bellwrought.Core — the ordered authoritative systems inside one tick (SHARED_CONTRACTS §2).
namespace Bellwrought.Core
{
    /// <summary>
    /// Order of the authoritative systems inside one 60 Hz tick:
    /// InputBuffer.Ingest → PlayerStateMachine.Tick → BossBrains.Tick → Motors.Tick → HitDetection.Tick →
    /// CombatResolver.Tick → Resources.Tick → EventBus.Flush. <see cref="SimulationDriver"/> runs the phases
    /// in enum order and, within a phase, in registration order. The flush is performed by the driver itself
    /// (not registrable), then <see cref="ICombatClock.OnTick"/> fires.
    /// </summary>
    public enum SimulationPhase : byte
    {
        InputIngest = 0,
        PlayerState = 1,
        BossBrains = 2,
        Motors = 3,
        HitDetection = 4,
        CombatResolver = 5,
        Resources = 6,
    }

    /// <summary>One authoritative system stepped by the driver. Implementations never read UnityEngine.Time.</summary>
    public interface ISimulationStep
    {
        void Tick(long tick);
    }
}
