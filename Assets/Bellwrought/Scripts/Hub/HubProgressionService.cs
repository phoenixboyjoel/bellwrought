// Bellwrought.Hub — the live owner of "which wardens are down" inside the hub, and the ISaveParticipant that copies that
// truth in and out of SaveData (Core owns the document; §10.2). Every station reads this; nothing else writes it.
// SaveData already carries `bossesDefeated` and `doorsUnlocked` (Core, B1), so the hub adds no new save fields.
// `doorsUnlocked` is written as a derived record so an inspector of vessel.json can see what the rules produced;
// it is never read back as authority (the rules are, so a rules change re-derives instead of inheriting a stale list).
// Both lists are WRITTEN in one vocabulary - the warden's SaveId, the boss's own id ("morrowfang"), which is what
// gameplay writes - so vessel.json never names the same warden two ways. Reading stays tolerant: WardenTable.Parse
// still accepts the SceneId alias that saves written before Wave D, D-6 carry.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class HubProgressionService : MonoBehaviour, ISaveParticipant
    {
        private const string Tag = "[Hub]";

        [SerializeField, Tooltip("Editor/QA only: wardens treated as already cleared when no save is loaded. Empty in shipped content.")]
        private WardenId[] debugPreCleared = Array.Empty<WardenId>();

        private int _clearedMask;
        /// <summary>
        /// Session-scoped, deliberately static. The hub scene is unloaded every time the player walks through a
        /// Warden Door, so a per-instance field would be gone by the time they came back and the Return plinth's
        /// "retry last boss" (section 14.2) would never once fire. SaveData has no field for the last ATTEMPTED
        /// warden (only bossesDefeated), so this does not survive a restart; that is requested from root.
        /// </summary>
        private static WardenId s_lastAttempted = WardenId.None;
        private SaveService _save;
        private bool _registered;

        /// <summary>Raised whenever the cleared set changes (the Bell, the doors and the Vow Table redraw).</summary>
        public event Action ProgressionChanged;

        public int ClearedMask => _clearedMask;
        public int ClearedCount => HubProgression.ClearedCount(_clearedMask);
        public WardenId LastAttempted => s_lastAttempted;
        public bool VowTableUnlocked => HubProgression.VowTableUnlocked(_clearedMask);
        public int BellFragments => HubProgression.BellFragments(_clearedMask);

        public bool IsCleared(WardenId id) => HubProgression.IsCleared(_clearedMask, id);
        public bool IsUnlocked(WardenId id) => HubProgression.IsUnlocked(id, _clearedMask);

        private void Awake()
        {
            for (int i = 0; i < debugPreCleared.Length; i++) _clearedMask = HubProgression.WithCleared(_clearedMask, debugPreCleared[i]);
        }

        private void OnEnable()
        {
            TryRegister();
        }

        private void OnDisable()
        {
            if (_registered && _save != null) { _save.Unregister(this); _registered = false; }
        }

        /// <summary>Binds to the Bootstrap SaveService and adopts a loaded document. Idempotent; safe when Bootstrap is absent.</summary>
        public void TryRegister()
        {
            if (_registered) return;
            GameFlow flow = GameFlow.Current;
            if (flow == null) return;
            _save = flow.Save;
            if (_save == null) return;
            _save.Register(this);
            _registered = true;
            if (_save.Working != null) ReadSave(_save.Working);
        }

        /// <summary>Records a clear (called when a boss arena reports victory; also the QA/dev path). Idempotent.</summary>
        public bool MarkCleared(WardenId id)
        {
            if (id == WardenId.None || HubProgression.IsCleared(_clearedMask, id)) return false;
            _clearedMask = HubProgression.WithCleared(_clearedMask, id);
            Debug.Log(Tag + " warden cleared: " + WardenTable.SceneIdOf(id) + " (" + ClearedCount + "/" + WardenTable.Count + ")");
            Raise();
            return true;
        }

        /// <summary>Remembers which door the player last walked through, so the Return plinth can offer a retry.</summary>
        public void SetLastAttempted(WardenId id)
        {
            if (s_lastAttempted == id) return;
            s_lastAttempted = id;
            Raise();
        }

        /// <summary>Tests: forget the session's last attempt (New Vessel would do the same).</summary>
        public static void ClearLastAttempted()
        {
            s_lastAttempted = WardenId.None;
        }

        /// <summary>Tests and the dev alcove: replace the whole cleared set.</summary>
        public void SetClearedMask(int mask)
        {
            if (_clearedMask == mask) return;
            _clearedMask = mask;
            Raise();
        }

        private void Raise()
        {
            Action handler = ProgressionChanged;
            if (handler != null) handler();
        }

        // ---------------------------------------------------------------- ISaveParticipant

        /// <summary>
        /// Writes the cleared set as one canonical id per warden (<see cref="WardenEntry.SaveId"/>), stripping the
        /// SceneId alias on the way past. Two reasons, both from Wave D, D-6: gameplay already writes the SaveId
        /// (MorrowfangProgress does), so writing the SceneId beside it listed one warden twice; and now that
        /// WardenTable.Parse accepts the SaveId, an alias this method never removed would resurrect a cleared bit on
        /// the next load however the mask was cleared. Removing both aliases is what makes an un-clear un-clear.
        /// </summary>
        public void WriteSave(SaveData data)
        {
            if (data == null) return;
            data.NormalizeCollections();
            List<string> defeated = data.bossesDefeated;
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                RemoveAll(defeated, e.SceneId);                 // the pre-D-6 alias, migrated out on every write
                bool cleared = HubProgression.IsCleared(_clearedMask, e.Id);
                if (cleared) { if (!defeated.Contains(e.SaveId)) defeated.Add(e.SaveId); }
                else RemoveAll(defeated, e.SaveId);
            }
            List<string> doors = data.doorsUnlocked;
            doors.Clear();
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                if (HubProgression.IsUnlocked(e.Id, _clearedMask)) doors.Add(e.SaveId);
            }
        }

        /// <summary>Every occurrence, not just the first: a hand-edited vessel.json may list an id twice.</summary>
        private static void RemoveAll(List<string> list, string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            while (list.Remove(id)) { }
        }

        public void ReadSave(SaveData data)
        {
            if (data == null) return;
            data.NormalizeCollections();
            int mask = 0;
            List<string> defeated = data.bossesDefeated;
            for (int i = 0; i < defeated.Count; i++)
            {
                WardenId id = WardenTable.Parse(defeated[i]);
                if (id == WardenId.None) { Debug.LogWarning(Tag + " save lists an unknown warden '" + defeated[i] + "'; ignored"); continue; }
                mask = HubProgression.WithCleared(mask, id);
            }
            SetClearedMask(mask);
        }
    }
}
