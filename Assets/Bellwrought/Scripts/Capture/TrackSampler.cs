// Bellwrought.Capture — samples the simulation's active hit shapes for the *current tick* (fix wave 2, critic defect 3b:
// the overlay and the analysis carried the window's start pose, identical across ticks). The player's baked/synthesized
// HitShapeTrack is sampled exactly the way HitDetection sweeps it (TryGetLocal(local tick) transformed by the sim root
// pose at the tick, plus the previous tick's pose for the swept segment); boss-side IActiveHitShapeSource shapes are read
// through their own per-tick accessor. Read-only over combat truth; zero allocation after the first tick.
using Bellwrought.Bosses;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class TrackSampler
    {
        public const int MaxShapes = 16;

        public struct Shape
        {
            public CombatantId Owner;
            public int AttackIdHash;
            public AttackInstanceId Instance;
            public Capsule Now;
            public Capsule Prev;
            public ContactBand Band;
            public int Link;
            public int Window;
            /// <summary>Ticks since the window opened (0 on the opening tick).</summary>
            public int ActiveWindowTick;
            public bool Boss;
        }

        private readonly Shape[] _shapes = new Shape[MaxShapes];
        private int _count;

        public int Count => _count;
        public Shape Get(int i) => _shapes[i];

        /// <summary>Test seam: appends a shape as if a track had produced it (Tests/PlayMode/Capture drives the ledger with these).</summary>
        public void PushForTest(Shape shape)
        {
            if (_count < MaxShapes) _shapes[_count++] = shape;
        }

        public void Clear()
        {
            _count = 0;
        }

        /// <summary>Rebuilds the shape list for <paramref name="tick"/> from the player (IAttackTrackSource) and the target (IActiveHitShapeSource); either may be null.</summary>
        public int Sample(ICombatant player, ICombatant target, long tick)
        {
            _count = 0;
            IAttackTrackSource source = player as IAttackTrackSource;
            if (source != null && !source.IsDead) SamplePlayer(source, tick);
            IActiveHitShapeSource boss = target as IActiveHitShapeSource;
            if (boss != null && !boss.IsDead) SampleBoss(boss, tick);
            return _count;
        }

        private void SamplePlayer(IAttackTrackSource source, long tick)
        {
            AttackDefinition def = source.ActiveDefinition;
            if (def == null) return;
            HitShapeTrack track = def.HitShapes;
            if (track == null || track.IsEmpty) return;
            long local = tick - source.ActiveAttackStartTick;
            if (local < 0) return;
            Vector3 p0, p1; float y0, y1;
            source.GetRootPose(tick - 1, out p0, out y0);
            source.GetRootPose(tick, out p1, out y1);
            for (int w = 0; w < def.ActiveWindowCount; w++)
            {
                int start = def.ActiveStartTick(w);
                int end = def.ActiveEndTick(w);
                if (local < start || local >= end) continue;
                int prevLocal = local > start ? (int)local - 1 : (int)local;
                HitWindow window = def.ActiveWindow(w);
                AttackInstanceId instance = source.InstanceForWindow(w);
                for (int c = 0; c < track.ChainLength && _count < MaxShapes; c++)
                {
                    if (track.ShapeSetOf(c) != window.shapeSetIndex) continue;
                    Capsule l0, l1; ContactBand band0, band;
                    if (!track.TryGetLocal((int)local, c, out l1, out band)) continue;
                    if (!track.TryGetLocal(prevLocal, c, out l0, out band0)) l0 = l1;
                    Capsule w1 = CapsuleMath.ToWorld(in l1, p1, y1);
                    Capsule w0 = prevLocal == local ? w1 : CapsuleMath.ToWorld(in l0, p0, y0);
                    _shapes[_count++] = new Shape
                    {
                        Owner = source.Id, AttackIdHash = def.IdHash, Instance = instance, Now = w1, Prev = w0, Band = band,
                        Link = c, Window = w, ActiveWindowTick = (int)local - start, Boss = false,
                    };
                }
            }
        }

        private void SampleBoss(IActiveHitShapeSource boss, long tick)
        {
            int n = boss.ActiveHitShapeCount;
            ActiveAttackView view;
            bool hasView = boss.TryGetActiveAttack(out view);
            for (int i = 0; i < n && _count < MaxShapes; i++)
            {
                Capsule now, prev; ContactBand band, bandPrev;
                boss.GetActiveHitShape(i, tick, 0f, out now, out band);
                boss.GetActiveHitShape(i, tick - 1, 0f, out prev, out bandPrev);
                if (now.Radius <= 0f) continue;
                _shapes[_count++] = new Shape
                {
                    Owner = boss.Id, AttackIdHash = hasView ? view.AttackIdHash : 0, Instance = hasView ? view.Instance : boss.CurrentInstance,
                    Now = now, Prev = prev, Band = band, Link = i, Window = hasView ? view.ActiveWindowIndex : 0, ActiveWindowTick = -1, Boss = true,
                };
            }
        }
    }
}
