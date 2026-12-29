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
//   PerAddress 300, PerToken 120, AccountsPerAddressAtOnce 30 and AccountsPerAddressPerHour 10 (an IPv6 caller by its /64),
//   AccountsPerNetworkPerHour 150 (an IPv6 caller's /48), SessionsPerAddress 20, RequestSeconds 15, MaxBodyBytes 1 MB; for
//   the save's own path SaveSeconds 240, SavesAtOnce 256 and SavesAtOncePerAddress 32 (SaveSlots, LIST-7 task 112).
//   Counted in the store and not in memory: UploadsPerDay 20 and NamesPerDay 3, a UTC day for each player.
public static class Limits
{
    public const string Accounts = "accounts";
    public const string Sessions = "sessions";
    // The save's own time limit, upload and download (LIST-7 task 112): the only bodies that take minutes on a slow link.
    public const string Saves = "saves";

    public sealed record Settings(int PerAddress, int PerToken, int AccountsPerAddressPerHour, int SessionsPerAddress,
        int RequestSeconds, long MaxBodyBytes, int MaxDatabaseMb, int UploadsPerDay, int AccountsPerNetworkPerHour = 150,
        int SaveSeconds = 240, int SavesAtOnce = 256, int SavesAtOncePerAddress = 32, int AccountsPerAddressAtOnce = 30,
        int NamesPerDay = Cryptforge.Server.Rules.DisplayNames.DrawsPerDay)
    {
        public static Settings From(IConfiguration configuration)
        {
            int Int(string key, int fallback) =>
                int.TryParse(configuration["Server:Limits:" + key], NumberStyles.None, CultureInfo.InvariantCulture, out int v) && v > 0 ? v : fallback;
            return new Settings(Int("PerAddress", 300), Int("PerToken", 120), Int("AccountsPerAddressPerHour", 10),
                Int("SessionsPerAddress", 20), Int("RequestSeconds", 15), Int("MaxBodyBytes", 1024 * 1024), Int("MaxDatabaseMb", 20_480),
                Int("UploadsPerDay", Cryptforge.Server.Rules.SaveBackup.UploadsPerDay), Int("AccountsPerNetworkPerHour", 150),
                // Never shorter than any other request's.
                Math.Max(Int("SaveSeconds", 240), Int("RequestSeconds", 15)), Int("SavesAtOnce", 256), Int("SavesAtOncePerAddress", 32),
                Int("AccountsPerAddressAtOnce", 30), Int("NamesPerDay", Cryptforge.Server.Rules.DisplayNames.DrawsPerDay));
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
        builder.Services.AddRequestTimeouts(options =>
        {
            RequestTimeoutPolicy After(int seconds) => new()
            {
                Timeout = TimeSpan.FromSeconds(seconds),
                TimeoutStatusCode = StatusCodes.Status503ServiceUnavailable,
                // Every error is an ErrorReply; the framework's own answer has no body.
                WriteTimeoutResponse = context => ApiErrors.Write(context, ErrorCodes.Busy, "The request took too long; try again shortly."),
            };
            options.DefaultPolicy = After(limits().RequestSeconds);
            options.AddPolicy(Saves, After(limits().SaveSeconds));
        });
        builder.Services.AddSingleton(_ => new SaveSlots(limits().SavesAtOnce, limits().SavesAtOncePerAddress));
        builder.Services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    RateLimitPartition.GetFixedWindowLimiter("a:" + Address(context), _ => Window(limits().PerAddress, TimeSpan.FromMinutes(1)))),
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    TokenKey(context) is { } token
                        ? RateLimitPartition.GetFixedWindowLimiter("t:" + token, _ => Window(limits().PerToken, TimeSpan.FromMinutes(1)))
                        : RateLimitPartition.GetNoLimiter("none")),
                // Account creation, first by the caller's /64 (thirty at once, ten more an hour): asked before the /48's
                // budget below (the endpoint's policy, which the middleware chains after this global limiter), so one
                // /64's refused requests never spend its neighbours' share.
                PartitionedRateLimiter.Create<HttpContext, string>(context =>
                    context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName == Accounts
                        ? RateLimitPartition.GetTokenBucketLimiter("acc:" + Address(context), _ => Bucket(limits().AccountsPerAddressAtOnce, limits().AccountsPerAddressPerHour))
                        : RateLimitPartition.GetNoLimiter("none")));
            // Then by its /48 (task 42g, T36), a looser budget: a filler holds 65,536 /64s in one /48, but the players of
            // one mobile carrier share a /48 too.
            options.AddPolicy(Accounts, context => RateLimitPartition.GetTokenBucketLimiter("acc48:" + Address(context, AccountPrefixBits),
                _ => Bucket(limits().AccountsPerNetworkPerHour, limits().AccountsPerNetworkPerHour)));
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

    // So many at once, and one more as each share of the hour passes (docs/270). A school, a dormitory and a cafe are one
    // address each: with ten in a fixed hour the eleventh phone of a class was sent away for up to an hour.
    private static TokenBucketRateLimiterOptions Bucket(int atOnce, int perHour)
    {
        // Never a period under a second: above 3,600 an hour several come at a time.
        int each = (perHour + 3599) / 3600;
        return new TokenBucketRateLimiterOptions
        {
            TokenLimit = atOnce,
            TokensPerPeriod = each,
            ReplenishmentPeriod = TimeSpan.FromSeconds(3600.0 * each / perHour),
            QueueLimit = 0,
            AutoReplenishment = true,
        };
    }

    // The caller's address: the connection's, or - only when the connection comes from a listed proxy - the last hop of
    // X-Forwarded-For that is not a listed proxy (task 19, THREATS.md T20).
    internal static string Address(HttpContext context, int ipv6PrefixBits = 64) => AddressKey(Client(context), ipv6PrefixBits);

    internal static System.Net.IPAddress? Client(HttpContext context) =>
        ClientAddress(context.Connection.RemoteIpAddress, context.Request.Headers["X-Forwarded-For"],
            context.RequestServices.GetService<TrustedProxies>() ?? TrustedProxies.None);

    // The IPv6 network account creation also counts as one caller, with its own looser budget (T36): a /48, the block a
    // site, a rented server or a mobile carrier's region is given.
    public const int AccountPrefixBits = 48;

    // The client behind the connection. A header from an address that is not a listed proxy is a forgery and is not read;
    // from a listed proxy, the hops are read from the right, each listed proxy skipped, and the first that is not one is
    // the client (a client can write anything on the left of the chain, never on the right). A hop that does not parse
    // stops the walk at the last good address.
    public static System.Net.IPAddress? ClientAddress(System.Net.IPAddress? remote, string? forwardedFor, TrustedProxies trusted)
    {
        if (remote is null || !trusted.Contains(remote) || string.IsNullOrWhiteSpace(forwardedFor))
            return remote;
        System.Net.IPAddress client = remote;
        string[] hops = forwardedFor.Split(',');
        for (int i = hops.Length - 1; i >= 0; i--)
        {
            if (!TryHop(hops[i].Trim(), out System.Net.IPAddress? hop))
                return client;
            client = hop!;
            if (!trusted.Contains(hop!))
                return hop;
        }
        return client;
    }

    // One hop: an address, an IPv4 with a port, or an IPv6 in brackets with or without a port.
    private static bool TryHop(string text, out System.Net.IPAddress? address)
    {
        address = null;
        if (text.Length == 0)
            return false;
        if (text[0] == '[')
        {
            int close = text.IndexOf(']');
            return close > 1 && System.Net.IPAddress.TryParse(text.AsSpan(1, close - 1), out address);
        }
        int colon = text.IndexOf(':');
        if (colon > 0 && colon == text.LastIndexOf(':'))
            text = text[..colon];
        return System.Net.IPAddress.TryParse(text, out address);
    }

    // One caller to the limits: an IPv4 address (also when a dual-stack socket gives it IPv4-mapped), or an IPv6 /64 -
    // the network one machine or household is normally given, so rotating addresses inside it gains nothing. Account
    // creation's second budget passes 48 (AccountPrefixBits); requests, sessions and account creation's first budget
    // keep the /64, so the households of one provider's /48 never share them.
    public static string AddressKey(System.Net.IPAddress? address, int ipv6PrefixBits = 64)
    {
        if (address is null)
            return "unknown";
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
            return address.ToString();
        int bytes = Math.Clamp(ipv6PrefixBits, 8, 128) / 8;
        return Convert.ToHexStringLower(address.GetAddressBytes().AsSpan(0, bytes)) + "/" + (bytes * 8).ToString(CultureInfo.InvariantCulture);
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

// LIST-7 task 112: a save may take minutes, so the saves on their way at once are counted - each holds a connection and up to
// 0.7 MB - overall, by address and by player. Kept in memory only, like the rate limits. When there is no room:
// - A player's third takes the place of that player's oldest: a connection that died without a word would otherwise keep the
//   player out for minutes, while the phone that sent it is already sending again.
// - Past the overall number, the network that holds the most gives up its oldest, if it holds at least two more than the
//   newcomer's: nobody can shut the others out by sending slowly from one place. A network is an IPv6 /48 or an IPv4 /24.
// - Past an address's own number, the answer is "busy".
// A slot given up has its connection cut; that phone sends again.
public sealed class SaveSlots
{
    public const int PerPlayer = 2;

    private readonly int _most;
    private readonly int _mostPerAddress;
    // The slots held, the oldest first.
    private readonly List<Slot> _held = new();

    public SaveSlots(int most, int mostPerAddress)
    {
        _most = most;
        _mostPerAddress = mostPerAddress;
    }

    public int InUse
    {
        get
        {
            lock (_held)
                return _held.Count;
        }
    }

    // Null when there is no room; otherwise the slot, given back by its Dispose. drop cuts the connection it stands for: called
    // at most once, by whoever takes its place or by the server's stop.
    public IDisposable? TryTake(string playerId, System.Net.IPAddress? address, Action drop)
    {
        string from = Limits.AddressKey(address), network = Network(address);
        Slot? gives;
        Slot taken;
        lock (_held)
        {
            gives = _held.Count(s => s.Player == playerId) >= PerPlayer ? _held.Find(s => s.Player == playerId) : null;
            if (_held.Count(s => s.Address == from && s != gives) >= _mostPerAddress)
                return null;
            if (gives is null && _held.Count >= _most && (gives = OfTheBusiest(network)) is null)
                return null;
            if (gives is not null)
                _held.Remove(gives);
            taken = new Slot(this, playerId, from, network, drop);
            _held.Add(taken);
        }
        gives?.Drop();
        return taken;
    }

    // Cuts every save on its way for longer than this: the server's stop does not wait for a phone that needs minutes more than
    // it has, and the phone sends the save again.
    public void DropOlderThan(TimeSpan age)
    {
        Slot[] old;
        lock (_held)
        {
            old = _held.Where(s => s.Since.Elapsed > age).ToArray();
            _held.RemoveAll(old.Contains);
        }
        foreach (Slot slot in old)
            slot.Drop();
    }

    private Slot? OfTheBusiest(string newcomer)
    {
        IGrouping<string, Slot> busiest = _held.GroupBy(s => s.Network).MaxBy(g => g.Count())!;
        return busiest.Count() >= _held.Count(s => s.Network == newcomer) + 2 ? busiest.First() : null;
    }

    // Who shares a purse: a provider hands a customer up to an IPv6 /48; an IPv4 /24 is the closest to it.
    private static string Network(System.Net.IPAddress? address)
    {
        string key = Limits.AddressKey(address, 48);
        return key.Contains('/') || key.LastIndexOf('.') < 0 ? key : key[..key.LastIndexOf('.')];
    }

    private void Give(Slot slot)
    {
        lock (_held)
            _held.Remove(slot);
    }

    private sealed class Slot : IDisposable
    {
        public readonly string Player;
        public readonly string Address;
        public readonly string Network;
        public readonly System.Diagnostics.Stopwatch Since = System.Diagnostics.Stopwatch.StartNew();
        private readonly SaveSlots _slots;
        private Action? _drop;

        public Slot(SaveSlots slots, string player, string address, string network, Action drop)
        {
            _slots = slots;
            Player = player;
            Address = address;
            Network = network;
            _drop = drop;
        }

        public void Drop() => Interlocked.Exchange(ref _drop, null)?.Invoke();

        public void Dispose()
        {
            // Its request is over: nothing is left to cut.
            Interlocked.Exchange(ref _drop, null);
            _slots.Give(this);
        }
    }
}

// The proxies whose X-Forwarded-For is read (Server:TrustedProxies: addresses and CIDR ranges, comma separated; none by
// default). An IPv4-mapped IPv6 address is read as its IPv4.
public sealed class TrustedProxies
{
    public static readonly TrustedProxies None = new(Array.Empty<(byte[] prefix, int bits)>());

    private readonly (byte[] prefix, int bits)[] _ranges;

    private TrustedProxies((byte[] prefix, int bits)[] ranges) => _ranges = ranges;

    public static TrustedProxies Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return None;
        var ranges = new List<(byte[] prefix, int bits)>();
        foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int slash = part.IndexOf('/');
            if (!System.Net.IPAddress.TryParse(slash < 0 ? part : part[..slash], out System.Net.IPAddress? address))
                throw new ArgumentException("Server:TrustedProxies: not an address: " + part, nameof(text));
            byte[] bytes = Canonical(address).GetAddressBytes();
            int bits = bytes.Length * 8;
            if (slash >= 0 && (!int.TryParse(part[(slash + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out bits) || bits > bytes.Length * 8))
                throw new ArgumentException("Server:TrustedProxies: not a prefix length: " + part, nameof(text));
            ranges.Add((bytes, bits));
        }
        return new TrustedProxies(ranges.ToArray());
    }

    public bool Contains(System.Net.IPAddress address)
    {
        byte[] bytes = Canonical(address).GetAddressBytes();
        foreach ((byte[] prefix, int bits) in _ranges)
        {
            if (prefix.Length != bytes.Length)
                continue;
            int whole = bits / 8, rest = bits % 8;
            bool match = true;
            for (int i = 0; i < whole && match; i++)
                match = prefix[i] == bytes[i];
            if (match && rest > 0)
            {
                int mask = 0xFF << (8 - rest) & 0xFF;
                match = (prefix[whole] & mask) == (bytes[whole] & mask);
            }
            if (match)
                return true;
        }
        return false;
    }

    private static System.Net.IPAddress Canonical(System.Net.IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}

// Task 20 (docs/73 section 5, T36): the database file's ceiling (Server:Limits:MaxDatabaseMb, 20,480 by default). Past it,
// save uploads answer 503 storage_full, and new accounts already past 90 % of it (task 42g); fights go on. The file and its WAL are measured at most every
// five seconds, never per request.
public sealed class StorageGuard
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(5);
    private readonly string _path;
    private readonly long _ceiling;
    private readonly object _gate = new();
    private long _bytes;
    private long _measuredAt = long.MinValue;

    public StorageGuard(string path, int maxMb)
        : this(path, (long)maxMb * 1024 * 1024)
    {
    }

    public StorageGuard(string path, long ceilingBytes)
    {
        _path = path;
        _ceiling = ceilingBytes;
    }

    public long Bytes
    {
        get
        {
            lock (_gate)
            {
                long now = System.Diagnostics.Stopwatch.GetTimestamp();
                if (_measuredAt == long.MinValue || System.Diagnostics.Stopwatch.GetElapsedTime(_measuredAt, now) >= Every)
                {
                    _bytes = InUse(_path);
                    _measuredAt = now;
                }
                return _bytes;
            }
        }
    }

    public bool IsFull => Bytes >= _ceiling;

    // New accounts stop at 90 % of the ceiling (task 42g, T36), uploads at 100 %: the last tenth is kept for the saves of
    // the players already here, so a filler driving the database to its ceiling shuts out new players before old ones.
    public const double AccountsShare = 0.9;

    public bool AccountsFull => Bytes >= (long)(_ceiling * AccountsShare);

    // The database's pages in use, WAL included (page_count reads the newest state), free pages excluded: what rows hold,
    // which shrinks as rows go, while the file's length never does without VACUUM and the WAL keeps its largest size
    // (task 25). The file's length when it cannot be read.
    private static long InUse(string path)
    {
        if (!File.Exists(path))
            return 0;
        try
        {
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
            {
                DataSource = path, Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly, Pooling = false,
            }.ToString());
            connection.Open();
            long Pragma(string name)
            {
                using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA " + name + ";";
                return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
            }
            return (Pragma("page_count") - Pragma("freelist_count")) * Pragma("page_size");
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            return Size(path) + Size(path + "-wal");
        }
    }

    private static long Size(string file)
    {
        try
        {
            return File.Exists(file) ? new FileInfo(file).Length : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }
}

