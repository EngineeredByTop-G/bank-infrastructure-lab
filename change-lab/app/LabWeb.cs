using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

static class LabWeb
{
    public static async Task Serve(int port, string? resume, bool open)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 4096);
        await using var web = builder.Build();
        string token = RandomNumberGenerator.GetHexString(48);
        string latest = resume == null ? Trials.Execute("all").Id : Trials.Open(resume).Id;
        using var busy = new SemaphoreSlim(1, 1);
        long accessed = Stopwatch.GetTimestamp();
        web.Use(async (context, next) =>
        {
            var h = context.Response.Headers;
            h.CacheControl = "no-store";
            h["X-Content-Type-Options"] = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            h["Content-Security-Policy"] = "default-src 'none'; style-src 'self'; script-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
            var host = context.Request.Host;
            if (host.Host != "127.0.0.1" || host.Port != context.Connection.LocalPort)
            {
                context.Response.StatusCode = 400;
                return;
            }
            Interlocked.Exchange(ref accessed, Stopwatch.GetTimestamp());
            try
            {
                await next(context);
            }
            catch (Exception ex) when (!context.Response.HasStarted && ex is InvalidDataException or IOException or JsonException)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("Cannot verify this run or request. Check the saved files and experiment name.");
            }
        });
        web.MapGet("/", () => Results.Redirect("/runs/" + Volatile.Read(ref latest)));
        web.MapGet("/lab.css", () => Results.File(Path.Combine(AppContext.BaseDirectory, "lab.css"), "text/css"));
        web.MapGet("/progress.js", () => Results.Text("""
            document.addEventListener('submit', e => {
              const button = e.target.querySelector('button');
              button.disabled = true;
              button.textContent = 'Running probes…';
              e.target.setAttribute('aria-busy', 'true');
            });
            window.addEventListener('pageshow', e => { if (e.persisted) location.reload(); });
            """, "application/javascript"));
        web.MapGet("/history", () => Results.Content(LabPage.History(), "text/html; charset=utf-8"));
        web.MapGet("/runs/{id}", (string id, string? stage) =>
            Results.Content(LabPage.Render(Trials.Open(id), token, stage), "text/html; charset=utf-8"));
        web.MapGet("/runs/{id}/evidence", (string id) =>
            Results.File(Trials.Open(id).Bundle(), "application/zip", "change-" + id + ".zip"));
        web.MapGet("/runs/{id}/report", (string id) =>
            Results.File(System.Text.Encoding.UTF8.GetBytes(LabPage.Report(Trials.Open(id))), "text/html", "change-" + id + ".html"));
        web.MapGet("/runs/{id}/files/{name}", (string id, string name) =>
        {
            var trial = Trials.Open(id);
            if (!trial.Files.TryGetValue(name, out string? data))
                return Results.NotFound();
            return Results.Text(data, name.EndsWith(".json") ? "application/json" : "text/plain");
        });
        web.MapPost("/run", async (HttpContext context) =>
        {
            if (!context.Request.HasFormContentType)
                return Results.BadRequest();
            var form = await context.Request.ReadFormAsync();
            if (form["token"] != token)
                return Results.StatusCode(403);
            if (!await busy.WaitAsync(0))
                return Results.Text("A rehearsal is already running. Check History in a few seconds.", statusCode: 409);
            try
            {
                string mode = form["experiment"].ToString();
                var result = await Task.Run(() => Trials.Execute(mode));
                Volatile.Write(ref latest, result.Id);
                context.Response.Headers.Location = "/runs/" + result.Id;
                return Results.StatusCode(303);
            }
            finally { busy.Release(); }
        });
        await web.StartAsync();
        string url = web.Urls.Single() + "/runs/" + latest;
        Console.WriteLine(url);
        Console.WriteLine("Change Lab · local simulation. Ctrl+C stops the app. Closes after 30 minutes idle.");
        if (open)
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        using var timer = new Timer(_ =>
        {
            if (Stopwatch.GetElapsedTime(Interlocked.Read(ref accessed)) >= TimeSpan.FromMinutes(30))
                web.Lifetime.StopApplication();
        }, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        await Microsoft.Extensions.Hosting.HostingAbstractionsHostExtensions.WaitForShutdownAsync(web);
    }
}
