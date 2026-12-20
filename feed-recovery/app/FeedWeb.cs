using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

static class FeedWeb
{
    public static async Task Serve(int port, string? resume, bool open)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 4096);
        await using var app = builder.Build();
        string latest = (resume == null ? await FeedCase.Run("pause", "file") : FeedCase.Load(resume)).Card.Id;
        string token = RandomNumberGenerator.GetHexString(48);
        using var gate = new SemaphoreSlim(1, 1);
        long activity = Stopwatch.GetTimestamp();
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.CacheControl = "no-store";
            headers["X-Content-Type-Options"] = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Content-Security-Policy"] = "default-src 'none'; style-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
            if (context.Request.Host.Host != "127.0.0.1" || context.Request.Host.Port != context.Connection.LocalPort)
            {
                context.Response.StatusCode = 400;
                return;
            }
            Interlocked.Exchange(ref activity, Stopwatch.GetTimestamp());
            try
            {
                await next(context);
            }
            catch (Exception ex) when (!context.Response.HasStarted && ex is InvalidDataException or IOException or JsonException)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("Unable to verify the run. Check the experiment, evidence and local receiver installation.");
            }
        });
        static IResult Html(string html) => Results.Content(html, "text/html; charset=utf-8");
        app.MapGet("/", () => Results.Redirect("/runs/" + Volatile.Read(ref latest)));
        app.MapGet("/feed.css", () => Results.File(Path.GetFullPath("feed.css"), "text/css"));
        app.MapGet("/history", () => Html(FeedPage.History()));
        app.MapGet("/recordings", () => Html(FeedPage.Recordings()));
        app.MapGet("/runs/{id}", (string id, int? step) => Html(FeedPage.Render(FeedCase.Load(id), token, step)));
        app.MapGet("/runs/{id}/evidence", (string id) =>
            Results.File(FeedCase.Load(id).Bundle(), "application/zip", "feed-" + id + ".zip"));
        app.MapGet("/runs/{id}/report", (string id) =>
            Results.File(Encoding.UTF8.GetBytes(FeedPage.Render(FeedCase.Load(id), null, null)), "text/html", "feed-" + id + ".html"));
        app.MapGet("/runs/{id}/files/{name}", (string id, string name) =>
        {
            if (!FeedCase.Load(id).Files.TryGetValue(name, out var bytes))
                return Results.NotFound();
            return Results.Bytes(bytes, name.EndsWith(".json") ? "application/json" : "text/plain");
        });
        app.MapPost("/run", async (HttpContext context) =>
        {
            if (!context.Request.HasFormContentType)
                return Results.BadRequest();
            var form = await context.Request.ReadFormAsync();
            if (form["token"] != token)
                return Results.StatusCode(403);
            if (!await gate.WaitAsync(0))
                return Results.Text("A run is in progress. Check History for the result.", statusCode: 409);
            try
            {
                var run = await FeedCase.Run(form["mode"].ToString(), form["transport"].ToString(),
                    form.ContainsKey("parent") ? form["parent"].ToString() : null);
                Volatile.Write(ref latest, run.Card.Id);
                context.Response.Headers.Location = "/runs/" + run.Card.Id;
                return Results.StatusCode(303);
            }
            finally { gate.Release(); }
        });
        await app.StartAsync();
        string url = app.Urls.Single() + "/runs/" + latest;
        Console.WriteLine(url);
        Console.WriteLine("Feed Recovery on loopback. Stop with Ctrl+C. Closes after 30 minutes idle.");
        if (open)
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        using var timer = new Timer(_ =>
        {
            if (Stopwatch.GetElapsedTime(Interlocked.Read(ref activity)) >= TimeSpan.FromMinutes(30))
                app.Lifetime.StopApplication();
        }, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        await Microsoft.Extensions.Hosting.HostingAbstractionsHostExtensions.WaitForShutdownAsync(app);
    }
}
