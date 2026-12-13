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

    internal static DefenceReply View(DefenceRecord defence) => new()
    {
        build = RankedBuilds.FromJson(defence.BuildJson),
        buildHash = defence.BuildHash,
        rulesVersion = defence.RulesVersion,
        updatedAt = WireTime.Format(defence.UpdatedAt),
    };
}
