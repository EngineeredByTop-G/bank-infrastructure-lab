using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

record Head(long Height, long Health, long Pending, double? AgeMs, DateTime Observed, DateTime? LastCommit);
record RangeReply(string Epoch, long Head, Entry[] Events);

static class Settlement
{
    public static bool HasVotes(string membership) =>
        membership.Length == 4 && membership.All(x => x is '0' or '1') && membership.Count(x => x == '1') >= 3;

    public static WebApplication Start(string dir, string url, string? probeKey = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(url);
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 4096);
        var app = builder.Build();
        if (probeKey != null)
            app.Use(async (context, next) =>
            {
                if (context.Request.Headers["X-Lab-Probe"] != probeKey)
                {
                    context.Response.StatusCode = 403;
                    return;
                }
                await next(context);
            });
        Books Store(string stream) => new(dir + "/service.db", stream);
        bool Quorum() => HasVotes(File.ReadAllText(dir + "/members.txt").Trim());
        app.MapGet("/status", () =>
        {
            using var b = Store("S1");
            // One SQLite snapshot. A newly committed health probe cannot refresh S1.
            b.Exec("BEGIN");
            var height = b.Cursor();
            var date = b.One("SELECT committed FROM events WHERE stream='S1' AND epoch='E1' AND seq=$0", height) as string;
            var health = (long)b.One("SELECT seq FROM cursors WHERE book='official' AND stream='H' AND epoch='E1'")!;
            var pending = (long)b.One("SELECT count(*) FROM instructions WHERE state='PENDING' AND epoch='E1' AND stream IN ('S1','H')")!;
            b.Exec("COMMIT");
            DateTime? committed = date == null ? null : DateTime.Parse(date).ToUniversalTime();
            var observed = DateTime.UtcNow;
            return new Head(height, health, pending, (observed - committed)?.TotalMilliseconds, observed, committed);
        });
        app.MapPost("/instructions", (Entry e, HttpContext ctx) =>
        {
            if (e.Stream is not ("H" or "S1"))
                return Results.BadRequest();
            using var b = Store(e.Stream);
            var receipt = b.Post(e, Quorum());
            if (ctx.Request.Headers["X-Fault"] == "lose-reply" && receipt.State == "COMMITTED")
            {
                ctx.Abort();
                return Results.Empty;
            }
            return Results.Json(receipt);
        });
        app.MapGet("/instructions/{id}", (string id, string? stream) =>
        {
            using var b = Store(stream ?? "S1");
            return b.Lookup(id);
        });
        app.MapGet("/events", (long from, long to, string? stream) =>
        {
            if (stream is not (null or "S1" or "H"))
                return Results.NotFound();
            using var b = Store(stream ?? "S1");
            var head = b.Cursor();
            if (from < 1 || to < from || to > head || to - from >= 4096)
                return Results.NotFound();
            var events = b.Journal(from, to);
            return events.Length == to - from + 1 ? Results.Json(new RangeReply("E1", head, events)) : Results.NotFound();
        });
        app.StartAsync().GetAwaiter().GetResult();
        return app;
    }
    public static void Serve(string dir, string url)
    {
        using var app = Start(dir, url);
        File.WriteAllText(dir + "/starting", app.Urls.Single());
        File.Move(dir + "/starting", dir + "/ready.txt");
        while (!File.Exists(dir + "/stop"))
            Thread.Sleep(40);
        app.StopAsync().GetAwaiter().GetResult();
    }
}
