// Bellwrought.Capture — deterministic IInputSource implementations (SHARED_CONTRACTS §3: live and recorded sources feed
// the same InputBuffer.Ingest). RecordedInputSource replays a .bwrec JSON; ScriptedInputSource builds the full-kit and
// loop scripts in code. Intents are emitted once, in tick order, with PressTick = authored tick and ObservedTick = the
// clock tick at drain time; held vectors persist between rows exactly like a held stick.
using System;
using System.Collections.Generic;
using System.IO;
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

    public abstract class TimelineInputSource : IInputSource
    {
        protected readonly List<TimedIntent> Timeline = new List<TimedIntent>(256);
        private ICombatClock _clock;
        private int _cursor;
        private Vector3 _move;
        private Vector3 _aim = Vector3.forward;
        private bool _guardHeld;
        private bool _heavyHeld;
        private long _drained;

        public bool IsPlayback => true;
        public int Count => Timeline.Count;
        public int Cursor => _cursor;
        public long DrainedIntents => _drained;
        public long LastTick => Timeline.Count > 0 ? Timeline[Timeline.Count - 1].Tick : -1;
        public TimedIntent Get(int i) => Timeline[i];

        /// <summary>The source reads the authoritative tick at drain time; it never advances time itself.</summary>
        public void Attach(ICombatClock clock)
        {
            _clock = clock;
        }

        /// <summary>Tick override for tests without a clock.</summary>
        public long ForcedTick = -1;

        private long CurrentTick => ForcedTick >= 0 ? ForcedTick : (_clock != null ? _clock.Tick : 0);

        public void Reset()
        {
            _cursor = 0;
            _move = Vector3.zero;
            _aim = Vector3.forward;
            _guardHeld = false;
            _heavyHeld = false;
            _drained = 0;
        }

        protected void Add(long tick, PlayerAction action, InputPhase phase, Vector3 move, Vector3 aim, bool guardHeld, bool heavyHeld, bool heldOnly)
        {
            Timeline.Add(new TimedIntent(tick, action, phase, move, aim, guardHeld, heavyHeld, heldOnly));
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
        }

        public int Drain(Span<InputIntent> into)
        {
            long tick = CurrentTick;
            int n = 0;
            while (_cursor < Timeline.Count && Timeline[_cursor].Tick <= tick)
            {
                TimedIntent row = Timeline[_cursor];
                _move = row.Move;
                _aim = row.Aim;
                _guardHeld = row.GuardHeld;
                _heavyHeld = row.HeavyHeld;
                if (row.HeldOnly)
                {
                    _cursor++;
                    continue;
                }
                if (n >= into.Length) break; // the rest is drained next tick, still in order
                into[n++] = new InputIntent(row.Action, row.Phase, row.Tick, tick, row.Move, row.Aim, row.GuardHeld, row.HeavyHeld, true);
                _cursor++;
                _drained++;
            }
            return n;
        }

        public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
        {
            moveWorld = _move;
            aimWorld = _aim;
            guardHeld = _guardHeld;
            heavyHeld = _heavyHeld;
        }

        /// <summary>FNV-1a over every row: two sources with equal hashes produce identical intent streams.</summary>
        public ulong ContentHash()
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

        /// <summary>Every move in catalog order with 60-tick gaps (A6 §3.2): lights, chain, heavy, charged, dodge, dodge attack, guard, utility, art, phial, lock.</summary>
        public static ScriptedInputSource FullKit(int gapTicks = DefaultGapTicks, long startTick = DefaultStartTick)
        {
            ScriptedInputSource s = new ScriptedInputSource();
            Vector3 aim = Vector3.forward; // the effigy stands north of the player in CaptureStage
            long t = startTick;
            s.Held(0, Vector3.zero, aim);
            t = s.Press(t, PlayerAction.Light, aim) + gapTicks;                       // light 1
            t = s.Press(t, PlayerAction.Light, aim); t = s.Press(t + 20, PlayerAction.Light, aim) + gapTicks;   // light 1 → 2
            t = s.Press(t, PlayerAction.Light, aim); t = s.Press(t + 20, PlayerAction.Light, aim); t = s.Press(t + 22, PlayerAction.Light, aim) + gapTicks; // full chain
            t = s.Press(t, PlayerAction.Heavy, aim) + gapTicks + 30;                  // heavy
            t = s.Hold(t, PlayerAction.Heavy, 100, aim, false, true) + gapTicks + 40; // charged (hold ≥ 1.0 s)
            t = s.Press(t, PlayerAction.Dodge, aim) + gapTicks;                        // dodge
            t = s.Press(t, PlayerAction.Dodge, aim); t = s.Press(t + 26, PlayerAction.Light, aim) + gapTicks; // dodge attack
            t = s.Hold(t, PlayerAction.Guard, 30, aim, true, false) + gapTicks;        // guard hold / release
            t = s.Press(t, PlayerAction.Utility, aim) + gapTicks;                      // utility
            t = s.Press(t, PlayerAction.WeaponArt, aim) + gapTicks + 60;               // Weapon Art (Toll 100 set by the scenario)
            t = s.Press(t, PlayerAction.Phial, aim) + gapTicks + 30;                   // phial
            t = s.Press(t, PlayerAction.HardLock, aim) + gapTicks;                     // lock on
            t = s.Press(t, PlayerAction.HardLock, aim) + gapTicks;                     // lock off
            s.SortTimeline();
            return s;
        }

        public static int FullKitDurationTicks()
        {
            ScriptedInputSource s = FullKit();
            return (int)(s.LastTick + DefaultGapTicks * 2);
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
            switch (file)
            {
                case "fullkit": return FullKit();
                case "loop": return Loop(def.durationTicks);
                default: return Idle();
            }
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

        private long Hold(long tick, PlayerAction action, int ticks, Vector3 aim, bool guard, bool heavy)
        {
            Add(tick, action, InputPhase.Pressed, Vector3.zero, aim, guard, heavy, false);
            Add(tick + ticks, action, InputPhase.Released, Vector3.zero, aim, false, false, false);
            return tick + ticks;
        }
    }
}
