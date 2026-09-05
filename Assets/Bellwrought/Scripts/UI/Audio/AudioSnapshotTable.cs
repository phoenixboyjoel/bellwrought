// Bellwrought.Presentation — snapshot gain table (spec §24.2 snapshots; starting values from A5 §6.2).
// Rows = AudioSnapshotId, columns = AudioBus. Master stays 0 dB in every snapshot; user volumes are applied on top.
namespace Bellwrought.Presentation
{
    public sealed class AudioSnapshotTable
    {
        private readonly float[] _db = new float[AudioBuses.SnapshotCount * AudioBuses.Count];
        private readonly float[] _lowPassHz = new float[AudioBuses.SnapshotCount];
        private readonly float[] _transitionSeconds = new float[AudioBuses.SnapshotCount];

        public const float NoLowPassHz = 22000f;
        private const float S = AudioBuses.SilentDb;

        public AudioSnapshotTable()
        {
            //                                   Master Music Amb  Player Boss  Weap  Imp   Tele  UI
            Set(AudioSnapshotId.Hub,             0f,   -4f, -8f,  -4f,   S,   -6f,  -6f,  S,   -6f,  NoLowPassHz, 0.8f);
            Set(AudioSnapshotId.ArenaIntro,      0f,   -8f, -10f, -6f,   0f,  -6f,  -6f,  -3f, -10f, NoLowPassHz, 0.6f);
            Set(AudioSnapshotId.Combat,          0f,   -6f, -12f, -3f,  -2f,  -3f,  -2f,   0f,  -8f, NoLowPassHz, 0.4f);
            Set(AudioSnapshotId.PhaseTransition, 0f,   -3f, -12f, -6f,   1f,  -6f,  -4f,  -2f, -10f, NoLowPassHz, 0.3f);
            Set(AudioSnapshotId.PlayerDeath,     0f,  -12f, -14f, -6f,  -8f,   S,    S,    S,   -6f,  NoLowPassHz, 0.4f);
            Set(AudioSnapshotId.BossDeath,       0f,   -4f, -12f, -6f,  -4f, -10f,  -8f,   S,   -8f,  NoLowPassHz, 0.6f);
            Set(AudioSnapshotId.Pause,           0f,  -18f, -18f, -18f, -18f, -18f, -18f, -18f, -4f,  400f,        0.15f);
            Set(AudioSnapshotId.Practice,        0f,  -10f, -12f, -3f,  -2f,  -3f,  -2f,   0f,  -8f,  NoLowPassHz, 0.4f);
        }

        private void Set(AudioSnapshotId id, float master, float music, float ambience, float player, float boss, float weapons, float impacts, float telegraphs, float ui, float lowPassHz, float seconds)
        {
            int row = (int)id * AudioBuses.Count;
            _db[row + (int)AudioBus.Master] = master;
            _db[row + (int)AudioBus.Music] = music;
            _db[row + (int)AudioBus.Ambience] = ambience;
            _db[row + (int)AudioBus.Player] = player;
            _db[row + (int)AudioBus.Boss] = boss;
            _db[row + (int)AudioBus.Weapons] = weapons;
            _db[row + (int)AudioBus.Impacts] = impacts;
            _db[row + (int)AudioBus.Telegraphs] = telegraphs;
            _db[row + (int)AudioBus.UI] = ui;
            _lowPassHz[(int)id] = lowPassHz;
            _transitionSeconds[(int)id] = seconds;
        }

        public float Db(AudioSnapshotId snapshot, AudioBus bus) => _db[(int)snapshot * AudioBuses.Count + (int)bus];
        public float LowPassHz(AudioSnapshotId snapshot) => _lowPassHz[(int)snapshot];
        public float TransitionSeconds(AudioSnapshotId snapshot) => _transitionSeconds[(int)snapshot];

        /// <summary>Authoring override (settings screen "dynamic range preset" may retune rows later).</summary>
        public void Override(AudioSnapshotId snapshot, AudioBus bus, float db)
        {
            _db[(int)snapshot * AudioBuses.Count + (int)bus] = db;
        }
    }
}
