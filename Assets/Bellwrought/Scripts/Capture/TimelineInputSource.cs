// Bellwrought.Capture — deterministic IInputSource implementations (SHARED_CONTRACTS §3: live and recorded sources feed
// the same InputBuffer.Ingest). RecordedInputSource replays a .bwrec JSON; ScriptedInputSource builds the full-kit and
// loop scripts in code. Intents are emitted once, in tick order, with PressTick = the realised press tick and
// ObservedTick = the clock tick at drain time; held vectors persist between rows exactly like a held stick.
//
// B9 (fix wave 3): a scripted row can now OBSERVE THE WORLD before it fires. A timeline carries, beside its rows, a
// sorted list of TimelineGates. A gate blocks every row authored at or after its tick until a condition measured on the
// live actors is true ("walk until the separation is within 0.12 m of 1.15 m, then stop"), or until its tick budget
// expires. Each gate carries a budget, and every expiry is recorded in the gate report, warned to the log and lifted
// into the run's exit code by ScenarioRunner — a gate that gives up is never silent. Resolving a gate late slips every
// later row by the same amount, so the authored rhythm inside a cluster (combo windows, charge holds) survives.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Bellwrought.Player;
using UnityEngine;

namespace Bellwrought.Capture
{
    public readonly struct TimedIntent
    {
        public readonly long Tick;
        public readonly PlayerAction Action;
        public readonly InputPhase Phase;
        public readonly Vector3 Move;
        public readonly Vector3 Aim;
        public readonly bool GuardHeld;
        public readonly bool HeavyHeld;
        /// <summary>True for rows that only update the held state (movement/aim) and emit no intent.</summary>
        public readonly bool HeldOnly;

        public TimedIntent(long tick, PlayerAction action, InputPhase phase, Vector3 move, Vector3 aim, bool guardHeld, bool heavyHeld, bool heldOnly)
        {
            Tick = tick; Action = action; Phase = phase; Move = move; Aim = aim; GuardHeld = guardHeld; HeavyHeld = heavyHeld; HeldOnly = heldOnly;
        }
    }

    // ---------------------------------------------------------------- the world seam

    /// <summary>
    /// What a scripted timeline may observe at drain time. Read-only, planar, and sampled inside the tick that is about
    /// to be drained, so a gate decides on the same state the simulation is in. Every method returns false when the
    /// quantity is not bound, and a gate that cannot observe its quantity degrades to open loop (visibly, in the report).
    /// </summary>
    public interface IScenarioWorldView
    {
        /// <summary>Planar (XZ) distance between the player root and the target root, in metres.</summary>
        bool TryGetSeparationMetres(out float metres);
        /// <summary>Planar unit vector from the player toward the target.</summary>
        bool TryGetToTargetDirection(out Vector3 direction);
        /// <summary>Player Toll, 0..max.</summary>
        bool TryGetToll(out float toll);
        /// <summary>Player stamina, 0..max.</summary>
        bool TryGetStamina(out float stamina);
    }

    /// <summary>The Lab binding of <see cref="IScenarioWorldView"/>: the two combatants the runner already holds.</summary>
    public sealed class ScenarioWorldView : IScenarioWorldView
    {
        private readonly ICombatant _player;
        private readonly ICombatant _target;
        private readonly IGuardSource _guard;
        private readonly PlayerResources _resources;

        public ScenarioWorldView(ICombatant player, ICombatant target, IGuardSource guard, PlayerResources resources)
        {
            _player = player;
            _target = target;
            _guard = guard;
            _resources = resources;
        }

        public bool HasActors => _player != null && _target != null;

        public bool TryGetSeparationMetres(out float metres)
        {
            metres = 0f;
            if (_player == null || _target == null) return false;
            Vector3 d = _target.SimPosition - _player.SimPosition;
            d.y = 0f;
            metres = d.magnitude;
            return true;
        }

        public bool TryGetToTargetDirection(out Vector3 direction)
        {
            direction = Vector3.forward;
            if (_player == null || _target == null) return false;
            Vector3 d = _target.SimPosition - _player.SimPosition;
            d.y = 0f;
            float m = d.magnitude;
            if (m < 1e-4f) return false;
            direction = d / m;
            return true;
        }

        public bool TryGetToll(out float toll)
        {
            toll = 0f;
            if (_resources == null) return false;
            toll = _resources.Toll;
            return true;
        }

        public bool TryGetStamina(out float stamina)
        {
            stamina = 0f;
            if (_guard == null) return false;
            stamina = _guard.Stamina;
            return true;
        }
    }

    // ---------------------------------------------------------------- gates

    public enum TimelineGateKind : byte
    {
        /// <summary>Walk toward or away from the target until the separation is within tolerance of the target metres.</summary>
        Separation = 0,
        /// <summary>Wait until Toll is at or above the target points. Never presses; a short account skips its rows.</summary>
        Toll = 1,
        /// <summary>Wait until stamina is at or above the target points, so the cluster is not refused mid-way.</summary>
        Stamina = 2,
    }

    /// <summary>How a gate ended. Written once per gate; the whole list is the run's spacing evidence.</summary>
    public enum TimelineGateResult : byte
    {
        /// <summary>The observed quantity reached the target inside the budget.</summary>
        Reached = 0,
        /// <summary>The budget expired first. The rows fire anyway (or are skipped, per the gate) and the run is flagged.</summary>
        BudgetExpired = 1,
        /// <summary>No world view was bound: the gate could not observe anything and let the rows through unchanged.</summary>
        OpenLoop = 2,
    }

    public readonly struct TimelineGate
    {
        /// <summary>Authored tick this gate blocks at. Every row authored at or after it waits.</summary>
        public readonly long AtTick;
        public readonly TimelineGateKind Kind;
        /// <summary>Metres of separation, or Toll/stamina points.</summary>
        public readonly float Target;
        /// <summary>Metres (Separation only). Toll and Stamina gates are one-sided: observed &gt;= target.</summary>
        public readonly float Tolerance;
        /// <summary>Safety stop. When this many ticks pass without the condition holding, the gate expires loudly.</summary>
        public readonly int BudgetTicks;
        /// <summary>On expiry, drop every row authored before this tick (0 = keep them). Used so a short Toll account never presses a button it knows will be refused.</summary>
        public readonly long SkipUntilTick;
        public readonly string Label;

        public TimelineGate(long atTick, TimelineGateKind kind, float target, float tolerance, int budgetTicks, long skipUntilTick, string label)
        {
            AtTick = atTick; Kind = kind; Target = target; Tolerance = tolerance; BudgetTicks = budgetTicks;
            SkipUntilTick = skipUntilTick; Label = label ?? "";
        }
    }

    public readonly struct TimelineGateOutcome
    {
        public readonly string Label;
        public readonly TimelineGateKind Kind;
        public readonly TimelineGateResult Result;
        public readonly float Target;
        public readonly float Tolerance;
        /// <summary>The quantity as measured on the tick the gate ended. NaN when nothing could be observed.</summary>
        public readonly float Observed;
        public readonly long AuthoredTick;
        public readonly long ResolvedTick;
        public readonly int WaitedTicks;
        public readonly int RowsSkipped;

        public TimelineGateOutcome(string label, TimelineGateKind kind, TimelineGateResult result, float target, float tolerance,
            float observed, long authoredTick, long resolvedTick, int waitedTicks, int rowsSkipped)
        {
            Label = label; Kind = kind; Result = result; Target = target; Tolerance = tolerance; Observed = observed;
            AuthoredTick = authoredTick; ResolvedTick = resolvedTick; WaitedTicks = waitedTicks; RowsSkipped = rowsSkipped;
        }

        public bool IsFailure => Result != TimelineGateResult.Reached;
    }

