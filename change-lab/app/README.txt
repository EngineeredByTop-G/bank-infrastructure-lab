CHANGE LAB  /  GOWTHAM GOWDA NAGARAJU
Local network maintenance rehearsals

Extract the whole folder, then double-click Start Change Lab.cmd.
Keep the terminal open while using the app. Close it to stop.
Requires Microsoft ASP.NET Core Runtime 10. Windows supplies SQLite.
On Ubuntu use the same runtime and libsqlite3-dev, then run
dotnet ChangeLab.dll serve in this folder and open the printed address.

Each rehearsal starts a new synthetic ledger in runs/change-lab.
Use History to inspect a past run. Keep this directory writable.
Run "dotnet ChangeLab.dll help" for command-line options.

The local app models routing and runs a real HTTP service with a four-member
voting model. The recorded FRRouting run in the Windows package is read-only.
Routed tests run separately in an isolated Linux guest. No action in this
dashboard runs Terraform, changes host routes or sends real transactions.

Libraries supplied
Microsoft.Data.Sqlite.Core 10.0.16
SQLitePCLRaw.core 2.1.14
SQLitePCLRaw.provider.sqlite3 2.1.11

Built with Codex from Gowtham's project brief. Source and verification
records are included in the accompanying portfolio.
