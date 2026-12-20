using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Data.Sqlite;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var root = Desk.Root;
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
if (OperatingSystem.IsWindows())
{
    NativeLibrary.SetDllImportResolver(typeof(SQLitePCL.SQLite3Provider_sqlite3).Assembly,
        (name, assembly, paths) => name == "sqlite3" ? NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "winsqlite3.dll")) : IntPtr.Zero);
}
SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
try
{
    if (args.Length == 0 || args[0] == "serve")
    {
        string? resume = null;
        int port = 5180;
        bool open = false;
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--open")
                open = true;
            else if (args[i] == "--resume" && i + 1 < args.Length)
                resume = args[++i];
            else if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[++i], out port) && port is >= 0 and <= 65535)
                continue;
            else
                throw new InvalidDataException("INVALID_OPTION");
        }
        await RegisterWeb.Serve(port, resume, open);
        return 0;
    }
    if (args[0] is "help" or "--help")
    {
        Console.WriteLine("""
            Register · synthetic FUND
            serve [--port 5180] [--resume SESSION] [--open]
            new | list | show SESSION | repair SESSION | export SESSION
            evaluate SESSION ACCOUNT UNITS [--unknown-head]
            post SESSION INSTRUCTION FROM TO UNITS
            """);
        return 0;
    }
    if (args is ["list"])
    {
        Console.WriteLine(JsonSerializer.Serialize(Desk.Sessions(), Books.Json));
        return 0;
    }
    string session = args switch
    {
        ["new"] => Desk.NewSession(),
        [_, var id, ..] => id,
        _ => throw new InvalidDataException("USAGE")
    };
    using var books = Desk.Connect(session);
    DeskCommand? command = args switch
    {
    ["new"] or ["show", _] or ["export", _] => null,
        ["repair", _] => new("repair"),
        ["evaluate", _, var account, var quantity] => new("evaluate", account, quantity),
        ["evaluate", _, var client, var amount, "--unknown-head"] => new("evaluate", client, amount, UnknownHead: true),
        ["post", _, var id, var from, var to, var units] => new("post", Units: units, Id: id, From: from, To: to),
        _ => throw new InvalidDataException("USAGE")
    };
    if (command != null)
        books.Execute(session, command);
    var state = books.Inspect(session);
    if (args[0] == "export")
    {
        var file = Path.Combine(root, session, $"evidence-{Guid.NewGuid():N}.zip");
        using var output = File.Open(file, FileMode.CreateNew);
        output.Write(Desk.Bundle(state));
        Console.WriteLine(file);
    }
    else
        Console.WriteLine(JsonSerializer.Serialize(state, Books.Json));
    return 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or SqliteException or OverflowException)
{
    Console.Error.WriteLine(ex is SqliteException { SqliteErrorCode: 5 or 6 } ? "BUSY" : ex.Message);
    return 2;
}
