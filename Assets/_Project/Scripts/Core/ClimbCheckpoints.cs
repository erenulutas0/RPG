using System;
using System.Text;
using Cryptforge.Save;
using UnityEngine;

namespace Cryptforge.Core
{
    // docs/75 section 9: the climb's checkpoint in the scene, behind development/resume.txt (DevelopmentStart.Resume). The
    // scene writes one at each Descend after the gate's deposits (CombatSetup.WriteClimbCheckpoint) and clears it as a fresh
    // run starts and as any run ends, once the end's deposit is on disk (docs/75 section 15). A write that fails leaves the
    // earlier gate's: its floors are then played again, and the profile's climb ledger banks no gate twice. docs/75 section 11:
    // CombatSetup.Awake reads it before anything is built and resumes the climb at its floor (CombatSetup.LoadClimb).
    public sealed class ClimbCheckpoints
    {
        private readonly RunCheckpointStore _store;

        public ClimbCheckpoints(string directory)
        {
            _store = new RunCheckpointStore(directory);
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

        public void Clear() => _store.Clear();

        // A checkpoint whose restore failed: dropped, and not read again this session (RunCheckpointStore.Refuse).
        public void Refuse(RunCheckpoint checkpoint) => _store.Refuse(checkpoint);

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
