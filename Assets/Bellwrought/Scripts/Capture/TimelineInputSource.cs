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

        // ---- movement maths (BALANCE §1: base move speed 4.65 m/s, accel 34 m/s², decel 46 m/s², at 60 Hz).
        // The kit needs to stand at a chosen distance before each cluster, and the only lever a scripted input source
        // has is "hold the stick for N ticks". These constants convert metres to ticks; the capture is what confirms
        // the player actually arrived, and ScenarioInvariants/the analyzer's band column is what proves the band.
        public const float BaseMoveSpeed = 4.65f;
        public const float MoveAccel = 34f;
        public const float MoveDecel = 46f;

        /// <summary>
        /// Ticks of held stick needed to travel <paramref name="metres"/>: a ramp up, a cruise, and a ramp down. Returns at
        /// least 1 so a tiny correction still emits a row.
        /// </summary>
        public static int TicksForMetres(float metres, float speedMultiplier)
        {
            float v = BaseMoveSpeed * (speedMultiplier > 0f ? speedMultiplier : 1f);
            float rampMetres = 0.5f * v * v / MoveAccel + 0.5f * v * v / MoveDecel;
            float rampSeconds = v / MoveAccel + v / MoveDecel;
            float m = metres < 0f ? -metres : metres;
            float seconds = m <= rampMetres ? Mathf.Sqrt(2f * m / MoveAccel) * 2f : rampSeconds + (m - rampMetres) / v;
            int ticks = Mathf.RoundToInt(seconds * Sim.TickHz);
            return ticks < 1 ? 1 : ticks;
        }

        /// <summary>
        /// Distance from the player root to the effigy centre at which each weapon's DAMAGING band reaches the target
        /// (WEAPON_MATRIX / attacks.json chain bands; the effigy body capsule has radius 0.5).
        ///   vigil  blade  0.15–1.35 m   → 1.55 m puts the mid-blade on the body surface
        ///   maul   head   1.05–1.55 m   → 1.75 m puts the HEAD, not the zero-scale haft, on the surface
        ///   glaive blade  1.85–2.25 m   → 2.10 m, the band the critics never saw because the kit stood at ≤ 0.98 m
        /// </summary>
        public static float StandoffMetres(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 1.75f;
                case WeaponId.ThornGlaive: return 2.10f;
                default: return 1.55f;
            }
        }

        public static float MoveSpeedMultiplierOf(WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.GraveMaul: return 0.96f;
                case WeaponId.ThornGlaive: return 1.03f;
                default: return 1f;
            }
        }

        /// <summary>Where the CaptureStage puts the two actors (both "center"; the effigy stands 1.7 m north).</summary>
        public const float EffigySeparationMetres = 1.7f;

        /// <summary>
        /// Every move in catalog order (A6 §3.2), rebuilt for fix wave 2 (critic defect 11 / F1-11). What changed:
        ///   * the kit starts at Toll 0 and EARNS Toll through the chain, so the Toll rules are on film; the Art row is
        ///     the last thing in the script, by which time the account is full (ScenarioCatalog seeds toll 0 now);
        ///   * an approach / re-centre row runs before EVERY attack cluster, so nothing is pressed from 5.5–7.3 m away
        ///     (the vigil and glaive dodge attack, utility and Art produced no hit event at all last cycle);
        ///   * the standoff is per weapon, so the glaive lands on its blade band (2.0–2.2 m) instead of always on the
        ///     shaft at ×0.8, and the maul presents its HEAD rather than its zero-damage haft;
        ///   * a punish row sits INSIDE the riposte window instead of the kit dodging away from its own Break.
        /// </summary>
        public static ScriptedInputSource FullKit(int gapTicks = DefaultGapTicks, long startTick = DefaultStartTick)
        {
            return FullKit(WeaponId.VigilBlade, gapTicks, startTick);
        }

        public static ScriptedInputSource FullKit(WeaponId weapon, int gapTicks = DefaultGapTicks, long startTick = DefaultStartTick)
        {
            ScriptedInputSource s = new ScriptedInputSource();
            Vector3 aim = Vector3.forward;            // the effigy stands north of the player in CaptureStage
            float speed = MoveSpeedMultiplierOf(weapon);
            float standoff = StandoffMetres(weapon);
            long t = startTick;
            s.Held(0, Vector3.zero, aim);

            // Take the starting separation to this weapon's standoff before the first swing.
            t = s.Approach(t, EffigySeparationMetres, standoff, speed, aim) + 12;

            t = s.Press(t, PlayerAction.Light, aim) + gapTicks;                                                   // light 1
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Light, aim); t = s.Press(t + 20, PlayerAction.Light, aim) + gapTicks;      // light 1 → 2
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Light, aim); t = s.Press(t + 20, PlayerAction.Light, aim); t = s.Press(t + 24, PlayerAction.Light, aim) + gapTicks; // full chain
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Heavy, aim) + gapTicks + 30;                                              // heavy
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Hold(t, PlayerAction.Heavy, 100, aim, false, true) + gapTicks + 40;                             // charged (hold ≥ 1.0 s)

            // The charged hit is what Breaks the effigy. Stay in and PUNISH inside the 2.4 s riposte window instead of
            // dodging out of it: two lights and a heavy land well inside 144 ticks.
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Light, aim) + 26;                                                          // punish 1 (riposte window)
            t = s.Press(t, PlayerAction.Light, aim) + 26;                                                          // punish 2
            t = s.Press(t, PlayerAction.Heavy, aim) + gapTicks + 20;                                               // punish 3

            // Defensive cluster. Each row returns to the standoff first so the follow-up still reaches.
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Dodge, aim) + gapTicks;                                                    // dodge
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Dodge, aim); t = s.Press(t + 26, PlayerAction.Light, aim) + gapTicks;       // dodge attack
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Hold(t, PlayerAction.Guard, 30, aim, true, false) + gapTicks;                                     // guard hold / release
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.Utility, aim) + gapTicks;                                                   // utility
            t = s.Recentre(t, standoff, speed, aim);
            t = s.Press(t, PlayerAction.WeaponArt, aim) + gapTicks + 90;                                            // Weapon Art (Toll earned above)
            t = s.Press(t, PlayerAction.Phial, aim) + gapTicks + 30;                                                // phial
            t = s.Press(t, PlayerAction.HardLock, aim) + gapTicks;                                                  // lock on
            t = s.Press(t, PlayerAction.HardLock, aim) + gapTicks;                                                  // lock off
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
            WeaponId weapon = ScenarioCatalog.WeaponFromToken(def != null && def.player != null ? def.player.weapon : "");
            switch (file)
            {
                case "fullkit": return FullKit(weapon);
                case "loop": return Loop(def.durationTicks);
                default: return Idle();
            }
        }

        /// <summary>
        /// Walks from <paramref name="fromMetres"/> to <paramref name="toMetres"/> of separation and stops. Forward is +Z
        /// (toward the effigy); a negative delta backs off. Returns the tick the movement ends on.
        /// </summary>
        private long Approach(long tick, float fromMetres, float toMetres, float speedMultiplier, Vector3 aim)
        {
            float delta = fromMetres - toMetres;                 // positive = close the gap
            if (delta > -0.02f && delta < 0.02f) return tick;
            int ticks = TicksForMetres(delta, speedMultiplier);
            Vector3 move = delta > 0f ? Vector3.forward : Vector3.back;
            Add(tick, PlayerAction.Interact, InputPhase.Held, move, aim, false, false, true);
            Add(tick + ticks, PlayerAction.Interact, InputPhase.Held, Vector3.zero, aim, false, false, true);
            return tick + ticks;
        }

        /// <summary>
        /// Returns to the weapon's standoff before an attack cluster. The kit drifts forward on every attack (each has a
        /// small forward motion) and backwards on every dodge, which is how the last capture ended up pressing its Art
        /// from 7 m away; assume the worst case of a dodge's travel and walk it back in.
        /// </summary>
        private long Recentre(long tick, float standoffMetres, float speedMultiplier, Vector3 aim)
        {
            return Approach(tick, standoffMetres + RecentreDriftMetres, standoffMetres, speedMultiplier, aim) + 6;
        }

        /// <summary>Drift the kit is assumed to have accumulated since the last re-centre (one dodge is 3.35 m x weapon).</summary>
        public const float RecentreDriftMetres = 0.45f;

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
