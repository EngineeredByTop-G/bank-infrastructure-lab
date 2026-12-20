using System.Globalization;
using System.Runtime.InteropServices;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
Trials.Root = Path.GetFullPath("runs/change-lab");
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
if (OperatingSystem.IsWindows())
    NativeLibrary.SetDllImportResolver(typeof(SQLitePCL.SQLite3Provider_sqlite3).Assembly,
        (name, assembly, paths) => name == "sqlite3" ? NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "winsqlite3.dll")) : IntPtr.Zero);
SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
try
{
    if (args.Length == 0 || args[0] == "serve")
    {
        int port = 5181;
        string? resume = null;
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
        await LabWeb.Serve(port, resume, open);
        return 0;
    }
    if (args is ["help"] or ["--help"])
    {
        Console.WriteLine("""
            Change Lab · simulated routing · four-member fixture
            serve [--port 5181] [--resume ID] [--open]
            run all|preflight|switch|defer|outage|stall|retry
            list | show ID | export ID | report ID
            """);
        return 0;
    }
    if (args is ["list"])
    {
        Console.WriteLine(JsonSerializer.Serialize(Trials.Ids(), Pretty));
        return 0;
    }
    var trial = args switch
    {
        ["run", var action] => Trials.Execute(action),
        ["show" or "export" or "report", var id] => Trials.Open(id),
        _ => throw new InvalidDataException("USAGE")
    };
    if (args[0] == "report")
        Console.WriteLine(LabPage.Report(trial));
    else if (args[0] == "export")
    {
        Directory.CreateDirectory(Trials.Root);
        string file = Path.Combine(Trials.Root, trial.Id + "-" + Guid.NewGuid().ToString("N") + ".zip");
        using var output = File.Open(file, FileMode.CreateNew);
        output.Write(trial.Bundle());
        Console.WriteLine(file);
    }
    else
        Console.WriteLine(trial.Text("manifest.json"));
    return trial.Outcome == "PASS" ? 0 : 1;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}
