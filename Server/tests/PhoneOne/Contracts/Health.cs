// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;

namespace PhoneOne.Contracts
{
    // GET /healthz: the process is up, and which arena rules it decides fights under. rulesHash is 16 hex digits.
    [Serializable]
    public sealed class HealthReply
    {
        public string status = "";
        public int rulesVersion;
        public string rulesHash = "";
    }

    // GET /v1/dev/duel (development runs only): one fixed duel played by the game's own core, to see the host and the
    // core wired together. fingerprint is 16 hex digits; winner is 0 (the first fighter) or 1.
    [Serializable]
    public sealed class DevDuelReply
    {
        public int rulesVersion;
        public string rulesHash = "";
        public int seed;
        public int winner;
        public string fingerprint = "";
    }
}
