using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

static class RegisterWeb
{
    public static async Task Serve(int port, string? resume, bool open)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 4096);
        await using var app = builder.Build();
        string token = RandomNumberGenerator.GetHexString(48);
        string session = resume ?? Desk.NewSession();
        using (var db = Desk.Connect(session))
            db.Inspect(session);
        string Home(string id) => "/case/" + id;
        var lastAccess = Stopwatch.GetTimestamp();
        app.Use(async (context, next) =>
        {
            var h = context.Response.Headers;
            h.CacheControl = "no-store";
            h["X-Content-Type-Options"] = "nosniff";
            h["Referrer-Policy"] = "no-referrer";
            h["Content-Security-Policy"] = "default-src 'none'; style-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
            var host = context.Request.Host;
            if (host.Host != "127.0.0.1" || host.Port != context.Connection.LocalPort)
            {
                context.Response.StatusCode = 400;
                return;
            }
            Interlocked.Exchange(ref lastAccess, Stopwatch.GetTimestamp());
            try
            {
                await next(context);
            }
            catch (InvalidDataException ex) when (!context.Response.HasStarted)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync(ex.Message);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6 && !context.Response.HasStarted)
            {
                context.Response.StatusCode = 503;
                await context.Response.WriteAsync("BUSY. Refresh the case and check the original ID before retrying.");
            }
        });
        app.MapGet("/", () => Results.Redirect(Home(session)));
        app.MapGet("/register.css", () => Results.File(Path.Combine(AppContext.BaseDirectory, "register.css"), "text/css"));
        app.MapGet("/case/{id}", (string id, string? tab, string? notice) =>
        {
            using var db = Desk.Connect(id);
            return Results.Content(RegisterPage.Render(db.Inspect(id), token, tab ?? "holdings", notice), "text/html; charset=utf-8");
        });
        app.MapGet("/case/{id}/evidence", (string id) =>
        {
            using var db = Desk.Connect(id);
            return Results.File(Desk.Bundle(db.Inspect(id)), "application/zip", id + ".zip");
        });
        app.MapGet("/case/{id}/state", (string id) =>
        {
            using var db = Desk.Connect(id);
            return Results.Json(db.Inspect(id), Books.Json);
        });
        app.MapPost("/case/{id}", async (string id, HttpContext context) =>
        {
            if (!context.Request.HasFormContentType)
                return Results.BadRequest();
            var form = await context.Request.ReadFormAsync();
            string Get(string name) => form[name].ToString();
            if (Get("token") != token)
                return Results.StatusCode(403);
            string action = Get("action");
            string redirect;
            if (action == "new")
                redirect = Home(Desk.NewSession());
            else
            {
                using var db = Desk.Connect(id);
                try
                {
                    var command = new DeskCommand(action, Get("account"), Get("units"), Get("id"),
                        Get("from"), Get("to"), Get("unknown") == "on", Get("expected"));
                    db.Execute(id, command);
                    redirect = Home(id) + "?notice=" + action;
                }
                catch (InvalidDataException error)
                {
                    redirect = Home(id) + "?notice=" + Uri.EscapeDataString(error.Message);
                }
            }
            context.Response.Headers.Location = redirect;
            return Results.StatusCode(303);
        });
        await app.StartAsync();
        string url = app.Urls.Single() + Home(session);
        Console.WriteLine(url);
        Console.WriteLine("Local synthetic session. Stop with Ctrl+C. The server closes after 30 minutes of inactivity.");
        if (open)
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        using var timer = new Timer(_ =>
        {
            if (Stopwatch.GetElapsedTime(Interlocked.Read(ref lastAccess)) >= TimeSpan.FromMinutes(30))
                app.Lifetime.StopApplication();
        }, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        await Microsoft.Extensions.Hosting.HostingAbstractionsHostExtensions.WaitForShutdownAsync(app);
    }
}
