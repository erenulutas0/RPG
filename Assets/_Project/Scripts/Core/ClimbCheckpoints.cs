using System;
using System.Text;
using Cryptforge.Save;
using UnityEngine;

namespace Cryptforge.Core
{
    // docs/75 section 9: the climb's checkpoint in the scene, behind development/resume.txt (DevelopmentStart.Resume). The
    // scene writes one at each Descend after the gate's deposits (CombatSetup.WriteClimbCheckpoint) and clears it as a fresh
    // run starts and as any run ends, once the end's deposit is on disk (docs/75 section 16). A write that fails leaves the
    // earlier gate's: its floors are then played again, and the profile's climb ledger banks no gate twice. docs/75 section 11:
    // CombatSetup.Awake reads it before anything is built and resumes the climb at its floor (CombatSetup.LoadClimb).
    public sealed class ClimbCheckpoints
    {
        private readonly RunCheckpointStore _store;
        private readonly string _directory;

        public ClimbCheckpoints(string directory)
        {
            _store = new RunCheckpointStore(directory);
            _directory = directory;
        }

        // Why the last write failed, or null.
        public string LastProblem { get; private set; }

        // The gate's checkpoint; false when it could not be written, and then the last good one stands.
        public bool Write(RunCheckpoint checkpoint)
        {
            try
            {
                _store.Save(checkpoint);
                LastProblem = null;
                return true;
            }
            catch (Exception exception)
            {
                LastProblem = exception.Message;
                return false;
            }
        }

        public CheckpointRead Load(out RunCheckpoint checkpoint) => _store.Load(Application.version, out checkpoint);

        // The climb is over, or another begins. While this session's saves fail the checkpoint stays: it is all the disk has of
        // what the climb's gates banked, and the profile in hand, which knows the climb is over, does not outlive a kill. Once
        // a save lands, that profile's ledger refuses it and the next start drops it (docs/75 section 16).
        public void Clear()
        {
            if (!UnsavedProfile.IsHeldFor(_directory))
                _store.Clear();
        }

        // A checkpoint whose restore failed: not read again this session (RunCheckpointStore.Refuse), and dropped as an ended
        // climb's is - not while it is all the disk has of what the climb's gates banked (docs/80 i4).
        public void Refuse(RunCheckpoint checkpoint)
        {
            _store.Refuse(checkpoint);
            Clear();
        }

        // With domain reload disabled in the Editor, statics survive into the next Play session: a new launch (as UnsavedProfile).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForNewLaunch() => RunCheckpointStore.ForgetRefused();

        public static byte[] StateBytes(ClimbStateData state) =>
            Encoding.UTF8.GetBytes(JsonUtility.ToJson(state ?? throw new ArgumentNullException(nameof(state))));

        // The state a checkpoint carries, or null when its bytes are not one.
        public static ClimbStateData StateOf(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return null;
            try
            {
                return JsonUtility.FromJson<ClimbStateData>(Encoding.UTF8.GetString(bytes));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
