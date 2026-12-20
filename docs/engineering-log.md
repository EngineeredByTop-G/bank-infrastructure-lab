# Engineering log

## Standalone Feed Recovery

Codex connected a local .NET interface to the same C++20 receiver used in the integrated incident. The Windows package runs the receiver in WSL Ubuntu. A standalone case compares the released prefix and account-level positions with independent CSV fixtures. The wrong-recipient experiment deliberately sends the credit to C. A continuous sequence can still have the wrong recipient, so the application separately reports REFERENCE_MISMATCH.

During review the record-limit error named the arrival after the one that exceeded the limit. The receiver had already incremented its valid count before constructing the diagnostic. It now tracks attempts separately. A second regression preserves the first conflict when a regressing head arrives. The replay path also rejects a record outside the requested interval. [Native checks](../feed-recovery/tests.hpp) exercise all three cases. The first standalone compile found a missing System.Diagnostics import. Adding it enabled the receiver subprocess and the [browser and CLI tests](../feed-recovery/tests/FeedTests.cs).

To repeat the application check independently, run `make bootstrap feed-check`. Compare the two rows per scenario in experiments.json, then inspect file-burst.csv and udp-burst.csv. Arrival times may differ. The journal, release order, replay request and per-account positions should agree.

## Standalone Change Lab

Codex added a standalone app using the same C# settlement service, policy, observer and SQLite journal as the routed tests. The dashboard executes isolated simulations. It can also inspect an exported FRRouting run without network privileges. The HTML report and ZIP are built from files whose contents have been checked against the saved manifest.

In an early clean Linux build, run `20261220T205653305-a0bd64fc` timed out after 2,004 ms on HT22 when three voters were restored. The observer reported failure. A separate read-only SQLite lookup returned `HT22|COMMITTED|HE22`. The caller had required a successful response before checking the journal. It now looks up the original instruction on an ambiguous response and independently checks its digest and event. The standalone stall experiment deliberately loses that reply again. The [regression suite](../change-lab/tests/ChangeTests.cs) requires the lookup and exactly one verification of HT16 on a fresh health stream. It also checks a damaged copy of a downloaded bundle without changing the original.

## Standalone Register

Codex added a standalone .NET project sharing Books, Policy, Event and the SQL files with the integrated runner. Each case stores the original imported mirror, the postings, the attempts, immutable decisions and separate references connecting exceptions to a later resolution. A second lookup with a changed instruction digest enters quarantine. Two simultaneous browser pages cannot submit against the same stale evaluation.

One prior check treated an overdraft as the only reason to reject a reused event ID. The added collision test proves that the system also refuses to trust the identity. The invalid-value tests now have separate synthetic event IDs so they still exercise their intended failures. The initial standalone compile also caught a missing access modifier on a generated regex. A Windows browser test instance subsequently locked the DLL during a rebuild. After stopping that instance, the workspace build and the independent source build passed. The Windows app is distributed outside the build tree.

The [new HTTP and CLI suite](../register/tests/DeskTests.cs) starts a real server, submits forms and checks a case after the server process exits. The [latest bundle](../evidence/examples/20261220T204109746-f30d81d2/manifest.json) records the assertions. The browser uses server-rendered HTML with no external services. The synthetic desk assumes a trusted local machine. Its local checks do not constitute an external audit.

## 20 December 2026 UTC · release retest

Codex reran the event 18 SQLite comparison before building the release. Review of the implementation found three cases that the original examples did not settle.

- **What does a sum mean if a holding is absent?** R02 now checks the number of known, missing and unknown FUND quantities on both sides. A partial sum cannot appear as the full balance. R01 checks that complete inputs give exactly 100 on each side. Change the E row in the edge fixture from blank to zero in a disposable copy and predict which count changes.
- **Can probe traffic conceal an old business head?** The service previously measured age from the latest commit across all streams. It now reads the S1 cursor and its matching event in one database snapshot. In the [routed observation](../evidence/examples/20261220T201108563-1436847b/freshness.json) the health stream advanced from 15 to 19 while S1 stayed at 18 with an identical commit time. N07 also enumerates all 16 possible four-member subsets. The previous implementation accepted only 1110 and 1111. Try 1011 and 1001 before checking the table.
- **Can the receiver actually restart?** F10 previously created another receiver object in one test process. The new test also stops the operating-system process at the replay boundary, requires exit 74 and starts a fresh binary. It replays the durable source from 15 and checks the ordered CSV and digest. The no-head incident separately tests a fully delivered stream without trusted ending evidence.

The first revised simulation failed during N07 in `runs/20261220T200539451-93a59664`. The first GET for HT22 after restart timed out. A read-only SQLite query showed the original instruction remained PENDING. A listener address alone was insufficient evidence of readiness. Startup now waits for one successful status response within five attempts, then compares the entire recovered receipt with the original acknowledgement. The [rerun](../evidence/examples/20261220T201107199-d09fb33b/restart-receipt.json) preserved that digest. Timed observations still use single attempts.

## 15 December 2026 · initial release

Gowtham provided the build brief, synthetic case and intended outcomes. Codex generated the implementation, tests, infrastructure, reports and documentation, installed the local Linux toolchain and ran the commands. No owner coding, unaided demonstration, independent human review, employment, certification or publishing outcome is claimed.

- Foundation used the standalone SQLite CLI to fold the supplied journal and compare the result with a manual CSV. The totals-only CLEAR is an intentional teaching control.
- The first .NET launch failed with `System.DllNotFoundException: Unable to load shared library 'sqlite3'`. Ubuntu supplied the versioned runtime. Installing libsqlite3-dev supplied the link required by the provider. The subsequent register run passed the three process exits.
- A simulated N04 run failed in `runs/20261215T041147243-ad9c2a58`. The first read after restart failed immediately after the ready marker appeared. I changed the service to write a temporary address file and atomically rename it. Further N04 runs included a successful restart and a separate no-route failure.
- On FRR 8.4.4 the command `show ip ospf interface brief` returned `No such interface name`. The first evidence included real neighbors, routes and rendered configuration but lacked that interface read. The revised observer queries each named interface and checks the numeric cost, one-second hello, four-second dead timer and full adjacency before approval.
- GCC rejected an uninitialised integer under -Werror. Initialising it and checking the entire from_chars result preserves strict integer parsing. CTest and the instrumented suite covered malformed UTF-8 bytes, overlong input and bounded buffering.
- The HTTP-only and highest-received controls are deliberately wrong teaching examples. The independent SQL, parity reference, seeded fold, reopening a database from another process, live next hops and raw-data recomputation provide distinct checks. They share the same author and host.

For independent practice pick a new row in the milestone guide, write down the prediction and run the command without copying the answer. Add only behaviour personally observed to a CV. Keep all portfolio claims framed as synthetic lab work.

The first manual pause run failed after the user-facing touch step. In runs/20261215T043220229-9aaa6670 the marker named resume collided with the receiver's output directory. The automated noninteractive path had passed. The new resume.ready signal is separate. The regression in tools/pause-test.sh reads the actual instruction, verifies PENDING_SYNC before issuing it and checks both the output and ELIGIBLE afterward. Run make pause-test independently.
