using System.IO.Compression;
using System.Security.Cryptography;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// The save backup (docs/73 task 06).
public static class SaveEndpoints
{
    // 512 KB of bytes is about 683 KB of base64, plus the JSON around it.
    private const int BodyLimit = (SaveBackup.MaxBytes / 3 + 1) * 4 + 4096;

    public static void MapSaves(this WebApplication app)
    {
        app.MapPut("/v1/save", async (HttpContext context, IStore store, TimeProvider clock, StorageGuard storage, IConfiguration configuration, SaveSlots slots) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            if (storage.IsFull)
                return Operations.StorageFull();
            using IDisposable? slot = slots.TryTake(caller!.PlayerId, Limits.Client(context), context.Abort);
            if (slot is null)
                return NoSlot(context);
            int uploadsPerDay = Limits.Settings.From(configuration).UploadsPerDay;
            (SaveUploadRequest? request, IResult? bodyError) = await JsonBody.Read<SaveUploadRequest>(context, BodyLimit);
            if (bodyError is not null)
                return bodyError;
            if (request!.baseRevision < 0)
                return ApiErrors.Reply(ErrorCodes.BadRequest, "baseRevision must be 0 or more.");
            byte[]? data;
            bool packed = !string.IsNullOrEmpty(request.packed);
            if (packed && !string.IsNullOrEmpty(request.data))
                return ApiErrors.Reply(ErrorCodes.BadRequest, "Either data or packed, not both.");
            try
            {
                data = Convert.FromBase64String((packed ? request.packed : request.data) ?? "");
            }
            catch (FormatException)
            {
                return ApiErrors.Reply(ErrorCodes.BadRequest, packed ? "packed must be base64." : "data must be base64.");
            }
            if (packed)
            {
                if (request.size > SaveBackup.MaxBytes)
                    return ApiErrors.Reply(ErrorCodes.PayloadTooLarge, $"A save is at most {SaveBackup.MaxBytes} bytes.");
                data = Unpack(data, request.size);
                if (data is null)
                    return ApiErrors.Reply(ErrorCodes.BadRequest, "packed must be the gzip of a save of size bytes.");
            }
            if (data.Length == 0)
                return ApiErrors.Reply(ErrorCodes.BadRequest, "A save is never empty.");
            if (data.Length > SaveBackup.MaxBytes)
                return ApiErrors.Reply(ErrorCodes.PayloadTooLarge, $"A save is at most {SaveBackup.MaxBytes} bytes.");

            string sha = Convert.ToHexStringLower(SHA256.HashData(data));
            DateTimeOffset now = clock.GetUtcNow();
            string playerId = caller.PlayerId;
            ((SaveBackup.Outcome outcome, SaveRecord? newest), IResult? signedOut) = await Auth.Write(store, clock, caller, s =>
            {
                SaveRecord? before = s.NewestSave(playerId);
                (SaveBackup.Outcome decided, long revision) = SaveBackup.Decide(before, request.baseRevision, sha);
                if (decided != SaveBackup.Outcome.Accepted)
                    return (decided, before);
                // Task 20: the day's accepted uploads; a retry of an upload already stored is not counted (above).
                string day = Tickets.Day(now);
                if (s.UploadsOn(playerId, day) >= uploadsPerDay)
                    return (SaveBackup.Outcome.OverQuota, before);
                s.CountUpload(playerId, day);
                var stored = new SaveRecord(playerId, revision, data.Length, sha, now, data);
                s.InsertSave(stored);
                s.PruneSaves(playerId, SaveBackup.Keep);
                return (decided, stored);
            }, context.RequestAborted);
            if (signedOut is not null)
                return signedOut;
            if (outcome == SaveBackup.Outcome.OverQuota)
                return ApiErrors.Reply(ErrorCodes.UploadQuota, $"{uploadsPerDay} uploads a day; the next one tomorrow (UTC).");
            if (outcome == SaveBackup.Outcome.Conflict)
            {
                return Results.Json(new SaveConflictReply
                {
                    code = ErrorCodes.SaveConflict,
                    message = "The save changed on another device since this one was based on it; choose which to keep.",
                    server = newest is null ? new SaveHeader() : Header(newest),
                    upload = new SaveHeader { revision = request.baseRevision, size = data.Length, sha256 = sha, uploadedAt = WireTime.Format(now) },
                }, statusCode: StatusCodes.Status409Conflict);
            }
            return Results.Json(new SaveUploadReply { header = Header(newest!) });
        }).WithRequestTimeout(Limits.Saves);

        app.MapGet("/v1/save", (HttpContext context, IStore store, TimeProvider clock, SaveSlots slots) =>
            Download(context, store, clock, slots, null)).WithRequestTimeout(Limits.Saves);

        app.MapGet("/v1/save/{revision:long}", (long revision, HttpContext context, IStore store, TimeProvider clock, SaveSlots slots) =>
            Download(context, store, clock, slots, revision)).WithRequestTimeout(Limits.Saves);

        app.MapGet("/v1/save/history", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            IReadOnlyList<SaveRecord> saves = store.Read(s => s.ListSaves(caller!.PlayerId));
            return Results.Json(new SaveHistoryReply { revisions = saves.Select(Header).ToArray() });
        });
    }

    // Too many saves on their way at once: the phone waits as for a busy server and sends again.
    private static IResult NoSlot(HttpContext context)
    {
        context.Response.Headers.RetryAfter = "5";
        return ApiErrors.Reply(ErrorCodes.Busy, "Too many saves on their way at once; try again shortly.");
    }

    // The gzip's bytes when they are exactly `size`, null otherwise: not a gzip, cut short, or more than it said. Nothing is
    // unpacked past size + 1 bytes, so a small body cannot make the server hold a large one.
    internal static byte[]? Unpack(byte[] packed, int size)
    {
        if (size <= 0)
            return null;
        var whole = new byte[size + 1];
        int length = 0;
        try
        {
            using var gzip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            int read;
            while (length < whole.Length && (read = gzip.Read(whole, length, whole.Length - length)) > 0)
                length += read;
        }
        catch (InvalidDataException)
        {
            return null;
        }
        return length == size ? whole[..size] : null;
    }

    private static IResult Download(HttpContext context, IStore store, TimeProvider clock, SaveSlots slots, long? revision)
    {
        (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
        if (error is not null)
            return error;
        // Held until the answer has left: a slow reader holds the save's bytes as a slow sender does.
        IDisposable? slot = slots.TryTake(caller!.PlayerId, Limits.Client(context), context.Abort);
        if (slot is null)
            return NoSlot(context);
        context.Response.RegisterForDispose(slot);
        SaveRecord? save = store.Read(s =>
        {
            long? wanted = revision ?? s.NewestSave(caller!.PlayerId)?.Revision;
            return wanted is null ? null : s.FindSave(caller!.PlayerId, wanted.Value, withData: true);
        });
        if (save is null)
            return ApiErrors.Reply(ErrorCodes.NotFound, "No such save.");
        return Results.Json(new SaveDownloadReply { header = Header(save), data = Convert.ToBase64String(save.Data) });
    }

    internal static SaveHeader Header(SaveRecord save) => new()
    {
        revision = save.Revision,
        size = save.Size,
        sha256 = save.Sha256,
        uploadedAt = WireTime.Format(save.UploadedAt),
    };
}
