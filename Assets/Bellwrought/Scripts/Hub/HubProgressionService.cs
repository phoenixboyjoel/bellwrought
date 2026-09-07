// Bellwrought.Hub — the live owner of "which wardens are down" inside the hub, and the ISaveParticipant that copies that
// truth in and out of SaveData (Core owns the document; §10.2). Every station reads this; nothing else writes it.
// SaveData already carries `bossesDefeated` and `doorsUnlocked` (Core, B1), so the hub adds no new save fields.
// `doorsUnlocked` is written as a derived record so an inspector of vessel.json can see what the rules produced;
// it is never read back as authority (the rules are, so a rules change re-derives instead of inheriting a stale list).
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

        public void WriteSave(SaveData data)
        {
            if (data == null) return;
            data.NormalizeCollections();
            List<string> defeated = data.bossesDefeated;
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                bool cleared = HubProgression.IsCleared(_clearedMask, e.Id);
                bool listed = defeated.Contains(e.SceneId);
                if (cleared && !listed) defeated.Add(e.SceneId);
                else if (!cleared && listed) defeated.Remove(e.SceneId);
            }
            List<string> doors = data.doorsUnlocked;
            doors.Clear();
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                if (HubProgression.IsUnlocked(e.Id, _clearedMask)) doors.Add(e.SceneId);
            }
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
