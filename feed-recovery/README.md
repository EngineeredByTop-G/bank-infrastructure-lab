# Feed Recovery · deciding whether a position is current

### Standalone application

On this Windows machine extract the entire app ZIP and open **Start Feed Recovery.cmd**. Keep its terminal open. The ASP.NET Core 10 app uses the installed WSL Ubuntu distribution to run the included x86-64 C++20 receiver with libcrypto.so.3. Use a writable local drive mounted under /mnt in Ubuntu. The dashboard binds to Windows loopback and closes after 30 idle minutes. A Linux build uses the same C++ executable directly. No external feed or financial account is involved.

From Ubuntu at the repository root use `make feed-web`. The initial case withholds EV19 from both legs and supplies a separate ending manifest. Select a trace step to inspect the cursor, buffer and client positions at that observation. **Resume** makes a new child run from the checked replay source, the original transport and checkpoint 15. The receiver reconstructs the prefix before requesting the missing record. The parent remains available in History. The app can also continue with replay unavailable or introduce a changed copy. Each continuation validates the original binary and inputs first.

| CLI mode | Experiment |
|---|---|
| `pause`, `resume`, `unavailable` | Known trailing gap, recovered late copy or two unsuccessful requests |
| `healthy`, `reorder`, `single` | Both feeds, out-of-order packets or a missed A copy supplied by B |
| `middle`, `race` | Repair 17–18 as one range or allow A to fill 17 while replay is in flight |
| `no-head`, `conflict` | Ending manifest withheld or an altered EV19 after replay |
| `epoch`, `overflow` | Foreign epoch or a one-record pending budget |
| `swap` | Wrong recipient with conserved total. The independent comparison returns REFERENCE_MISMATCH even if the receiver reached the source head. |
| `restart` | Interrupt after the replay read and rebuild from the durable log in a second receiver process |

Use the ID printed by the first command that runs a case. Launch the CLI and dashboard from the same working directory to share history.

```bash
make feed-build
app=feed-recovery/app/bin/Release/net10.0/FeedRecovery.dll
dotnet "$app" run pause udp
dotnet "$app" continue ID resume
dotnet "$app" list
dotnet "$app" show ID
dotnet "$app" report ID > feed-review.html
dotnet "$app" export ID
dotnet "$app" serve --port 0 --resume ID
```

The trace records elapsed observer microseconds, including file I/O. The release table names the source of each original record and the arrival that let it leave the pending map. The experiment uses the four-event v1 journal. Position and digest checks sit outside the C++ receiver. Evidence ZIPs contain the observations, oracle comparison and checksums. The offline HTML needs no server. Checksums detect changed contents against the saved manifest and provide no third-party attestation.

The packaged **Lab results** page reads verified summaries of the recorded routed incident, three negative simulations and 108 measured trials. The command `dotnet FeedRecovery.dll recordings` prints the same HTML when the packaged reference directory is present. Source-only builds generate their own incident evidence with `make story story-unavailable story-conflict story-no-head` and benchmark records with `make bench recompute`. Use the isolated Change Lab procedure for live routing.

Run `make bootstrap test feed-check` for the C++ acceptance tests, 100 seeded folds and the [standalone application checks](tests/FeedTests.cs). The HTTP suite submits all fourteen modes on file and UDP. It verifies evidence downloads, saved history, the interrupted process, input validation and CLI reopening after server exit.

### C++ receiver

From the root run `make bootstrap test feed-demo feed-udp`. The file receiver and two ephemeral loopback UDP sockets use the same order and publisher omission. Compare ordered.csv and gaps.json. Event identity excludes the leg. Replayed events pass through the same parser and pending map.

```text
checkpoint 15 + feed A / B → next expected → bounded pending map → release
                head 19 → missing intervals → replay.log ────────────┘
```

The parser accepts only the [v1 wire record](../contracts/v1/README.md). The receiver owns records, tracks event, instruction and sequence collisions, and rejects oversized datagrams. The normal map holds at most 4096 pending records and 4 MiB of wire data. Map and history overhead is extra. At 65,536 identities reload a validated immutable checkpoint in a new process. Replay requests group adjacent missing sequences. The deterministic clock advances 5 ms before each attempt with at most two attempts and a 100 ms deadline. Synchronous local replay is checked for deadline overruns on return. A separate ending head is mandatory. Restart replays the immutable prefix from the checkpoint. An unrecognised epoch cannot enter the old book.

The executable supports `.build/feed pause OUT fixtures/v1/committed.csv fixtures/v1/head.txt`. Use a new OUT each time. Replace pause with resume, unavailable, conflict, file or udp. A conflict preserves both digests. F01–F12 and the 100-seed reference fold are in [tests.hpp](tests.hpp). The companion hand calculations are [expected-positions.csv](../fixtures/v1/expected-positions.csv).

### Interrupt the receiver

`make test` starts a receiver that exits with code 74 after reading replay 19 and before applying it. A new process uses only the opening checkpoint, the saved replay log and the separate head. Check receiver-restart.json and compare interrupted/trace.csv with restarted/ordered.csv. The new process must request 16–19 and reproduce the original sequence digest. The C++ suite separately rejects an E2 record against an E1 checkpoint.

In `make story-no-head` both legs supply 19. Without the separate ending signal, the receiver reports INCOMPLETE with HEAD_UNKNOWN. The desk can see its last continuous position and still cannot certify freshness.

### Fixed-rate pilot

Run `make bench` then `make recompute`. See [benchmark note](../docs/benchmark.md). Each of 108 trials warms the parser and sockets for 100 datagrams and measures one second of scheduled publications. A 12 ms quiet interval after the last packet drains the queue with a 100 ms planned drain ceiling. A separate sender sleeps until absolute steady-clock deadlines. The consumer orders single-threaded. The replay source is the precomputed in-memory journal in this transport harness. File demos sync the replay source to disk. Trials use seed 1901 to choose the first direction of alternating unit transfers. The benchmark ran alongside other build and lab tasks on a shared WSL guest. No sustained production performance is inferred.

- Two rates, 1000 and 5000 unique events/s, two pending limits, 256 and 6000, and three repeats per cell. Single A, dual A+B and dual with replay use an identical logical journal. Healthy, A100 and burst vary independently. One-based A100 skips every 100th publication on A. Burst skips 250–259 and every such block 500 events later on both enabled legs. Sequence = publication index + 15.
- trace.csv stores relative nanoseconds from one Linux steady clock, nominal resolution 1 ns. -1 means absent. Compare sent and arrived within the same leg. First arrival is the earliest available leg or replay. Release minus first arrival gives reorder wait. Release minus scheduled time gives useful delay. The gap marker timestamps first detection of an absent prefix.
- results.csv uses nearest rank over released records. A missing population has NA. A period miss is at least one offered interval late. Sender wake and per-copy send lateness are separate. Transport percentiles use delivered physical copies. Goodput includes drain. Achieved unique and copy rates use the last scheduled wake plus one period as the publication interval. The trial table retains timeout and buffer-exhaustion reasons. Never-seen counts exclude replay and may include records later recovered. Unresolved counts include blocked, missing or unadmitted records.
- Use `make sanitize` separately. Timing from instrumented code is excluded. Longer trials, hardware timestamping and a real remote transport would require a separate study.
