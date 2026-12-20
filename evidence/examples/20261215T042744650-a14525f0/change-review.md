# Can the primary leave service?

Require preflight, three consecutive verified writes, an empty queue, a matching plan and an available rollback. A controlled isolation proves the canary can reach the service and return via R3 before withdrawing R2 in the measured rehearsal. If R3 is unavailable the decision is DEFER. Keep R2 up.

Compare prediction.json with switched.txt, timeline.csv and metrics.json. The pass criterion for N02 requires a verified fresh write after switching. The sample has three early read probes spaced 250 ms apart. A successful first probe cannot exclude a shorter outage. The route time includes sampling and both pings. Commit time includes lookup and the journal read. Both are observed upper bounds. The C# observer uses one monotonic clock and UTC for correlation. N05 takes one sample each second, with rollback at three misses, an age over 5 seconds or an inconsistent receipt. Probe delays can exceed a period.

On rollback restore both links, check R2 forward and return, heal connectivity, look up each pending ID before retry, verify the event and issue a new health write. Inspect steady.txt for live plan drift. Counts in metrics.json include intentional failures, retries and restart intervals. Unknown replies count attempts whose outcome was initially uncertain. Outstanding counts unresolved accepted work.

The live profile tests Linux routing and FRR. The portable profile models route availability. Both use one host and a four-vote fixture. Shared power, CPU, storage and the ingress and egress remain common failure points. No protocol finality is claimed.
