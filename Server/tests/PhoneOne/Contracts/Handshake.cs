// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;

namespace PhoneOne.Contracts
{
    // The wire's own version, bumped when a contract changes shape in a way an older phone cannot read.
    public static class WireVersion
    {
        public const int Current = 1;
    }

    // POST /v1/handshake: the phone says which app and which arena rules it carries before it talks arena. A mismatch
    // answers 426 with ErrorCodes.UpdateRequired. rulesHash is 16 hex digits.
    [Serializable]
    public sealed class HandshakeRequest
    {
        public string appVersion = "";
        public int wireVersion;
        public int rulesVersion;
        public string rulesHash = "";
    }

    [Serializable]
    public sealed class HandshakeReply
    {
        public int wireVersion;
        public int rulesVersion;
        public string rulesHash = "";
        public string minAppVersion = "";
        // The server's clock, ISO 8601 UTC ("2026-12-14T09:30:00Z"); the phone uses it for the day's turn.
        public string serverTime = "";
    }
}
