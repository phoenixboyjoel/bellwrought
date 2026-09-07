// Bellwrought.Hub — §14.2 station 3 / §14.5. The effigy standing in the cloister is the real Practice Effigy prefab
// (Prefabs/Bosses/PracticeEffigy.prefab, B5's), instantiated once, bound to the Bootstrap driver and registered with the
// hub's CombatWorld by HubSceneRoot — the same object the Combat Lab fights, not a hub-only copy of it.
// Interact cycles the §14.5 training modes that the effigy actually implements today: passive target → guarding target
// → telegraphed swing → perfect-guard trainer. Modes the effigy does not implement yet are not offered.
using Bellwrought.Bosses;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class PracticeEffigyStation : HubStation
    {
        private static readonly EffigyBehaviour[] s_cycle =
        {
            EffigyBehaviour.Idle,
            EffigyBehaviour.Guarding,
            EffigyBehaviour.TelegraphedSwing,
            EffigyBehaviour.PerfectGuardTrainer,
        };

        public override StationKind Kind => StationKind.PracticeEffigy;
        public override string Title => "The Practice Effigy";

        public override string StatusLine
        {
            get
            {
                PracticeEffigy e = Context != null ? Context.Effigy : null;
                if (e == null) return "The effigy is not in this scene (Prefabs/Bosses/PracticeEffigy.prefab missing at generation).";
                if (!e.IsBound) return "Standing, but not bound to the simulation clock.";
                return "Mode: " + Describe(e.Behaviour) + "   swings " + e.SwingCount + "   guarded " + e.GuardedHits
                    + (e.IsBroken ? "   BROKEN" : "");
            }
        }

        public override string PromptLine => CanInteract ? "Change mode — " + Describe(NextBehaviour()) : "";
        public override bool CanInteract => Context != null && Context.Effigy != null && Context.Effigy.IsBound;

        public override void Interact()
        {
            PracticeEffigy e = Context.Effigy;
            EffigyBehaviour next = NextBehaviour();
            e.SetBehaviour(next);
            Debug.Log(Tag + " practice effigy mode -> " + next);
            Raise();
        }

        private EffigyBehaviour NextBehaviour()
        {
            PracticeEffigy e = Context != null ? Context.Effigy : null;
            EffigyBehaviour current = e != null ? e.Behaviour : EffigyBehaviour.Idle;
            for (int i = 0; i < s_cycle.Length; i++)
                if (s_cycle[i] == current) return s_cycle[(i + 1) % s_cycle.Length];
            return s_cycle[0];
        }

        private static string Describe(EffigyBehaviour b)
        {
            switch (b)
            {
                case EffigyBehaviour.Idle: return "passive target";
                case EffigyBehaviour.Guarding: return "guarding target";
                case EffigyBehaviour.TelegraphedSwing: return "telegraphed swing";
                case EffigyBehaviour.PerfectGuardTrainer: return "perfect-guard trainer";
                default: return b.ToString();
            }
        }
    }
}