    public abstract class TimelineInputSource : IInputSource
    {
        public const string SpacingSchema = "bellwrought.kit-spacing/1";

        /// <summary>The gate is satisfied only when the approach has essentially stopped, so the press starts from a known pose.</summary>
        public const float SettleSpeedMetresPerSecond = 0.35f;
        /// <summary>Braking margin: stop pushing this far before the ramp-down distance so the bang-bang controller does not orbit the target.</summary>
        public const float BrakeSkinMetres = 0.02f;
        /// <summary>Player capsule radius 0.38 + Practice Effigy body volume 0.50: below this the soft-body push fights the controller.</summary>
        public const float BodyContactMetres = 0.88f;
        /// <summary>BALANCE §1 deceleration, used to predict the ramp-down distance from the measured closing speed.</summary>
        public const float MoveDecel = 46f;

        protected readonly List<TimedIntent> Timeline = new List<TimedIntent>(256);
        protected readonly List<TimelineGate> Gates = new List<TimelineGate>(32);
        private readonly List<TimelineGateOutcome> _outcomes = new List<TimelineGateOutcome>(32);

        private ICombatClock _clock;
        private IScenarioWorldView _world;
        private int _cursor;
        private int _gateCursor;
        private long _slip;
        private Vector3 _move;
        private Vector3 _aim = Vector3.forward;
        private bool _guardHeld;
        private bool _heavyHeld;
        private long _drained;
        private long _gateDueTick = -1;
        private long _gateStepTick = long.MinValue;
        private float _prevSeparation;
        private bool _hasPrevSeparation;

        public bool IsPlayback => true;
        public int Count => Timeline.Count;
        public int Cursor => _cursor;
        public long DrainedIntents => _drained;
        public long LastTick => Timeline.Count > 0 ? Timeline[Timeline.Count - 1].Tick : -1;
        public TimedIntent Get(int i) => Timeline[i];

        public int GateCount => Gates.Count;
        public TimelineGate GetGate(int i) => Gates[i];
        public int GateOutcomeCount => _outcomes.Count;
        public TimelineGateOutcome GetGateOutcome(int i) => _outcomes[i];
        /// <summary>Ticks every remaining row has been pushed back by gates that took longer than authored.</summary>
        public long SlipTicks => _slip;
        /// <summary>True while a gate is holding the timeline; the held move is the gate's steering, not a row's.</summary>
        public bool GateBlocking => _gateDueTick >= 0;

