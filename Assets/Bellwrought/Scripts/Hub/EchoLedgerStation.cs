// Bellwrought.Hub — §14.2 station 5, §14.6 records. THIS IS A STUB AND IT SAYS SO ON THE PLATE.
// What is real: it reads SaveData.records / phasesReached (Core's document, already defined) and shows exactly what is
// in there — which is nothing until a boss encounter writes a record. Interact pages through the six wardens so the
// emptiness is inspectable rather than implied. What is missing: nothing writes a BossRecord yet (no encounter exists),
// and the §14.6 columns beyond attempts/clears/best time/damage/perfect guards are not collected. The status line
// carries the word STUB in every state so no one reads this as a finished ledger.
using System.Collections.Generic;
using Bellwrought.Core;

namespace Bellwrought.Hub
{
    public sealed class EchoLedgerStation : HubStation
    {
        private const string StubPrefix = "STUB — no encounter writes records yet. ";

        private int _page; // 0 = summary, 1..6 = one warden per page

        public override StationKind Kind => StationKind.EchoLedger;
        public override string Title => "The Echo Ledger";

        public override string StatusLine
        {
            get
            {
                SaveData data = Context != null && Context.Save != null ? Context.Save.Working : null;
                if (_page == 0)
                {
                    int rows = data != null && data.records != null ? data.records.Count : 0;
                    return StubPrefix + rows + " record row(s) in this vessel. Interact to page through the wardens.";
                }
                WardenEntry e = WardenTable.At(_page - 1);
                return StubPrefix + e.DisplayName + ": " + Summarise(data, e.SceneId);
            }
        }

        public override string PromptLine => "Turn the page";
        public override bool CanInteract => true;

        public override void Interact()
        {
            _page = (_page + 1) % (WardenTable.Count + 1);
            Raise();
        }

        private static string Summarise(SaveData data, string bossId)
        {
            if (data == null || data.records == null) return "no vessel loaded.";
            int attempts = 0, clears = 0, perfectGuards = 0;
            float best = -1f, leastDamage = -1f;
            List<SaveData.BossRecord> records = data.records;
            for (int i = 0; i < records.Count; i++)
            {
                SaveData.BossRecord r = records[i];
                if (r == null || r.bossId != bossId) continue;
                attempts += r.attempts;
                clears += r.clears;
                if (r.bestPerfectGuards > perfectGuards) perfectGuards = r.bestPerfectGuards;
                if (r.bestSeconds >= 0f && (best < 0f || r.bestSeconds < best)) best = r.bestSeconds;
                if (r.bestDamageTaken >= 0f && (leastDamage < 0f || r.bestDamageTaken < leastDamage)) leastDamage = r.bestDamageTaken;
            }
            if (attempts == 0 && clears == 0) return "no attempts recorded.";
            return "attempts " + attempts + ", clears " + clears
                + ", best " + (best < 0f ? "-" : best.ToString("0.0") + " s")
                + ", least damage " + (leastDamage < 0f ? "-" : leastDamage.ToString("0"))
                + ", perfect guards " + perfectGuards + ".";
        }
    }
}
