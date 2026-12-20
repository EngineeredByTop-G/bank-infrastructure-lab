# Register · deciding whether 51 units can be released

### Standalone application

In Ubuntu at the repository root, run `make register-web`. Open `http://127.0.0.1:5180` on this machine. The server listens on IPv4 loopback and exits after 30 idle minutes or Ctrl+C. It requires .NET 10, ASP.NET Core and SQLite. No C++ or routing lab is needed. The packaged Windows version uses the installed ASP.NET Core 10 runtime and Windows SQLite. Extract the entire folder and open **Start Register.cmd**. It requests an available port and opens the local address.

Each new case starts with synthetic data at 18. Holdings shows the reported mirror and official units. **Rebuild mirror** applies only committed journal entries. **Post to official book** records the transfer once and leaves the derived book behind. **Replay** catches up. **Run check** adds an immutable evaluation. The Journal separates submissions from economic effects. Decisions retains the original reports, reasons and resolution references. The Cases menu reopens older databases from the same working directory. An evidence download includes the initial comparison and the latest decision. During unequal cutoffs latest.csv contains only headers.

The CLI uses the same database. Use the session returned by `new` in place of SESSION. Existing sessions are under `runs/register-*/register.db`. This local lab assumes trusted users and a writable, private working directory.

```bash
make register-build
dotnet register/bin/Release/net10.0/Register.dll new
dotnet register/bin/Release/net10.0/Register.dll repair SESSION
dotnet register/bin/Release/net10.0/Register.dll post SESSION TX19 B A 3
dotnet register/bin/Release/net10.0/Register.dll repair SESSION
dotnet register/bin/Release/net10.0/Register.dll evaluate SESSION A 51
dotnet register/bin/Release/net10.0/Register.dll export SESSION
sqlite3 -readonly -header -csv runs/SESSION/register.db < register/sql/history.sql
```

`make register-check` runs the HTTP and CLI regression tests after the portfolio's locked restore. The standalone app keeps input validation, posting and evidence writes in one transaction for each desk action. Stale pages must refresh before making a change. A changed retry freezes the case for investigation. Creating a separate case preserves the quarantined one. Each app session is synthetic and independent of the integrated run.

From the root run `make bootstrap register-demo`. Open the printed directory. For the isolated first comparison run `bash register/tests/foundation.sh`. This reads the CSV fixtures directly with SQLite and compares an independent signed fold to expected-18.csv. Event 19 is excluded from the calculation.

```text
Admission and ID → durable pending → atomic debit, credit, event and receipt
                                             ↓ ordered tail
                 immutable snapshots ← mirror positions, cursor and receipt
                         ↓ inventory union
                   recorded evaluation
```

[Books.cs](Books.cs) admits a stable instruction and posts inside an immediate transaction. The request carries a proposed sequence and event ID. Only commit makes them a journal entry. On a bounded busy timeout look up the same ID and retry the same digest. A restart never trusts a cursor without its positions. The mirror refuses gaps and the caller re-reads the tail. A collision goes into quarantine. This version deliberately requires manual investigation and a trusted new store to clear a conflict.

[Policy.cs](Policy.cs) captures a matched read. The imported corrupt snapshot remains separate from the derived book. Nonpositive or malformed requests are rejected, conflicts take priority over stale history, and any break in the requested asset takes priority over insufficiency. Missing both, one-sided keys, NULL and zero remain distinct. A historical comparison rewinds a copy of current official holdings to the mirror cursor and cannot issue a current approval.

To inspect the recorded initial evaluation directly select the register-demo directory ID printed by the program.

```bash
sqlite3 -readonly -header -csv runs/ID/register.db < register/sql/inspect.sql
```

The independent [SQL](sql/reconcile.sql) reads three views on one cutoff. The inventory is the set of required keys. The other views are immutable snapshots. The restart and race tests use fresh databases and separate connections. The three exit codes 71, 72 and 73 identify debit, lost reply and mirror interruption. No legal finality or multi-host durability is claimed.

[Incident note](../docs/custody-incident.md) · [Schema](sql/schema.sql) · [Failure cases](tests/RegisterTests.cs)

### Reading the exception report

Run `make register-demo` and open the printed directory. Under `initial.comparison` in decision.json the FUND inventory has three keys and three exceptions. Each side reports known, missing and unknown row counts. A null total means a complete sum was unavailable. A present zero counts as known. Overflow has its own flag. Compare edges.json with historical.json to distinguish incomplete data at one cutoff from two different cutoffs.

