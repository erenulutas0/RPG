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
        app.MapPut("/v1/save", async (HttpContext context, IStore store, TimeProvider clock, StorageGuard storage, IConfiguration configuration) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            if (storage.IsFull)
                return Operations.StorageFull();
            int uploadsPerDay = Limits.Settings.From(configuration).UploadsPerDay;
            (SaveUploadRequest? request, IResult? bodyError) = await JsonBody.Read<SaveUploadRequest>(context, BodyLimit);
            if (bodyError is not null)
                return bodyError;
            if (request!.baseRevision < 0)
                return ApiErrors.Reply(ErrorCodes.BadRequest, "baseRevision must be 0 or more.");
            byte[] data;
            try
            {
                data = Convert.FromBase64String(request.data ?? "");
            }
            catch (FormatException)
            {
                return ApiErrors.Reply(ErrorCodes.BadRequest, "data must be base64.");
            }
            if (data.Length == 0)
                return ApiErrors.Reply(ErrorCodes.BadRequest, "A save is never empty.");
            if (data.Length > SaveBackup.MaxBytes)
                return ApiErrors.Reply(ErrorCodes.PayloadTooLarge, $"A save is at most {SaveBackup.MaxBytes} bytes.");

            string sha = Convert.ToHexStringLower(SHA256.HashData(data));
            DateTimeOffset now = clock.GetUtcNow();
            string playerId = caller!.PlayerId;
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
        });

        app.MapGet("/v1/save", (HttpContext context, IStore store, TimeProvider clock) =>
            Download(context, store, clock, null));

        app.MapGet("/v1/save/{revision:long}", (long revision, HttpContext context, IStore store, TimeProvider clock) =>
            Download(context, store, clock, revision));

        app.MapGet("/v1/save/history", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            IReadOnlyList<SaveRecord> saves = store.Read(s => s.ListSaves(caller!.PlayerId));
            return Results.Json(new SaveHistoryReply { revisions = saves.Select(Header).ToArray() });
        });
    }

    private static IResult Download(HttpContext context, IStore store, TimeProvider clock, long? revision)
    {
        (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
        if (error is not null)
            return error;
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
