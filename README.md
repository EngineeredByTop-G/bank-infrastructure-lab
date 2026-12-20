# Walk With Gowtham · The missing 19th event

[![Explore the banking infrastructure lab in 3D](web/preview.jpg)](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/)

**[Open the 3D lab](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/) · [Start guided tour](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#watch) · [Investigate](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#investigate) · [Explore the measurements](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#evidence)**

A synthetic banking infrastructure portfolio by [Gowtham Gowda Nagaraju](https://github.com/EngineeredByTop-G). Choose the animated tour with optional device narration or try the three [independent browser experiments](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#projects). The character is a 3D interpretation built from a generated reference texture. The web experience uses synthetic data. The native programs, fixtures and recorded results are included here.

| System | Try it in your browser | Run it from the repository root in Ubuntu |
|---|---|---|
| [Register](register/README.md) | [Compare all three balances](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#register) | `make register-web` |
| [Change Lab](change-lab/README.md) | [Test standby verification and rollback](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#change-lab) | `make change-web` |
| [Feed Recovery](feed-recovery/README.md) | [Recover a gap in event order](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#feed-recovery) | `make feed-web` |
| [Integrated demonstration](docs/demo.md) | [Compare four recorded endings](https://gowtham-banking-lab.quirkypeace32.chatgpt.site/#investigate) | `make demo` |

For the website alone, run `python3 -m http.server 8139 --bind 127.0.0.1 --directory web` and open [localhost](http://127.0.0.1:8139/). Run `node --test web-checks.mjs` with Node 22 or newer to compare the model and published data with the native evidence.

## Incident and reproduction notes


**Client A requested 51 FUND. The official book held 48.** Both totals were 100. The event-18 reconciliation found A +6, B −3 and C −3 on the mirror. Replay repaired the evidence. Only a new committed three-unit transfer changed eligibility.

[Run results](BUILD_STATUS.md) · [Local site](site/index.html) · [Register](register/README.md) · [Change Lab](change-lab/README.md) · [Feed Recovery](feed-recovery/README.md) · [Architecture](docs/architecture.md) · [Teaching guide](docs/milestones.md) · [Interview script](docs/demo.md)

### Start here

**Feed Recovery is available separately.** Run `make feed-web` in Ubuntu or open **Start Feed Recovery.cmd** in the extracted Windows package with WSL Ubuntu installed. Inspect a missing update, resume replay and compare the ordered positions. [Feed Recovery commands](feed-recovery/README.md) · [Verification results](BUILD_STATUS.md).

**Change Lab is available separately.** Run `make change-web` in Ubuntu or open **Start Change Lab.cmd** in the extracted Windows package. It runs local rehearsals and provides downloadable reports. [Change Lab commands](change-lab/README.md) · [Verification results](BUILD_STATUS.md).

**Register is available separately.** Run `make register-web` in Ubuntu or open **Start Register.cmd** in the extracted Windows package. [Register commands](register/README.md) · [Register verification](BUILD_STATUS.md) · [Decision history](evidence/examples/20261220T204109746-f30d81d2/desk-history.json).

From **PowerShell in this folder**, run the three projects and the complete incident with one command.

```powershell
wsl.exe -d Ubuntu -- make demo
```

The command restores locked dependencies, builds the programs and runs Register, the portable Change Lab, file and UDP Feed Recovery, then the integrated story. Each program prints a new evidence directory. The [incident page](site/incident.html) compares four recorded outcomes. To run the larger acceptance suite, use `wsl.exe -d Ubuntu -- make verify`. For the isolated live network, follow the [Change Lab procedure](change-lab/README.md).

Use Ubuntu 24.04 x86-64. This workspace was exercised in Ubuntu on WSL2. From PowerShell in this directory run `wsl.exe -d Ubuntu`, then enter the commands below in the Ubuntu shell. Stay in the repository root. For the current machine the dependencies are already installed.

```bash
# On a fresh Ubuntu 24.04 guest
sudo apt-get update
sudo apt-get install -y --no-install-recommends git make g++ cmake clang-format curl unzip libssl-dev sqlite3 libsqlite3-dev dotnet-sdk-10.0
make doctor
make bootstrap
make test
make story
make verify
```

The first restore contacts NuGet. The locked packages use the system SQLite library. No external service is needed for the portable demos. The optional Terraform installer downloads the pinned amd64 archive from HashiCorp and checks its SHA-256 against the published list. Use a dedicated Linux guest for live routing. See [lab setup and rollback](change-lab/README.md).

| Component | Exercised here |
|---|---|
| Linux / compute | Ubuntu 24.04.3 WSL2, x86-64, 12 guest CPUs, about 7.45 GiB |
| .NET | SDK 10.0.116, runtime 10.0.16, Microsoft.Data.Sqlite.Core 10.0.16, SQLitePCLRaw.provider.sqlite3 2.1.11 |
| C++ | GCC 13.3.0, C++20, CMake 3.28.3, OpenSSL 3.0.13, clang-format 18 |
| Storage / observer | SQLite 3.45.1, curl 8.5.0, GNU Make 4.3 |
| Routed only | Terraform 1.12.2 with built-in terraform_data, FRR 8.4.4, iproute2, iputils-ping |

### What to run

| Command | Evidence in a fresh runs directory |
|---|---|
| `make register-demo` | Compare control.txt with reconciliation.csv. Inspect decision.json, historical.json, restart-test.json and concurrency.json. |
| `make change-demo` | Loopback Kestrel and real HTTP, simulated path availability. Inspect prediction.json, timeline.csv, http-control.json and metrics.json. |
| `make feed-demo feed-udp` | Compare ordered.csv, gaps.json, trace.csv and replay-requests.csv in the two profiles. |
| `make story` | Follow instruction.json → pause/gaps.json → resume/ordered.csv → story.md. Use `PAUSE=1 make story` for manual replay. |
| `make story-unavailable story-conflict` | The final decisions must remain PENDING_SYNC and HOLD_CONFLICT respectively. |
| `make story-no-head` | Both copies of 19 arrive, and both books match. The ending signal stays unknown, so eligibility remains PENDING_SYNC. |
| `make verify` | Formatting, R and F suites, all portable demos, integrated negative controls, regenerated pages, checksums and links. |
| `make sanitize` | Separate ASan and UBSan instrumentation together in a Debug binary. |
| `make bench` | About two minutes here for 108 short UDP trials. Keep the entire fresh directory. |
| `make recompute` | Rebuild results from the latest benchmark here or its packaged example. Select a specific bundle with `make recompute RUN=runs/ID`. |
| `make report` | Generate five local HTML pages. Portable archived examples take precedence over throwaway runs. Missing results show “awaiting verified run”. |
| `make examples` | Copy the latest verified eligible examples to new ID directories, excluding databases, state and plan files. Large raw CSV uses gzip. |

Run manifests record relative checksums, source digest, inputs, time, profile and assertions. A PASS on a negative stimulus means the intended refusal was observed. Live observations and the benchmark are separate from portable correctness gates. Local source exports may report an unversioned tree. No commits are required. A source digest identifies the code and inputs available to a run.

This is a synthetic personal project generated and exercised by Codex from Gowtham's brief. See the [engineering log](docs/engineering-log.md) for attribution, defects and limitations. Only the browser model is hosted publicly. The Linux routing fixture is isolated. The four-member vote is simulated.

### Fresh source verification

Run `bash tools/clean-export.sh` from the Git workspace to make a fresh Linux checkout from a temporary index. This includes new source files, excludes ignored outputs, leaves the working index alone and creates no commit. It prints the temporary destination, restores locked packages, compiles, runs the portable suite, exercises the manual pause with `make pause-test`, instruments C++ and recomputes the packaged measurements. The temporary directory may disappear when the guest restarts. See [saved verification output](evidence/verification/clean-20261220.txt).

If you opened the ZIP, extract the entire folder before viewing `site/index.html` so that relative links work. From an extracted copy without Git metadata, run `make doctor bootstrap verify sanitize recompute` directly in Ubuntu. The live network requires the separate isolated guest procedure.

### Manual pause

Run `PAUSE=1 make story`. In another Ubuntu terminal at this same root inspect the printed paused.json, then run the displayed touch command for resume.ready. The command creates a signal file. The C++ process creates the separate resume directory. The test directory is unique for each attempt.
