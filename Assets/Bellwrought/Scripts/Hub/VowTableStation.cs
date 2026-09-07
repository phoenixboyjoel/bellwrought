// Bellwrought.Hub — §14.2 station 6. THIS IS A STUB AND IT SAYS SO ON THE PLATE.
// The Vow Table "unlocks only after the six required bosses are defeated" (§14.2) — which cannot happen in a build with
// one authored fight, so nothing behind this table could be exercised even if it were written. It is placed, named, and
// honest: it shows the real clear count out of six, states that the twelve Vows are not implemented (§2.1 defers them
// until the bosses are excellent), and refuses interaction.
namespace Bellwrought.Hub
{
    public sealed class VowTableStation : HubStation
    {
        private HubProgressionService _progression;

        public override StationKind Kind => StationKind.VowTable;
        public override string Title => "The Vow Table";

        public override string StatusLine
        {
            get
            {
                int cleared = _progression != null ? _progression.ClearedCount : 0;
                string gate = cleared + " of " + WardenTable.Count + " wardens have fallen.";
                return _progression != null && _progression.VowTableUnlocked
                    ? "STUB — the twelve gauntlet Vows are not implemented. " + gate
                    : "Sealed. " + gate + "  STUB — the twelve gauntlet Vows are not implemented in this build.";
            }
        }

        public override string PromptLine => "";
        public override bool CanInteract => false;

        protected override void OnBound()
        {
            if (!ReferenceEquals(_progression, null)) _progression.ProgressionChanged -= Raise;
            _progression = Context != null ? Context.Progression : null;
            if (_progression != null) _progression.ProgressionChanged += Raise;
            Raise();
        }

        // ReferenceEquals, not !=: a destroyed MonoBehaviour compares equal to null through Unity's operator, which
        // would skip the unsubscribe and leave this handler on a live event. That is exactly the shape of the
        // DiagnosticsHub leak this pass found, and it does not get to happen here.
        private void OnDestroy()
        {
            if (!ReferenceEquals(_progression, null)) _progression.ProgressionChanged -= Raise;
        }

        public override void Interact() { }
    }
}
