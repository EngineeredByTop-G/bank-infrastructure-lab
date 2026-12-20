using System.Globalization;
using System.Text.Json;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
FeedCase.Root = Path.GetFullPath("runs/feed-recovery");
Directory.SetCurrentDirectory(AppContext.BaseDirectory);
try
{
    if (args.Length == 0 || args[0] == "serve")
    {
        int port = 5182;
        bool open = false;
        string? resume = null;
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
        await FeedWeb.Serve(port, resume, open);
        return 0;
    }
    if (args is ["help"] or ["--help"])
    {
        Console.WriteLine("""
            Feed Recovery · synthetic S1/E1 · C++20
            serve [--port 5182] [--resume ID] [--open]
            run MODE [file|udp]
            continue ID [resume|unavailable|conflict]
            list | show ID | report ID | export ID | recordings
            """);
        Console.WriteLine(string.Join(" | ", FeedCase.Modes.Keys));
        return 0;
    }
    if (args is ["recordings"])
    {
        Console.WriteLine(FeedPage.Recordings(true));
        return 0;
    }
    if (args is ["list"])
    {
        Console.WriteLine(JsonSerializer.Serialize(FeedCase.Ids(), FeedCase.Json));
        return 0;
    }
    var run = args switch
    {
        ["run", var mode] => await FeedCase.Run(mode, "file"),
        ["run", var mode, var transport] => await FeedCase.Run(mode, transport),
        ["continue", var id] => await FeedCase.Run("resume", "file", id),
        ["continue", var id, var mode] => await FeedCase.Run(mode, "file", id),
        ["show" or "report" or "export", var id] => FeedCase.Load(id),
        _ => throw new InvalidDataException("USAGE")
    };
    if (args[0] == "export")
    {
        string path = Path.Combine(FeedCase.Root, $"{run.Card.Id}-{Guid.NewGuid():N}.zip");
        using var output = File.Open(path, FileMode.CreateNew);
        output.Write(run.Bundle());
        Console.WriteLine(path);
    }
    else if (args[0] == "report")
        Console.WriteLine(FeedPage.Render(run, null, null));
    else
        Console.WriteLine(run.Text("manifest.json"));
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}
