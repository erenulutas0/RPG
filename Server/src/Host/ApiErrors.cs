using System.Text.Json;
using Cryptforge.Server.Contracts;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

namespace Cryptforge.Server.Host;

// Every error the host answers is an ErrorReply with a stable code (docs/73 section 2).
public static class ApiErrors
{
    // The HttpContext item that holds the code of the error a request was answered with (task 25: /metricz counts busy
    // and rate_limited by the code, not the status - storage_full is a 503 that is not load, upload_quota a 429 that is not
    // a rate limit).
    public const string CodeItem = "cryptforge.error_code";

    public static IResult Reply(int status, string code, string message) => new ErrorResult(status, code, message);

    private sealed class ErrorResult : IResult
    {
        private readonly int _status;
        private readonly string _code;
        private readonly string _message;

        public ErrorResult(int status, string code, string message)
        {
            _status = status;
            _code = code;
            _message = message;
        }

        public Task ExecuteAsync(HttpContext context)
        {
            context.Items[CodeItem] = _code;
            return Results.Json(new ErrorReply { code = _code, message = _message }, statusCode: _status).ExecuteAsync(context);
        }
    }

    // The HTTP status of each code.
    public static int StatusOf(string code) => code switch
    {
        ErrorCodes.BadRequest => StatusCodes.Status400BadRequest,
        ErrorCodes.Unauthorized or ErrorCodes.PlayGamesUnlinked => StatusCodes.Status401Unauthorized,
        ErrorCodes.NotFound => StatusCodes.Status404NotFound,
        ErrorCodes.IdempotencyConflict or ErrorCodes.SaveConflict or ErrorCodes.PlayGamesTaken => StatusCodes.Status409Conflict,
        ErrorCodes.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
        ErrorCodes.InvalidBuild or ErrorCodes.OpponentNotOffered or ErrorCodes.NoDefence => StatusCodes.Status422UnprocessableEntity,
        ErrorCodes.UpdateRequired => StatusCodes.Status426UpgradeRequired,
        ErrorCodes.TicketEmpty or ErrorCodes.RateLimited or ErrorCodes.UploadQuota => StatusCodes.Status429TooManyRequests,
        ErrorCodes.Busy or ErrorCodes.StorageFull => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };

    public static IResult Reply(string code, string message) => Reply(StatusOf(code), code, message);

    // Writes an error straight to the response (middleware, where no IResult runs).
    public static async Task Write(HttpContext context, string code, string message)
    {
        context.Items[CodeItem] = code;
        context.Response.StatusCode = StatusOf(code);
        JsonSerializerOptions options = context.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        await context.Response.WriteAsJsonAsync(new ErrorReply { code = code, message = message }, options);
    }
}

// A request body read as a contract: malformed JSON, a wrong content type or a body over the limit become ErrorReplies,
// never an exception page.
public static class JsonBody
{
    public const int DefaultLimit = 64 * 1024;

    public static async Task<(T? body, IResult? error)> Read<T>(HttpContext context, int limit = DefaultLimit) where T : class
    {
        if (context.Request.ContentLength is long length && length > limit)
            return (null, ApiErrors.Reply(ErrorCodes.PayloadTooLarge, $"The body is over {limit} bytes."));
        if (!context.Request.HasJsonContentType())
            return (null, ApiErrors.Reply(ErrorCodes.BadRequest, "The body must be application/json."));
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[16 * 1024];
        int read;
        try
        {
            while ((read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
            {
                if (buffer.Length + read > limit)
                    return (null, ApiErrors.Reply(ErrorCodes.PayloadTooLarge, $"The body is over {limit} bytes."));
                buffer.Write(chunk, 0, read);
            }
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            // Kestrel's own limit on any body (Server:Limits:MaxBodyBytes).
            return (null, ApiErrors.Reply(ErrorCodes.PayloadTooLarge, "The body is over the server's limit."));
        }
        catch (BadHttpRequestException e) when (e.StatusCode == StatusCodes.Status408RequestTimeout)
        {
            // Too slow to go on waiting for (Kestrel's least data rate): the phone may try again, as for a busy server.
            return (null, ApiErrors.Reply(ErrorCodes.Busy, "The body arrived too slowly; try again."));
        }
        catch (BadHttpRequestException)
        {
            // Broken framing, or a body that ends before its length: the sender's error, never a failure of the server's.
            return (null, ApiErrors.Reply(ErrorCodes.BadRequest, "The body was not whole."));
        }
        JsonSerializerOptions options = context.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
        try
        {
            T? body = JsonSerializer.Deserialize<T>(buffer.ToArray(), options);
            return body is null ? (null, ApiErrors.Reply(ErrorCodes.BadRequest, "The body is empty.")) : (body, null);
        }
        catch (JsonException)
        {
            return (null, ApiErrors.Reply(ErrorCodes.BadRequest, "The body is not valid JSON for this request."));
        }
    }
}
