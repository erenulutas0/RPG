using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// The ranked arena (docs/73 task 07): the defence and the tickets.
public static class ArenaEndpoints
{
    public static void MapArenaDefence(this WebApplication app)
    {
        // The build other players fight: checked strictly, stored as ids, re-resolved at each fight.
        app.MapPut("/v1/arena/defence", async (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            (DefenceRequest? request, IResult? bodyError) = await JsonBody.Read<DefenceRequest>(context);
            if (bodyError is not null)
                return bodyError;
            (ArenaBuild? build, string? refused) = RankedBuilds.Check(request!.build, ArenaRules.Current);
            if (build is null)
                return ApiErrors.Reply(ErrorCodes.InvalidBuild, refused!);
            var defence = new DefenceRecord(caller!.PlayerId, RankedBuilds.ToJson(RankedBuilds.Data(build)), RankedBuilds.HashOf(build),
                build.RulesVersion, clock.GetUtcNow());
            store.Write(s =>
            {
                s.SetDefence(defence);
                return 0;
            });
            return Results.Json(View(defence));
        });

        app.MapGet("/v1/arena/defence", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            DefenceRecord? defence = store.Read(s => s.FindDefence(caller!.PlayerId));
            return defence is null ? ApiErrors.Reply(ErrorCodes.NoDefence, "No defence is set yet.") : Results.Json(View(defence));
        });

        app.MapGet("/v1/arena/tickets", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            DateTimeOffset now = clock.GetUtcNow();
            int used = store.Read(s => s.TicketsUsed(caller!.PlayerId, Tickets.Day(now)));
            return Results.Json(new TicketsReply
            {
                ticketsLeft = Tickets.Left(used),
                ticketsPerDay = Tickets.PerDay,
                resetsAt = WireTime.Format(Tickets.ResetsAt(now)),
            });
        });
    }

    public static void MapArenaFights(this WebApplication app)
    {
        // The current offer: three opponents near the player (task 09). A defence is needed to be offered.
        app.MapGet("/v1/arena/opponents", (HttpContext context, IStore store, TimeProvider clock, FightService fights) =>
            Opponents(context, store, clock, fights, refresh: false));

        // A free refresh: a new offer now, never repeating a foe offered today.
        app.MapPost("/v1/arena/opponents/refresh", (HttpContext context, IStore store, TimeProvider clock, FightService fights) =>
            Opponents(context, store, clock, fights, refresh: true));

        app.MapPost("/v1/arena/fights", async (HttpContext context, IStore store, TimeProvider clock, FightService fights) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            string? key = context.Request.Headers["Idempotency-Key"];
            if (!FightService.IsKey(key))
                return ApiErrors.Reply(ErrorCodes.BadRequest, "An Idempotency-Key header of 1-64 letters, digits, '-' or '_' is required.");
            (FightRequest? request, IResult? bodyError) = await JsonBody.Read<FightRequest>(context);
            if (bodyError is not null)
                return bodyError;
            FightService.Outcome outcome = fights.Fight(caller!.PlayerId, request!, key!);
            return outcome.Reply is not null ? Results.Json(outcome.Reply) : ApiErrors.Reply(outcome.ErrorCode!, outcome.Message!);
        });

        app.MapGet("/v1/arena/fights/{fightId}", (string fightId, HttpContext context, IStore store, TimeProvider clock, FightService fights) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            FightReply? reply = fights.Read(caller!.PlayerId, fightId);
            return reply is null ? ApiErrors.Reply(ErrorCodes.NotFound, "No such fight.") : Results.Json(reply);
        });

        app.MapGet("/v1/arena/fights", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            IReadOnlyList<FightListItem> list = store.Read(s => s.ListFights(caller!.PlayerId));
            return Results.Json(new FightHistoryReply { fights = list.Select(AccountEndpoints.Summary).ToArray() });
        });
    }

    public static void MapLeagues(this WebApplication app)
    {
        app.MapGet("/v1/arena/league", (HttpContext context, IStore store, TimeProvider clock, LeagueService leagues) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            leagues.CloseDue();
            return Results.Json(leagues.View(caller!.PlayerId));
        });

        app.MapGet("/v1/arena/claims", (HttpContext context, IStore store, TimeProvider clock, LeagueService leagues) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            leagues.CloseDue();
            IReadOnlyList<ClaimRecord> claims = store.Read(s => s.ListClaims(caller!.PlayerId, uncollectedOnly: true));
            return Results.Json(new ClaimsReply { claims = claims.Select(LeagueService.ClaimView).ToArray() });
        });

        // Collecting is idempotent: the first call marks the claim collected; every call answers the same claim.
        app.MapPost("/v1/arena/claims/{claimId}/collect", (string claimId, HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            ClaimRecord? claim = store.Write(s =>
            {
                ClaimRecord? found = s.FindClaim(caller!.PlayerId, claimId);
                if (found is null)
                    return null;
                s.MarkCollected(claimId, clock.GetUtcNow());
                return s.FindClaim(caller.PlayerId, claimId);
            });
            return claim is null ? ApiErrors.Reply(ErrorCodes.NotFound, "No such claim.") : Results.Json(LeagueService.ClaimView(claim));
        });
    }

    private static IResult Opponents(HttpContext context, IStore store, TimeProvider clock, FightService fights, bool refresh)
    {
        (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
        if (error is not null)
            return error;
        (OfferRecord? offer, string? code) = fights.Offer(caller!.PlayerId, refresh);
        return offer is null ? ApiErrors.Reply(code!, "Set a defence before asking for opponents.") : Results.Json(fights.Cards(offer));
    }

    internal static DefenceReply View(DefenceRecord defence) => new()
    {
        build = RankedBuilds.FromJson(defence.BuildJson),
        buildHash = defence.BuildHash,
        rulesVersion = defence.RulesVersion,
        updatedAt = WireTime.Format(defence.UpdatedAt),
    };
}
