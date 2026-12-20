SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
string cmd = args.FirstOrDefault() ?? "test";
if (cmd == "serve") { Settlement.Serve(args[1], args[2]); return 0; }
if (cmd == "interrupt")
{
    using var b = new Books(args[1]);
    var e = Entry.Journal()[0];
    if (args[2] == "mirror")
        b.Consume(e, "mirror");
    else
        b.Post(e, true, args[2]);
    return 9;
}
var run = new Run(cmd, cmd switch { "change-demo" or "change-check" or "story" or "story-unavailable" or "story-conflict" or "story-no-head" => "SIMULATED", "feed-udp" or "bench" or "recompute" => "UDP_LOOPBACK", _ when cmd is "lab-up" or "lab-down" or "lab-plan" or "lab-test" or "story-routed" => "ROUTED_FIXTURE", _ => "FILE" });
try
{
    if (run.Profile == "ROUTED_FIXTURE")
    {
        var reason = Query($"bash tools/prereq.sh {cmd}");
        if (reason.Length > 0)
        {
            Console.Error.WriteLine(reason);
            run.End("BLOCKED", reason);
            return 2;
        }
    }
    switch (cmd)
    {
        case "change-check":
            await ChangeTests.Go(run);
            break;
        case "change-demo":
        case "lab-test":
            using (var lab = new Lab(run))
            {
                lab.Preflight();
                lab.LostReply();
                lab.Failures();
            }
            break;
        case "lab-plan":
        case "lab-up":
        case "lab-down":
            Call("bash", "change-lab/infra.sh", cmd, run.Dir);
            run.Pass(cmd);
            break;
        case "bench":
            Require(Wait(Start(".build/feed", "bench", run.Dir), 360) == 0, "benchmark");
            Bench.Charts(run);
            break;
        case "recompute":
            Bench.Recompute(run, args[1] == "" ? Evidence.Discover()["bench"] : args[1]);
            break;
        case "report":
            Site.Render(run);
            break;
        case "examples":
            Evidence.Export(run);
            break;
        case "verify":
            Evidence.Verify(run);
            break;
        case "feed-demo":
        case "feed-udp":
            Story.Demo(run);
            break;
        case "feed-check":
            await FeedTests.Go(run);
            break;
        case "story":
        case "story-routed":
        case "story-unavailable":
        case "story-conflict":
        case "story-no-head":
            Story.Go(run, cmd switch
            {
                "story-unavailable" => "unavailable",
                "story-conflict" => "conflict",
                "story-no-head" => "no-head",
                _ => "resume"
            });
            break;
        case "register-check":
            await DeskTests.Go(run);
            break;
        case "register-demo":
        case "test":
            RegisterTests.Go(run);
            if (cmd == "test")
            {
                Call("bash", "tools/ctest.sh", run.Dir);
                run.Pass("F01-F12 and 100 paired seeds");
                Story.Restart(run);
            }
            break;
        default:
            throw new ArgumentException(cmd);
    }
    run.End("PASS");
    return 0;
}
catch (Exception ex) { Console.Error.WriteLine(ex); run.End("FAIL", ex.Message.Replace(Environment.CurrentDirectory, ".")); return 1; }
