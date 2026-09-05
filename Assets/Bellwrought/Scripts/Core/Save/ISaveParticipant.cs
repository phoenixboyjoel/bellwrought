// Bellwrought.Core — spec §10.2 ISaveParticipant. Systems that own persisted truth (doors, records, tutorial flags)
// register with SaveService and copy their state into/out of the SaveData document; SaveService alone touches the disk.
namespace Bellwrought.Core
{
    public interface ISaveParticipant
    {
        /// <summary>Copy owned state into the document before it is written.</summary>
        void WriteSave(SaveData data);
        /// <summary>Restore owned state from a loaded (already migrated) document.</summary>
        void ReadSave(SaveData data);
    }
}
