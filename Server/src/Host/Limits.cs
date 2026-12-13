using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Cryptforge.Server.Contracts;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;

namespace Cryptforge.Server.Host;

// Rate, size and time limits (docs/73 task 12). Rate limits are kept in memory only, keyed by the caller's address and
// by a hash of its token; neither key is stored or logged. A limit answers 429 "rate_limited" with Retry-After.
// Configuration "Server:Limits:*" (per minute unless named):
//   PerAddress 300, PerToken 120, AccountsPerAddressPerHour 10, SessionsPerAddress 20, RequestSeconds 15,
//   MaxBodyBytes 1 MB.
public static class Limits
{
    public const string Accounts = "accounts";
    public const string Sessions = "sessions";

    public sealed record Settings(int PerAddress, int PerToken, int AccountsPerAddressPerHour, int SessionsPerAddress,
        int RequestSeconds, long MaxBodyBytes)
    {
        public static Settings From(IConfiguration configuration)
        {
            int Int(string key, int fallback) =>
                int.TryParse(configuration["Server:Limits:" + key], NumberStyles.None, CultureInfo.InvariantCulture, out int v) && v > 0 ? v : fallback;
            return new Settings(Int("PerAddress", 300), Int("PerToken", 120), Int("AccountsPerAddressPerHour", 10),
                Int("SessionsPerAddress", 20), Int("RequestSeconds", 15), Int("MaxBodyBytes", 1024 * 1024));
        }
    }

    public static void AddArenaLimits(this WebApplicationBuilder builder)
    {
        // Read when the options are first needed, after every configuration source (tests add theirs last).
        var lazy = new Lazy<Settings>(() => Settings.From(builder.Configuration));
        Settings limits() => lazy.Value;
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.Limits.MaxRequestBodySize = limits().MaxBodyBytes;
            kestrel.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
            kestrel.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.AddRequestTimeouts(options => options.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = TimeSpan.FromSeconds(limits().RequestSeconds),
            TimeoutStatusCode = StatusCodes.Status503ServiceUnavailable,
        });
        builder.Services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    RateLimitPartition.GetFixedWindowLimiter("a:" + Address(context), _ => Window(limits().PerAddress, TimeSpan.FromMinutes(1)))),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    TokenKey(context) is { } token
                        ? RateLimitPartition.GetFixedWindowLimiter("t:" + token, _ => Window(limits().PerToken, TimeSpan.FromMinutes(1)))
                        : RateLimitPartition.GetNoLimiter("none")));
            options.AddPolicy(Accounts, context => RateLimitPartition.GetFixedWindowLimiter("acc:" + Address(context),
                _ => Window(limits().AccountsPerAddressPerHour, TimeSpan.FromHours(1))));
            options.AddPolicy(Sessions, context => RateLimitPartition.GetFixedWindowLimiter("ses:" + Address(context),
                _ => Window(limits().SessionsPerAddress, TimeSpan.FromMinutes(1))));
            options.OnRejected = async (rejected, cancellation) =>
            {
                HttpContext context = rejected.HttpContext;
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
                    context.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                await ApiErrors.Write(context, ErrorCodes.RateLimited, "Too many requests; slow down.");
            };
        });
    }

    public static void UseArenaLimits(this WebApplication app)
    {
        app.UseRateLimiter();
        app.UseRequestTimeouts();
    }

    private static FixedWindowRateLimiterOptions Window(int permits, TimeSpan window) => new()
    {
        PermitLimit = permits,
        Window = window,
        QueueLimit = 0,
        AutoReplenishment = true,
    };

    // The caller's address, as the connection gives it (behind a proxy this is the proxy's: see THREATS.md).
    private static string Address(HttpContext context) => AddressKey(context.Connection.RemoteIpAddress);

    // One caller to the limits: an IPv4 address (also when a dual-stack socket gives it IPv4-mapped), or an IPv6 /64 -
    // the network one machine or household is normally given, so rotating addresses inside it gains nothing.
    public static string AddressKey(System.Net.IPAddress? address)
    {
        if (address is null)
            return "unknown";
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
            return address.ToString();
        return Convert.ToHexStringLower(address.GetAddressBytes().AsSpan(0, 8)) + "/64";
    }

    // A short hash of the bearer token, so the limiter never holds the token itself.
    private static string? TokenKey(HttpContext context)
    {
        string? header = context.Request.Headers.Authorization;
        if (string.IsNullOrEmpty(header))
            return null;
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(header)))[..16];
    }
}