        public int FailedGateCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _outcomes.Count; i++) if (_outcomes[i].IsFailure) n++;
                return n;
            }
        }

        /// <summary>Sum of every gate budget: the worst case a gate-carrying script can slip by.</summary>
        public int TotalGateBudgetTicks
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Gates.Count; i++) n += Gates[i].BudgetTicks;
                return n;
            }
        }

        /// <summary>The source reads the authoritative tick at drain time; it never advances time itself.</summary>
        public void Attach(ICombatClock clock)
        {
            _clock = clock;
        }

        /// <summary>Binds the actors a gate measures. Without one, every gate resolves OpenLoop and says so in the report.</summary>
        public void AttachWorld(IScenarioWorldView world)
        {
            _world = world;
        }

        public bool HasWorld => _world != null;

        /// <summary>Tick override for tests without a clock.</summary>
        public long ForcedTick = -1;

        private long CurrentTick => ForcedTick >= 0 ? ForcedTick : (_clock != null ? _clock.Tick : 0);

        public void Reset()
        {
            _cursor = 0;
            _gateCursor = 0;
            _slip = 0;
            _move = Vector3.zero;
            _aim = Vector3.forward;
            _guardHeld = false;
            _heavyHeld = false;
            _drained = 0;
            _gateDueTick = -1;
            _gateStepTick = long.MinValue;
            _hasPrevSeparation = false;
            _prevSeparation = 0f;
            _outcomes.Clear();
        }

        protected void Add(long tick, PlayerAction action, InputPhase phase, Vector3 move, Vector3 aim, bool guardHeld, bool heavyHeld, bool heldOnly)
        {
            Timeline.Add(new TimedIntent(tick, action, phase, move, aim, guardHeld, heavyHeld, heldOnly));
        }

        protected void AddGate(in TimelineGate gate)
        {
            Gates.Add(gate);
        }

        protected void SortTimeline()
        {
            // Stable insertion sort by tick: rows are authored in order, so this is O(n) in practice and allocation-free.
            for (int i = 1; i < Timeline.Count; i++)
            {
                TimedIntent key = Timeline[i];
                int j = i - 1;
                while (j >= 0 && Timeline[j].Tick > key.Tick)
                {
                    Timeline[j + 1] = Timeline[j];
                    j--;
                }
                Timeline[j + 1] = key;
            }
            for (int i = 1; i < Gates.Count; i++)
            {
                TimelineGate key = Gates[i];
                int j = i - 1;
                while (j >= 0 && Gates[j].AtTick > key.AtTick)
                {
                    Gates[j + 1] = Gates[j];
                    j--;
                }
                Gates[j + 1] = key;
            }
        }

        public int Drain(Span<InputIntent> into)
        {
            long tick = CurrentTick;
            int n = 0;
            while (true)
            {
                long nextGate = _gateCursor < Gates.Count ? Gates[_gateCursor].AtTick : long.MaxValue;
                long nextRow = _cursor < Timeline.Count ? Timeline[_cursor].Tick : long.MaxValue;
                if (nextGate == long.MaxValue && nextRow == long.MaxValue) break;

                if (nextGate <= nextRow)
                {
                    if (nextGate + _slip > tick) break;               // the gate is not due yet
                    if (!StepGate(tick)) break;                       // still waiting: nothing after it drains this tick
                    continue;                                         // resolved (or expired): re-evaluate
                }

                if (nextRow + _slip > tick) break;
                if (n >= into.Length) break;                          // the rest is drained next tick, still in order
                TimedIntent row = Timeline[_cursor];
                long press = row.Tick + _slip;
                _move = row.Move;
                _aim = row.Aim;
                _guardHeld = row.GuardHeld;
                _heavyHeld = row.HeavyHeld;
                _cursor++;
                if (row.HeldOnly) continue;
                into[n++] = new InputIntent(row.Action, row.Phase, press, tick, row.Move, row.Aim, row.GuardHeld, row.HeavyHeld, true);
                _drained++;
            }
            return n;
        }

        /// <summary>
        /// Evaluates the gate at the cursor on <paramref name="tick"/>. Returns true when it ended (resolved, expired or
        /// open loop) and the drain may continue, false while it is still holding the timeline.
        /// </summary>
        private bool StepGate(long tick)
        {
            TimelineGate gate = Gates[_gateCursor];
            if (_gateDueTick < 0)
            {
                _gateDueTick = gate.AtTick + _slip;
                _hasPrevSeparation = false;
            }
            // One evaluation per gate per tick: InputBuffer drains once, but a caller that drains again after filling
            // its span must not sample the world twice and corrupt the closing-speed estimate.
            else if (_gateStepTick == tick) return false;
            _gateStepTick = tick;

            if (_world == null)
            {
                CloseGate(gate, TimelineGateResult.OpenLoop, float.NaN, tick);
                return true;
            }

            float observed;
            bool satisfied = Evaluate(gate, out observed);
            if (satisfied)
            {
                _move = Vector3.zero;
                CloseGate(gate, TimelineGateResult.Reached, observed, tick);
                return true;
            }
            if (tick - _gateDueTick >= gate.BudgetTicks)
            {
                _move = Vector3.zero;
                CloseGate(gate, TimelineGateResult.BudgetExpired, observed, tick);
                return true;
            }
            return false;                                             // keep steering; the held move was set by Evaluate
        }

        private void CloseGate(in TimelineGate gate, TimelineGateResult result, float observed, long tick)
        {
            int skipped = 0;
            if (result != TimelineGateResult.Reached && gate.SkipUntilTick > gate.AtTick)
            {
                while (_cursor < Timeline.Count && Timeline[_cursor].Tick < gate.SkipUntilTick)
                {
                    _cursor++;
                    skipped++;
                }
            }
            int waited = _gateDueTick >= 0 ? (int)(tick - _gateDueTick) : 0;
            _outcomes.Add(new TimelineGateOutcome(gate.Label, gate.Kind, result, gate.Target, gate.Tolerance, observed,
                gate.AtTick, tick, waited, skipped));
            if (tick - gate.AtTick > _slip) _slip = tick - gate.AtTick;
            _gateCursor++;
            _gateDueTick = -1;
            _hasPrevSeparation = false;
        }

        /// <summary>True when the gate's condition holds now. Separation gates also set the steering move for this tick.</summary>
        private bool Evaluate(in TimelineGate gate, out float observed)
        {
            observed = float.NaN;
            switch (gate.Kind)
            {
                case TimelineGateKind.Toll:
                {
                    float toll;
                    if (!_world.TryGetToll(out toll)) return false;
                    observed = toll;
                    _move = Vector3.zero;
                    return toll >= gate.Target - 1e-4f;
                }
                case TimelineGateKind.Stamina:
                {
                    float stamina;
                    if (!_world.TryGetStamina(out stamina)) return false;
                    observed = stamina;
                    _move = Vector3.zero;
                    return stamina >= gate.Target - 1e-4f;
                }
                default:
                {
                    float separation;
                    Vector3 toTarget;
                    if (!_world.TryGetSeparationMetres(out separation) || !_world.TryGetToTargetDirection(out toTarget))
                    {
                        _move = Vector3.zero;
                        return false;
                    }
                    observed = separation;
                    float closing = _hasPrevSeparation ? (_prevSeparation - separation) * Sim.TickHz : 0f;
                    _prevSeparation = separation;
                    _hasPrevSeparation = true;

                    float error = separation - gate.Target;            // positive: too far away
                    float absError = error < 0f ? -error : error;
                    float absClosing = closing < 0f ? -closing : closing;
                    if (absError <= gate.Tolerance && absClosing <= SettleSpeedMetresPerSecond)
                    {
                        _move = Vector3.zero;
                        return true;
                    }
                    // Bang-bang with a braking margin: stop pushing once the remaining error is inside the ramp-down
                    // distance the current closing speed needs (v² / 2a), otherwise the kit oscillates around the mark.
                    bool movingTheRightWay = (error > 0f && closing > 0f) || (error < 0f && closing < 0f);
                    float brakeDistance = movingTheRightWay ? absClosing * absClosing / (2f * MoveDecel) : 0f;
                    if (absError <= brakeDistance + BrakeSkinMetres) { _move = Vector3.zero; return false; }
                    _move = error > 0f ? toTarget : -toTarget;
                    return false;
                }
            }
        }

        public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
        {
            moveWorld = _move;
            aimWorld = _aim;
            guardHeld = _guardHeld;
            heavyHeld = _heavyHeld;
        }

        /// <summary>One human line per gate; ScenarioRunner logs these so an expiry is never silent.</summary>
        public string DescribeGateOutcome(int i)
        {
            TimelineGateOutcome o = _outcomes[i];
            string unit = o.Kind == TimelineGateKind.Separation ? " m" : " pts";
            StringBuilder sb = new StringBuilder(160);
            sb.Append(o.Label).Append(": ").Append(o.Kind).Append(' ');
            sb.Append(o.Result == TimelineGateResult.Reached ? "reached" : (o.Result == TimelineGateResult.BudgetExpired ? "BUDGET EXPIRED" : "OPEN LOOP (no world view)"));
            sb.Append(" target ").Append(F(o.Target)).Append(unit);
            if (o.Kind == TimelineGateKind.Separation) sb.Append(" +/- ").Append(F(o.Tolerance));
            sb.Append(" observed ").Append(float.IsNaN(o.Observed) ? "n/a" : F(o.Observed)).Append(unit);
            sb.Append(" authored tick ").Append(o.AuthoredTick).Append(" resolved ").Append(o.ResolvedTick);
            sb.Append(" waited ").Append(o.WaitedTicks).Append(" ticks");
            if (o.RowsSkipped > 0) sb.Append(", SKIPPED ").Append(o.RowsSkipped).Append(" rows");
            return sb.ToString();
        }

        /// <summary>The run's spacing evidence beside the analysis: what every gate asked for and what it measured.</summary>
        public string SpacingReportJson(string scenario, string weapon)
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.Append("{\n  \"schema\": \"").Append(SpacingSchema).Append("\",\n");
            sb.Append("  \"scenario\": \"").Append(Escape(scenario)).Append("\",\n");
            sb.Append("  \"weapon\": \"").Append(Escape(weapon)).Append("\",\n");
            sb.Append("  \"worldViewBound\": ").Append(_world != null ? "true" : "false").Append(",\n");
            sb.Append("  \"slipTicks\": ").Append(_slip.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"gates\": ").Append(Gates.Count.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"failedGates\": ").Append(FailedGateCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("  \"rows\": [\n");
            for (int i = 0; i < _outcomes.Count; i++)
            {
                TimelineGateOutcome o = _outcomes[i];
                sb.Append("    {\"label\": \"").Append(Escape(o.Label)).Append("\", \"kind\": \"").Append(o.Kind);
                sb.Append("\", \"result\": \"").Append(o.Result).Append("\", \"target\": ").Append(F(o.Target));
                sb.Append(", \"tolerance\": ").Append(F(o.Tolerance));
                sb.Append(", \"observed\": ").Append(float.IsNaN(o.Observed) ? "null" : F(o.Observed));
                sb.Append(", \"authoredTick\": ").Append(o.AuthoredTick.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"resolvedTick\": ").Append(o.ResolvedTick.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"waitedTicks\": ").Append(o.WaitedTicks.ToString(CultureInfo.InvariantCulture));
                sb.Append(", \"rowsSkipped\": ").Append(o.RowsSkipped.ToString(CultureInfo.InvariantCulture)).Append('}');
                if (i + 1 < _outcomes.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append("  ]\n}\n");
            return sb.ToString();
        }

        private static string F(float v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string Escape(string s)
        {
            return string.IsNullOrEmpty(s) ? "" : s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        /// <summary>
        /// FNV-1a over every row and gate. Two sources with equal hashes ask for the same thing; with gates present the
        /// realised stream also depends on the world, which is the point.
        /// </summary>
        public ulong ContentHash()
        {
            ulong h = RowContentHash();
            for (int i = 0; i < Gates.Count; i++)
            {
                TimelineGate g = Gates[i];
                h = Mix(h, (ulong)g.AtTick);
                h = Mix(h, (ulong)g.Kind);
                h = Mix(h, (ulong)(uint)Mathf.RoundToInt(g.Target * 1000f));
                h = Mix(h, (ulong)(uint)Mathf.RoundToInt(g.Tolerance * 1000f));
                h = Mix(h, (ulong)g.BudgetTicks);
                h = Mix(h, (ulong)g.SkipUntilTick);
            }
            return h;
        }

        /// <summary>FNV-1a over the rows alone — the part a .bwrec round-trips (a recording carries no gates).</summary>
        public ulong RowContentHash()
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < Timeline.Count; i++)
            {
                TimedIntent r = Timeline[i];
                h = Mix(h, (ulong)r.Tick);
                h = Mix(h, (ulong)r.Action);
                h = Mix(h, (ulong)r.Phase);
                h = Mix(h, (ulong)(uint)Mathf.RoundToInt(r.Move.x * 1000f)); h = Mix(h, (ulong)(uint)Mathf.RoundToInt(r.Move.z * 1000f));
                h = Mix(h, (ulong)(uint)Mathf.RoundToInt(r.Aim.x * 1000f)); h = Mix(h, (ulong)(uint)Mathf.RoundToInt(r.Aim.z * 1000f));
                h = Mix(h, r.GuardHeld ? 1UL : 0UL);
                h = Mix(h, r.HeavyHeld ? 1UL : 0UL);
                h = Mix(h, r.HeldOnly ? 1UL : 0UL);
            }
            return h;
        }

        private static ulong Mix(ulong h, ulong v)
        {
            h ^= v;
            h *= 1099511628211UL;
            return h;
        }
    }

    // ---------------------------------------------------------------- .bwrec

    [Serializable]
    public sealed class InputRecordRow
    {
        public long tick;
        public string action = "Light";
        public string phase = "Pressed";
        public float[] move = new float[3];
        public float[] aim = new float[3];
        public bool guardHeld;
        public bool heavyHeld;
        public bool heldOnly;
    }

    [Serializable]
    public sealed class InputRecordFile
    {
        public string schema = RecordedInputSource.Schema;
        public uint seed = 1u;
        public InputRecordRow[] rows = new InputRecordRow[0];
    }

    /// <summary>
    /// A .bwrec is a row list and nothing else: it carries no gates, so replaying one is always open loop. That is the
    /// honest shape for a recording — it is what a human's stick did, not a rule about what the world should be.
    /// </summary>
    public sealed class RecordedInputSource : TimelineInputSource
    {
        public const string Schema = "bellwrought.input-record/1";
        public const string Extension = ".bwrec";

        public uint Seed { get; private set; }

        public static RecordedInputSource Load(string path)
        {
            return FromJson(File.ReadAllText(path));
        }

        public static RecordedInputSource FromJson(string json)
        {
            InputRecordFile file = JsonUtility.FromJson<InputRecordFile>(json);
            if (file == null) throw new InvalidDataException("input record JSON is empty");
            if (file.schema != Schema) throw new InvalidDataException("input record schema '" + file.schema + "' is not " + Schema);
            RecordedInputSource src = new RecordedInputSource();
            src.Seed = file.seed;
            if (file.rows != null)
            {
                for (int i = 0; i < file.rows.Length; i++)
                {
                    InputRecordRow r = file.rows[i];
                    if (r == null) continue;
                    PlayerAction action;
                    InputPhase phase;
                    if (!Enum.TryParse(r.action, true, out action)) throw new InvalidDataException("row " + i + ": unknown action '" + r.action + "'");
                    if (!Enum.TryParse(r.phase, true, out phase)) throw new InvalidDataException("row " + i + ": unknown phase '" + r.phase + "'");
                    src.Add(r.tick, action, phase, V(r.move), V(r.aim, Vector3.forward), r.guardHeld, r.heavyHeld, r.heldOnly);
                }
            }
            src.SortTimeline();
            return src;
        }

        public static RecordedInputSource FromRows(uint seed, TimedIntent[] rows)
        {
            RecordedInputSource src = new RecordedInputSource();
            src.Seed = seed;
            for (int i = 0; i < rows.Length; i++) src.Add(rows[i].Tick, rows[i].Action, rows[i].Phase, rows[i].Move, rows[i].Aim, rows[i].GuardHeld, rows[i].HeavyHeld, rows[i].HeldOnly);
            src.SortTimeline();
            return src;
        }

        public string ToJson()
        {
            InputRecordFile file = new InputRecordFile { seed = Seed, rows = new InputRecordRow[Timeline.Count] };
            for (int i = 0; i < Timeline.Count; i++)
            {
                TimedIntent r = Timeline[i];
                file.rows[i] = new InputRecordRow
                {
                    tick = r.Tick, action = r.Action.ToString(), phase = r.Phase.ToString(),
                    move = new float[] { r.Move.x, r.Move.y, r.Move.z }, aim = new float[] { r.Aim.x, r.Aim.y, r.Aim.z },
                    guardHeld = r.GuardHeld, heavyHeld = r.HeavyHeld, heldOnly = r.HeldOnly,
                };
            }
            return JsonUtility.ToJson(file, true);
        }

        private static Vector3 V(float[] a)
        {
            return V(a, Vector3.zero);
        }

        private static Vector3 V(float[] a, Vector3 fallback)
        {
            if (a == null || a.Length < 3) return fallback;
            return new Vector3(a[0], a[1], a[2]);
        }
    }

    // ---------------------------------------------------------------- scripted

    public sealed class ScriptedInputSource : TimelineInputSource
    {
        public const int DefaultGapTicks = 60;
        public const long DefaultStartTick = 60;
        private const int PressLength = 3;

        // ------------------------------------------------------------ spacing

        /// <summary>The authored clusters of the full kit. Each one gets its own gate, because each one reaches differently.</summary>
        public enum KitCluster : byte
        {
            /// <summary>A single light.</summary>
            Opener = 0,
            /// <summary>light1 → light2.</summary>
            Pair = 1,
            /// <summary>light1 → light2 → light3.</summary>
            Chain = 2,
            Heavy = 3,
            Charged = 4,
            /// <summary>light1 → light2 → heavy inside the Break riposte window.</summary>
            Punish = 5,
            Utility = 6,
            /// <summary>Measured at the tick the dodge attack itself starts, not at the dodge press.</summary>
            DodgeAttack = 7,
            Art = 8,
        }

        /// <summary>
        /// Separation (player root → effigy root, planar metres) at the tick a cluster's FIRST attack is pressed, chosen
        /// so every attack in the cluster still reaches the Practice Effigy after the earlier ones have walked the
        /// player forward.
        ///
        /// Derived from the BAKED hit-shape tracks in `Data/Weapons/**/*.asset` (HitShapeSource.Baked), not from the
        /// authored `chain` band table: the chain's `a`/`b` are distances ALONG THE WEAPON from the grip, and reading
        /// them as separations is what produced the previous 1.55 / 1.75 / 2.10 (B9 report §0). For each cluster the
        /// feasible range is the intersection of [BodyContactMetres + advance, window(attack) + advance] over its
        /// attacks — `window` being the largest separation at which that attack's damaging band is still the first
        /// contact against PracticeEffigyDefinition.DefaultHurtboxes under CapsuleMath.Overlap's rule, and `advance`
        /// the authored MotionSpec forward travel of the cluster's earlier attacks. The target is the midpoint of that
        /// range, pulled no further out than BodyContactMetres + 0.55 so contact stays deep rather than grazing.
        ///
        /// The glaive's damaging band is unreachable at ANY separation with the current baked clips (the weapon is held
        /// near-vertical: track max forward Z 0.65–0.99 m against a 1.85–2.25 m Blade band), so its windows are measured
        /// on the Shaft band it can actually present. That is a data defect, not a spacing one — see the report.
        /// </summary>
        public static float StandoffMetres(WeaponId weapon, KitCluster cluster)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul:
                    switch (cluster)
                    {
                        case KitCluster.Opener: return 1.25f;
                        case KitCluster.Pair: return 1.30f;
                        case KitCluster.Chain: return 1.42f;
                        case KitCluster.Punish: return 1.42f;
                        case KitCluster.Utility: return 1.00f;
                        case KitCluster.DodgeAttack: return 1.16f;
                        default: return 1.43f;                    // Heavy, Charged, Art
                    }
                case WeaponId.ThornGlaive:
                    switch (cluster)
                    {
                        case KitCluster.Opener: return 1.14f;
                        case KitCluster.Pair: return 1.24f;
                        case KitCluster.Chain: return 1.31f;
                        case KitCluster.Heavy: return 1.06f;
                        case KitCluster.Charged: return 1.39f;
                        case KitCluster.Punish: return 1.31f;
                        case KitCluster.Utility: return 0.91f;
                        default: return 1.43f;                    // DodgeAttack, Art
                    }
                default:
                    switch (cluster)
                    {
                        case KitCluster.Opener: return 1.25f;
                        case KitCluster.Pair: return 1.35f;
                        case KitCluster.Utility: return 1.02f;
                        case KitCluster.DodgeAttack: return 1.11f;
                        case KitCluster.Art: return 1.22f;
                        default: return 1.43f;                    // Chain, Heavy, Charged, Punish
                    }
            }
        }

        /// <summary>
        /// How far a cluster's opening press may sit from <see cref="StandoffMetres"/> and still keep every attack of
        /// the cluster inside its own contact window: the smaller of 0.12 m and the distance to the nearer edge of the
        /// feasible range. The maul's chain and the glaive's chain and utility are the tight ones — their placeholder
        /// clips leave only 8–5 cm of room.
        /// </summary>
        public static float StandoffToleranceMetres(WeaponId weapon, KitCluster cluster)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul:
                    return cluster == KitCluster.Chain || cluster == KitCluster.Punish ? 0.04f : DefaultStandoffToleranceMetres;
                case WeaponId.ThornGlaive:
                    if (cluster == KitCluster.Chain || cluster == KitCluster.Punish) return 0.08f;
                    if (cluster == KitCluster.Utility) return 0.02f;
                    return DefaultStandoffToleranceMetres;
                default:
                    return DefaultStandoffToleranceMetres;
            }
        }

        /// <summary>
        /// Largest separation at which the cluster's binding attack still lands its damaging band, measured off the
        /// baked tracks. `StandoffMetres + StandoffToleranceMetres` must stay under it — asserted by KitSpacingTests, so
        /// a standoff edit that puts a weapon out of reach again fails before anyone renders a frame.
        /// </summary>
        public static float StandoffUpperBoundMetres(WeaponId weapon, KitCluster cluster)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul:
                    switch (cluster)
                    {
                        case KitCluster.Opener: return 1.63f;
                        case KitCluster.Pair: return 1.47f;
                        case KitCluster.Chain: return 1.47f;
                        case KitCluster.Heavy: return 2.80f;
                        case KitCluster.Charged: return 3.43f;
                        case KitCluster.Punish: return 1.47f;
                        case KitCluster.Utility: return 1.13f;
                        case KitCluster.DodgeAttack: return 1.44f;
                        default: return 3.65f;                    // maul.art.land
                    }
                case WeaponId.ThornGlaive:
                    switch (cluster)
                    {
                        case KitCluster.Opener: return 1.40f;
                        case KitCluster.Pair: return 1.40f;
                        case KitCluster.Chain: return 1.40f;
                        case KitCluster.Heavy: return 1.25f;
                        case KitCluster.Charged: return 1.90f;
                        case KitCluster.Punish: return 1.40f;
                        case KitCluster.Utility: return 0.93f;
                        case KitCluster.DodgeAttack: return 2.20f;
                        default: return 2.40f;                    // glaive.art.part1
                    }
                default:
                    switch (cluster)
                    {
                        case KitCluster.Opener: return 1.62f;
                        case KitCluster.Pair: return 1.62f;
                        case KitCluster.Chain: return 1.62f;
                        case KitCluster.Heavy: return 2.54f;
                        case KitCluster.Charged: return 2.58f;
                        case KitCluster.Punish: return 1.62f;
                        case KitCluster.Utility: return 1.16f;
                        case KitCluster.DodgeAttack: return 1.35f;
                        default: return 1.55f;                    // vigil.art.timeoutcut
                    }
            }
        }

        /// <summary>Smallest separation the cluster's LAST attack fires from once the earlier ones have walked the player in.</summary>
        public static float ClusterAdvanceMetres(WeaponId weapon, KitCluster cluster)
        {
            if (cluster != KitCluster.Chain && cluster != KitCluster.Punish && cluster != KitCluster.Pair) return 0f;
            float light1, light2;
            switch (weapon)
            {
                case WeaponId.GraveMaul: light1 = 0.25f; light2 = 0.25f; break;
                case WeaponId.ThornGlaive: light1 = 0.20f; light2 = 0.15f; break;
                default: light1 = 0.20f; light2 = 0.20f; break;
            }
            return cluster == KitCluster.Pair ? light1 : light1 + light2;
        }

        /// <summary>BALANCE §6.1 dodge distance multiplier.</summary>
        public static float DodgeDistanceMultiplierOf(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 0.82f;
                case WeaponId.ThornGlaive: return 1.12f;
                default: return 1f;
            }
        }

        public static float MoveSpeedMultiplierOf(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 0.88f;
                case WeaponId.ThornGlaive: return 1.08f;
                default: return 1f;
            }
        }

        /// <summary>BALANCE §2: 2.58 m over 0–0.49 s (Wave F, F-4; was 3.35), applied by the motor as MotionSpec.Progress.</summary>
        public const float DodgeTravelMetres = 2.58f;
        /// <summary>PlayerBaselineDefinition.DodgeAttackEarliestTick = TicksFromSeconds(0.40) (Wave G, G-3: was 0.39/tick 23,
        /// and it follows the i-frame end, which moved 23 → 24).</summary>
        public const int DodgeAttackEarliestTick = 24;
        /// <summary>
        /// MotionSpec.Progress of the dodge at DodgeAttackEarliestTick, on the authored dodgeEaseExponent = 2 curve
        /// (Wave F, F-7): t = (24/60)/0.49 = 0.81633 → t²/(t²+(1-t)²) = 0.95181. Was 0.92814 at tick 23 (Wave F) and
        /// 0.87845 under the hard-coded smoothstep (Wave E).
        /// </summary>
        public const float DodgeProgressAtDodgeAttack = 0.95181f;
        /// <summary>Dodge-local tick the follow-up Light is pressed at: inside the dodge, and late enough that even the plain 12-tick light buffer reaches tick 23.</summary>
        public const int DodgeAttackBufferPressTick = 12;

        /// <summary>
        /// How far a dodge carries the player before the dodge attack replaces its authored motion. The kit dodges
        /// TOWARD the effigy (PlayerStateMachine.EnterDodge takes the intent's MoveWorld; a neutral dodge goes away from
        /// the aim, which is why the follow-up used to fire from 4–6 m).
        /// </summary>
        public static float DodgeTravelBeforeAttack(WeaponId weapon)
        {
            return DodgeTravelMetres * DodgeDistanceMultiplierOf(weapon) * DodgeProgressAtDodgeAttack;
        }

        /// <summary>Separation the dodge is launched from so the dodge attack starts at its own standoff.</summary>
        public static float DodgeLaunchStandoffMetres(WeaponId weapon)
        {
            return StandoffMetres(weapon, KitCluster.DodgeAttack) + DodgeTravelBeforeAttack(weapon);
        }

        /// <summary>Where the CaptureStage puts the two actors (PracticeEffigyScenario.DefaultStandoffMetres).</summary>
        public const float EffigySeparationMetres = 1.7f;

        /// <summary>Every attack cluster must begin within this of its stated standoff unless its window is tighter (asserted by KitSpacingTests).</summary>
        public const float DefaultStandoffToleranceMetres = 0.12f;
        /// <summary>The dodge launch point only has to be good enough that the fixed dodge travel lands on the dodge-attack standoff.</summary>
        public const float LaunchToleranceMetres = 0.15f;

        /// <summary>Ticks a separation gate may spend before it gives up loudly. 3 s covers the longest walk in the kit (≈3.6 m) twice over.</summary>
        public const int SeparationBudgetTicks = 180;
        /// <summary>Ticks a Toll or stamina gate may wait. 4 s is more than a full stamina bar's regen at 30/s.</summary>
        public const int PoolBudgetTicks = 240;
        /// <summary>Authored settle pause after a short re-centre; a gate that resolves sooner simply stands still for the rest of it.</summary>
        public const int NominalRecentreTicks = 40;
        /// <summary>Authored allowance for the long walks (the dodge launch back-off and the return).</summary>
        public const int NominalWalkTicks = 90;
        /// <summary>Authored allowance for a pool gate, which is usually already satisfied.</summary>
        public const int NominalPoolTicks = 12;
        /// <summary>Extra ticks added to durationTicks so gates that run over their authored allowance still fit in the run.</summary>
        public const int SlipAllowanceTicks = 240;

        // ------------------------------------------------------------ combo windows

        /// <summary>
        /// Ticks from the light-N press to the light-(N+1) press, placed at the MIDDLE of the preceding attack's own
        /// combo window (attacks.json comboStart/comboEnd; pinned by KitSpacingTests against the data):
        ///   vigil.light1  0.34–0.52 s → ticks 20.4–31.2 → 26      vigil.light2  0.38–0.57 s → 22.8–34.2 → 28
        ///   maul.light1   0.47–0.66 s → ticks 28.2–39.6 → 34      maul.light2   0.56–0.74 s → 33.6–44.4 → 39
        ///   glaive.light1 0.31–0.46 s → ticks 18.6–27.6 → 23      glaive.light2 0.37–0.54 s → 22.2–32.4 → 27
        /// The old script used 23 / 27 for every weapon, which is the glaive's window: the maul's chain was pressed
        /// 5–12 ticks before its own window opened.
        /// </summary>
        public static int ComboPressOffsetTicks(WeaponId weapon, int fromStage)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return fromStage <= 1 ? 34 : 39;
                case WeaponId.ThornGlaive: return fromStage <= 1 ? 23 : 27;
                default: return fromStage <= 1 ? 26 : 28;
            }
        }

        /// <summary>
        /// Ticks from the light-2 press to the end of its recovery (attacks.json `recoveryEnd`): vigil 0.64 s → 38,
        /// maul 0.88 s → 53, glaive 0.60 s → 36. A Heavy is not in light-2's cancel list, so the punish cluster's heavy
        /// is pressed here rather than in the combo window, where the 12-tick heavy buffer would expire before the
        /// state machine could accept it (the maul misses by 2 ticks).
        /// </summary>
        public static int Light2RecoveryTicks(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 53;
                case WeaponId.ThornGlaive: return 36;
                default: return 38;
            }
        }

        /// <summary>Practice Effigy Break punish window (BALANCE §7): the whole punish cluster must fit inside it.</summary>
        public const int RiposteWindowTicks = 144;

        /// <summary>Stamina a full light chain costs (attacks.json `stamina`), so the chain gate never presses into a refusal.</summary>
        public static float ChainStaminaCost(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 69f;      // 20 + 22 + 27
                case WeaponId.ThornGlaive: return 45f;    // 13 + 14 + 18
                default: return 48f;                      // 14 + 15 + 19
            }
        }

        /// <summary>Stamina the Break punish cluster costs (light + light + heavy).</summary>
        public static float PunishStaminaCost(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 76f;      // 20 + 22 + 34
                case WeaponId.ThornGlaive: return 52f;    // 13 + 14 + 25
                default: return 56f;                      // 14 + 15 + 27
            }
        }

        /// <summary>Stamina a charged heavy costs.</summary>
        public static float ChargedStaminaCost(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 44f;
                case WeaponId.ThornGlaive: return 33f;
                default: return 35f;
            }
        }

        /// <summary>Toll the Weapon Art costs (BALANCE §4; PlayerResources.CanAffordArt needs the meter full).</summary>
        public const float WeaponArtTollCost = 100f;

        // ------------------------------------------------------------ the kit

        /// <summary>
        /// Every move in catalog order (A6 §3.2), rebuilt for fix wave 3 (B9). What changed against fix wave 2:
        ///   * approach is CLOSED LOOP. A row no longer walks a guessed number of ticks; a Separation gate walks until
        ///     the measured separation is within StandoffToleranceMetres of the standoff and the approach has stopped.
        ///     The old Recentre assumed the kit was 0.45 m too FAR and always walked forward, so every re-centre pushed
        ///     it further in until the soft-body push stopped it at ~0.98 m.
        ///   * the standoffs themselves are re-derived from the baked tracks (see StandoffMetres).
        ///   * the chain presses sit in each weapon's OWN combo window (ComboPressOffsetTicks).
        ///   * the dodge is aimed at the effigy and launched from standoff + the dodge's own travel, so the dodge
        ///     attack starts at a distance it can reach from; the utility gets its own, closer gate.
        ///   * stamina gates sit before the expensive clusters, and the Weapon Art is gated on the Toll it costs — if
        ///     the meter is short the Art row is SKIPPED and flagged rather than pressed into a refusal.
        /// </summary>
        public static ScriptedInputSource FullKit(int gapTicks = DefaultGapTicks, long startTick = DefaultStartTick)
        {
            return FullKit(WeaponId.VigilBlade, gapTicks, startTick);
        }

        public static ScriptedInputSource FullKit(WeaponId weapon, int gapTicks = DefaultGapTicks, long startTick = DefaultStartTick)
        {
            ScriptedInputSource s = new ScriptedInputSource();
            Vector3 aim = Vector3.forward;            // the effigy stands north of the player in CaptureStage
            float launch = DodgeLaunchStandoffMetres(weapon);
            int combo1 = ComboPressOffsetTicks(weapon, 1);
            int combo2 = ComboPressOffsetTicks(weapon, 2);
            long t = startTick;
            s.Held(0, Vector3.zero, aim);

            // Close to the opener's standoff before the first swing. The scene starts the pair at 1.7 m.
            t = s.Reach(t, weapon, KitCluster.Opener, "approach.opening");

            t = s.Press(t, PlayerAction.Light, aim) + gapTicks;                                                    // light 1
            t = s.Reach(t, weapon, KitCluster.Pair, "recentre.light1-2");
            t = s.Press(t, PlayerAction.Light, aim);
            t = s.Press(t + combo1 - PressLength, PlayerAction.Light, aim) + gapTicks;                             // light 1 → 2
            t = s.Pool(t, TimelineGateKind.Stamina, ChainStaminaCost(weapon), "stamina.full-chain");
            t = s.Reach(t, weapon, KitCluster.Chain, "recentre.full-chain");
            t = s.Press(t, PlayerAction.Light, aim);
            t = s.Press(t + combo1 - PressLength, PlayerAction.Light, aim);
            t = s.Press(t + combo2 - PressLength, PlayerAction.Light, aim) + gapTicks;                             // full chain
            t = s.Reach(t, weapon, KitCluster.Heavy, "recentre.heavy");
            t = s.Press(t, PlayerAction.Heavy, aim) + gapTicks + 30;                                               // heavy
            t = s.Pool(t, TimelineGateKind.Stamina, ChargedStaminaCost(weapon), "stamina.charged");
            t = s.Reach(t, weapon, KitCluster.Charged, "recentre.charged");
            t = s.Hold(t, PlayerAction.Heavy, 100, aim, false, true) + gapTicks + 40;                              // charged (hold ≥ 1.0 s)

            // The charged hit is what Breaks the effigy. Stay in and PUNISH inside the 2.4 s riposte window instead of
            // dodging out of it: two lights and a heavy land well inside 144 ticks.
            t = s.Pool(t, TimelineGateKind.Stamina, PunishStaminaCost(weapon), "stamina.punish");
            t = s.Reach(t, weapon, KitCluster.Punish, "recentre.punish");
            t = s.Press(t, PlayerAction.Light, aim);                                                               // punish 1 (riposte window)
            t = s.Press(t + combo1 - PressLength, PlayerAction.Light, aim);                                        // punish 2, inside light1's combo window
            // The heavy waits for light2's recovery to end: Heavy is not in light2's cancel list and the 12-tick heavy
            // buffer expires before the state machine would accept it (the maul misses by 2 ticks).
            t = s.Press(t + Light2RecoveryTicks(weapon) - PressLength, PlayerAction.Heavy, aim) + gapTicks + 20;    // punish 3

            // Defensive cluster.
            t = s.Reach(t, weapon, KitCluster.Opener, "recentre.dodge");
            t = s.Press(t, PlayerAction.Dodge, aim) + gapTicks;                                                    // dodge (neutral: away from the aim)

            // Dodge attack: back off to the dodge-attack standoff PLUS the dodge's own travel, dodge TOWARD the effigy,
            // and let the Light press buffer — PlayerStateMachine holds a Light pressed during a dodge until
            // DodgeAttackEarliestTick, so the follow-up starts from a distance the model can state.
            t = s.ReachRaw(t, launch, LaunchToleranceMetres, NominalWalkTicks, "launch.dodge-attack");
            long dodgePress = t;
            s.PressMoving(dodgePress, PlayerAction.Dodge, aim, aim);
            t = s.Press(dodgePress + DodgeAttackBufferPressTick, PlayerAction.Light, aim) + gapTicks;              // dodge attack
            t = s.Reach(t, weapon, KitCluster.Opener, "recentre.guard");
            t = s.Hold(t, PlayerAction.Guard, 30, aim, true, false) + gapTicks;                                    // guard hold / release
            t = s.Reach(t, weapon, KitCluster.Utility, "recentre.utility");
            t = s.Press(t, PlayerAction.Utility, aim) + gapTicks;                                                  // utility
            t = s.Reach(t, weapon, KitCluster.Art, "recentre.art");

            // Weapon Art. The Toll gate is the honest half of the seeded meter (ScenarioCatalog.SeededArtToll): if the
            // account is short the press is dropped, not fired into a refusal sound.
            long artPress = t;
            long artEnd = artPress + PressLength + 1;
            s.AddGate(new TimelineGate(artPress - 1, TimelineGateKind.Toll, WeaponArtTollCost, 0f, PoolBudgetTicks, artEnd, "toll.weapon-art"));
            t = s.Press(artPress, PlayerAction.WeaponArt, aim) + gapTicks + 90;                                    // Weapon Art
            t = s.Press(t, PlayerAction.Phial, aim) + gapTicks + 30;                                               // phial
            t = s.Press(t, PlayerAction.HardLock, aim) + gapTicks;                                                 // lock on
            t = s.Press(t, PlayerAction.HardLock, aim) + gapTicks;                                                 // lock off
            s.SortTimeline();
            return s;
        }

        public static int FullKitDurationTicks()
        {
            return FullKitDurationTicks(WeaponId.VigilBlade);
        }

        public static int FullKitDurationTicks(WeaponId weapon)
        {
            ScriptedInputSource s = FullKit(weapon);
            return (int)(s.LastTick + DefaultGapTicks * 2 + SlipAllowanceTicks);
        }

        // ------------------------------------------------------------ the boss kit (Wave H, H6)

        /// <summary>
        /// Separation tolerance for a boss approach. Three times the Lab kit's, because the target MOVES: a gate held
        /// to 0.12 m against a charging hound never settles, and a gate that can never be reached is not evidence of
        /// anything. Widening it costs contact-tick precision, which is why the kit captures keep the tight one.
        /// </summary>
        public const float BossStandoffToleranceMetres = 0.35f;

        /// <summary>Ticks a boss approach may spend. Longer than the Lab's 180: the target is walking away from it.</summary>
        public const int BossSeparationBudgetTicks = 300;

        /// <summary>Attack cycles the boss kit performs. Six chains plus six heavies is 12+ hits in a 60 s capture.</summary>
        public const int BossKitCycles = 6;

        /// <summary>Ticks the boss kit runs for: 60 s, matching the other morrowfang-* scenarios.</summary>
        public const int BossKitDurationTicks = 3600;

        /// <summary>
        /// WAVE H (H6). THE CAPTURE THE PROJECT HAS NEVER TAKEN. ScenarioCatalog hard-coded input.file = "idle" for
        /// every boss scenario, so every Morrowfang capture in the project's history is the player standing still —
        /// which is why MASTER_PROMPT 16.10's "visible-contact accuracy for Morrowfang" has no player-side evidence
        /// at all, and why the one boss capture's CONTACT_LATE count was boss-to-player hits nothing could measure.
        ///
        /// This script makes the player FIGHT: lock on, close to the weapon's own opener standoff, run a light chain,
        /// back the heavy onto it, dodge, and repeat. Every approach is closed loop through the same Separation gate
        /// the Lab kit uses, so it tracks a boss that moves — with a wider tolerance and a longer budget, because it
        /// is chasing rather than re-centring on a frozen effigy.
        ///
        /// It is NOT the full kit: no Weapon Art (the Toll is not seeded here and must not be), no utility, no phial.
        /// Those are move-list coverage, and this scenario exists to put the player's blade on the boss.
        /// </summary>
        public static ScriptedInputSource BossKit(WeaponId weapon, int cycles = BossKitCycles, long startTick = DefaultStartTick)
        {
            ScriptedInputSource s = new ScriptedInputSource();
            Vector3 aim = Vector3.forward;
            int combo1 = ComboPressOffsetTicks(weapon, 1);
            int combo2 = ComboPressOffsetTicks(weapon, 2);
            long t = startTick;
            s.Held(0, Vector3.zero, aim);

            // Lock on first and stay locked. A scripted aim vector cannot follow a boss that circles; the hard lock
            // is the same one a player uses, and it is the only aim authority in the kit that tracks.
            t = s.Press(t, PlayerAction.HardLock, aim) + 30;

            for (int c = 0; c < cycles; c++)
            {
                string tag = "." + (c + 1);
                t = s.BossReach(t, weapon, KitCluster.Chain, "approach.chain" + tag);
                t = s.Press(t, PlayerAction.Light, aim);
                t = s.Press(t + combo1 - PressLength, PlayerAction.Light, aim);
                t = s.Press(t + combo2 - PressLength, PlayerAction.Light, aim) + DefaultGapTicks;
                t = s.Pool(t, TimelineGateKind.Stamina, ChainStaminaCost(weapon), "stamina.chain" + tag);
                t = s.BossReach(t, weapon, KitCluster.Heavy, "approach.heavy" + tag);
                t = s.Press(t, PlayerAction.Heavy, aim) + DefaultGapTicks + 30;
                // Get out before the answer arrives. A dead player stops producing contact evidence halfway through.
                s.PressMoving(t, PlayerAction.Dodge, -aim, aim);
                t += DefaultGapTicks;
            }
            s.SortTimeline();
            return s;
        }

        /// <summary>A Separation gate sized for a moving target (see BossStandoffToleranceMetres).</summary>
        private long BossReach(long tick, WeaponId weapon, KitCluster cluster, string label)
        {
            AddGate(new TimelineGate(tick, TimelineGateKind.Separation, StandoffMetres(weapon, cluster),
                BossStandoffToleranceMetres, BossSeparationBudgetTicks, 0L, label));
            return tick + NominalRecentreTicks;
        }

        /// <summary>Stand still; used by boss scenarios and the loop scripts.</summary>
        public static ScriptedInputSource Idle()
        {
            ScriptedInputSource s = new ScriptedInputSource();
            s.Held(0, Vector3.zero, Vector3.forward);
            return s;
        }

        /// <summary>Light attack every 90 ticks for <paramref name="ticks"/> (memory loop / steady-state allocation runs).</summary>
        public static ScriptedInputSource Loop(long ticks, int period = 90)
        {
            ScriptedInputSource s = new ScriptedInputSource();
            s.Held(0, Vector3.zero, Vector3.forward);
            if (ticks <= 0) ticks = 60L * 60L * 30L;
            for (long t = 60; t < ticks; t += period) s.Press(t, PlayerAction.Light, Vector3.forward);
            s.SortTimeline();
            return s;
        }

        public static ScriptedInputSource ForScenario(ScenarioDefinition def)
        {
            string file = def != null && def.input != null ? def.input.file : "";
            WeaponId weapon = ScenarioCatalog.WeaponFromToken(def != null && def.player != null ? def.player.weapon : "");
            switch (file)
            {
                case "fullkit": return FullKit(weapon);
                case "bosskit": return BossKit(weapon);
                case "loop": return Loop(def.durationTicks);
                default: return Idle();
            }
        }

        // ------------------------------------------------------------ authoring helpers

        /// <summary>
        /// Places a Separation gate: from here the kit walks (closed loop) until it stands <paramref name="metres"/> from
        /// the effigy, then stops. Returns the tick the next row may be authored at — the nominal allowance, which a gate
        /// that settles early simply spends standing still, and which a slow gate slips past.
        /// </summary>
        private long Reach(long tick, WeaponId weapon, KitCluster cluster, string label)
        {
            return ReachRaw(tick, StandoffMetres(weapon, cluster), StandoffToleranceMetres(weapon, cluster), NominalRecentreTicks, label);
        }

        private long ReachRaw(long tick, float metres, float tolerance, int nominalTicks, string label)
        {
            AddGate(new TimelineGate(tick, TimelineGateKind.Separation, metres, tolerance, SeparationBudgetTicks, 0L, label));
            return tick + nominalTicks;
        }

        /// <summary>Places a Toll or stamina gate that waits (it never steers) and never skips rows.</summary>
        private long Pool(long tick, TimelineGateKind kind, float points, string label)
        {
            AddGate(new TimelineGate(tick, kind, points, 0f, PoolBudgetTicks, 0L, label));
            return tick + NominalPoolTicks;
        }

        private void Held(long tick, Vector3 move, Vector3 aim)
        {
            Add(tick, PlayerAction.Interact, InputPhase.Held, move, aim, false, false, true);
        }

        private long Press(long tick, PlayerAction action, Vector3 aim)
        {
            Add(tick, action, InputPhase.Pressed, Vector3.zero, aim, false, false, false);
            Add(tick + PressLength, action, InputPhase.Released, Vector3.zero, aim, false, false, false);
            return tick + PressLength;
        }

        /// <summary>
        /// A press that carries a stick direction. Only the dodge needs it: PlayerStateMachine.EnterDodge takes the
        /// intent's MoveWorld, and a neutral dodge goes away from the aim. The release row clears the stick again so the
        /// player does not keep walking after the dodge ends.
        /// </summary>
        private long PressMoving(long tick, PlayerAction action, Vector3 move, Vector3 aim)
        {
            Add(tick, action, InputPhase.Pressed, move, aim, false, false, false);
            Add(tick + PressLength, action, InputPhase.Released, Vector3.zero, aim, false, false, false);
            return tick + PressLength;
        }

        private long Hold(long tick, PlayerAction action, int ticks, Vector3 aim, bool guard, bool heavy)
        {
            Add(tick, action, InputPhase.Pressed, Vector3.zero, aim, guard, heavy, false);
            Add(tick + ticks, action, InputPhase.Released, Vector3.zero, aim, false, false, false);
            return tick + ticks;
        }
    }
}
