# Change Lab · router maintenance

### Standalone application

In Windows, extract the Change Lab ZIP, double-click **Start Change Lab.cmd** and keep the terminal open. The app requires the ASP.NET Core 10 runtime. In Ubuntu, use `make change-web` from the repository root and open the printed loopback address. The initial full rehearsal takes several seconds. Each run uses a new synthetic SQLite database in `runs/change-lab`. History reopens old results. The web listener closes after 30 idle minutes.

The dashboard runs a local HTTP settlement service. The topology is simulated in this mode. The packaged FRR recording is a read-only view of a separately measured Linux run. A browser action cannot apply Terraform or change network routes. Choose a scenario tab to compare its route snapshot, decision and timed observations. The route shown for N04 is the blackout control. The totals include the deliberate faults. The offline HTML contains expandable evidence files. The ZIP preserves the exact bytes and their SHA-256 checksums. The checksums detect accidental changes and provide no third-party attestation.

| Experiment | What runs |
|---|---|
| `all` | N01–N08 including the preflight, controlled withdrawal, lost TX19 reply, deferral, outage, stall, voting and recovery |
| `preflight` | N01 with a temporary R3 canary and a return to R2. The approval is saved before any measured withdrawal. |
| `switch` | N01, N02 and N08 with three early status reads and a verified post-switch write |
| `defer` | N03 leaves R2 active while R3 is unavailable |
| `outage` | N04 and N08 distinguish a stopped listener from a missing path and verify restoration |
| `stall` | N05, N07 and N08 include a dropped reply on the three-vote recovery write. Lookup must reconcile it. |
| `retry` | N06 loses a committed reply, looks up TX19, retries it once and checks that one EV19 exists |

The CLI and browser read the same files when launched from the same working directory. Use the printed run ID in place of ID.

```bash
make change-build
app=change-lab/bin/Release/net10.0/ChangeLab.dll
dotnet "$app" run all
dotnet "$app" list
dotnet "$app" show ID
dotnet "$app" report ID > review.html
dotnet "$app" export ID
dotnet "$app" serve --port 0 --resume ID
```

Use `make bootstrap change-check` for N09–N16. These exercise each approval condition, the rollback thresholds, the browser forms and CLI, the saved evidence and rejection of a corrupted copy. The packaged app records its assembly digest in the manifest. The source suite records the digest from `bash tools/source.sh`. The local service restarts in process for the standalone app and in a separate process for the portfolio tests.

Run `make bootstrap change-demo` at the root for the simulated network and actual local service. The service uses fixtures/v1/health.csv for a different stream from the business journal. Four reachable members or a group of three allow a commit. Each side of a 2–2 fixture can read and acknowledge pending work. The experiment restarts the service, looks up the stable ID and resumes it after healing.

### Live reproduction on an isolated Ubuntu guest

After setup and an unprivileged `make bootstrap`, a dedicated guest with empty project state can run both cycles with one command.

```bash
sudo env "PATH=$HOME/.local/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/bin" bash tools/routed-release.sh
```

This checks for occupied namespaces, FRR directories and existing Terraform resources before starting. It plans, builds, tests, runs the live story, tears down and does a second build and teardown. It requests teardown on failure. If the guest stops abruptly, use the manual recovery instructions below.

In the test directory, compare the two **S1** commit timestamps in freshness.json. Health traffic advances the **H** stream independently. Check restart-receipt.json for the original accepted digest after the listener restarts. The observer allows up to five startup reads and records every attempt. Timed probes and instruction sends each get one attempt. The N07 mask table exercises every subset of the four fixture members.

The lab owns eight network namespaces, seven veth links and four pairs of FRR daemons managed by 19 Terraform resources. It sets forwarding only inside its four routers. Installation of the distribution FRR package can start the host service. Use a dedicated guest, keep the host FRR service inactive and launch only the namespaced daemons. This run installed the previously absent package with a temporary service mask and confirmed the host service remained inactive.

```bash
# Dedicated guest with no existing FRR service
sudo systemctl mask --runtime frr.service
sudo apt-get install -y --no-install-recommends frr iproute2 iputils-ping
sudo systemctl unmask --runtime frr.service
sudo systemctl disable frr.service
bash tools/terraform.sh
make bootstrap
make lab-plan
# Keep one terminal and the same working directory through teardown
lab_make() { sudo env "PATH=$HOME/.local/bin:/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/bin" make "$@"; }
lab_make lab-up
lab_make lab-test
lab_make story-routed
lab_make lab-down
# Cold rebuild and teardown
lab_make lab-up
lab_make lab-down
```

Use the same TF_VAR_octet value on every invocation if changing the default 80. Pass it explicitly to sudo env. The private network becomes 10.X.0.0/16 and the namespace prefix bpX. Each namespace has a local owner marker derived from the absolute infra directory. Do not move a live checkout. Keep the guest awake until teardown. If WSL restarts, namespaces disappear while Terraform state can remain. Run lab-down to reconcile the owned state, then rebuild. A failed prerequisite is BLOCKED. A failed experiment is FAIL. The routed commands have no portable fallback.

The modules are local versioned sources. Terraform's built-in provider ships with the exact CLI, so init produces no third-party provider lock. State and the .terraform directory stay local. The namespace adapter implements create and destroy. A steady plan checks declared changes. Separate live checks validate actual interface costs, OSPF timers, neighbors, kernel hops and HTTP. Never apply or destroy an unrelated state.

### Topology and dependency map

```text
                         a12 R2 a24
C .0.10 — west — R1   <             >   R4 — east — S .20.10
                         b13 R3 b34

collector .99.1 — mgmt — telemetry .99.2
```

The full address map is in [main.tf](infra/main.tf). On each transit the interface name names the endpoints and leg. The a links use 10, b links 30, area zero, point-to-point, hello 1 s and dead 4 s. Endpoint networks are passive. Both C and S have an explicit gateway. The collector has no service interface. Validator identities are logical voting sets within the service.

| Source → destination | Expected | Check |
|---|---|---|
| C → S TCP 18719 and return | Allow only with working data path | HTTP lookup and matched range from client namespace |
| S ↔ C | Allow | Two pings and matching next hops via R2 or R3 |
| C → telemetry, collector → S | Deny | No route to management or back into data |
| collector → telemetry | Allow during blackout | ICMP control independent of data |
| C → S with both transits down | Deny | No next hop and failed HTTP |

The collector check is a reachability control. Actual timeline collection is out-of-band on the host. Inspect prediction.json before switched.txt and compare the first verified commit with route verification. The degraded trial disables R3 and leaves R2 up. A separate blackout tests path loss. N05 uses three stalled probes, then restarts the fixture and heals the votes. N08 requires a post-recovery commit and a no-diff plan. See [change review](../docs/change-review.md).

**Rollback** on interruption or failure, run `sudo bash change-lab/route.sh both up`, then `sudo bash change-lab/route.sh wait primary`. Inspect the preserved timeline, reconcile outstanding IDs and rerun the checks in a fresh run. Always finish with lab-down. The service process runs under an unprivileged UID. The observer needs namespace privileges. This tests routing on one machine with a simulated voting rule. Real QBFT and HAProxy are optional and absent.
