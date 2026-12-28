// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;

namespace PhoneOne.Contracts
{
    // One stored revision of the game's save, without its bytes. The save itself is opaque to the server.
    [Serializable]
    public sealed class SaveHeader
    {
        // 1 for the first upload, then one more for each accepted upload.
        public long revision;
        public int size;
        // SHA-256 of the bytes, 64 hex digits.
        public string sha256 = "";
        public string uploadedAt = "";
    }

    // PUT /v1/save: a new revision based on baseRevision (0 for the first). data is the save's bytes in base64, at
    // most 512 KB before encoding. On a slow net the same bytes go packed (LIST-7 task 112): packed is their gzip in base64,
    // size their length before packing, and data stays empty. Exactly one of the two is given. A server from before the
    // field reads an empty data and answers 400, so a packed save is never stored as if it were the save itself.
    [Serializable]
    public sealed class SaveUploadRequest
    {
        public long baseRevision;
        public string data = "";
        public string packed = "";
        public int size;
    }

    [Serializable]
    public sealed class SaveUploadReply
    {
        public SaveHeader header = new SaveHeader();
    }

    // 409 with ErrorCodes.SaveConflict: the newest revision is not the one the upload was based on. Both headers come
    // back and the player chooses: keep the server's (download it) or keep theirs (upload again on server.revision).
    [Serializable]
    public sealed class SaveConflictReply
    {
        public string code = "";
        public string message = "";
        public SaveHeader server = new SaveHeader();
        public SaveHeader upload = new SaveHeader();
    }

    // GET /v1/save (the newest) or GET /v1/save/{revision}.
    [Serializable]
    public sealed class SaveDownloadReply
    {
        public SaveHeader header = new SaveHeader();
        public string data = "";
    }

    // GET /v1/save/history: the kept revisions, newest first (at most five).
    [Serializable]
    public sealed class SaveHistoryReply
    {
        public SaveHeader[] revisions = new SaveHeader[0];
    }
}
