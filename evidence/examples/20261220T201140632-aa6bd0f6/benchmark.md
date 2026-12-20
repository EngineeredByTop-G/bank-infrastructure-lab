# Useful in-order delivery · UDP loopback

20261220T201140632-aa6bd0f6 · Release, GCC, -O3 -DNDEBUG. One sender thread and a single ordering thread on the same shared host. No affinity. Other activity can affect every repeat. Rates represent scheduled unique events per second.

[Raw trial statistics](results.csv) · [Replay intervals](replay-requests.csv) · [Useful delay](delay.svg) · [First gap](burst.svg)

|Rate|Slots|Fault|Mode|Released / offered across three trials|Range of trial p99 (ms)|
|---:|---:|---|---|---:|---:|
|1000|256|healthy|single|3000 / 3000|0.537–2.279|
|1000|256|healthy|dual|3000 / 3000|0.465–4.045|
|1000|256|healthy|replay|3000 / 3000|0.490–0.546|
|1000|256|A100|single|297 / 3000|0.583–0.812|
|1000|256|A100|dual|3000 / 3000|0.538–0.688|
|1000|256|A100|replay|3000 / 3000|0.533–0.789|
|1000|256|burst|single|747 / 3000|0.491–7.287|
|1000|256|burst|dual|747 / 3000|0.451–0.592|
|1000|256|burst|replay|3000 / 3000|11.408–11.829|
|1000|6000|healthy|single|3000 / 3000|0.595–1.769|
|1000|6000|healthy|dual|3000 / 3000|0.519–0.618|
|1000|6000|healthy|replay|3000 / 3000|0.582–0.646|
|1000|6000|A100|single|297 / 3000|0.614–0.846|
|1000|6000|A100|dual|3000 / 3000|0.522–0.724|
|1000|6000|A100|replay|3000 / 3000|0.587–6.558|
|1000|6000|burst|single|747 / 3000|0.492–0.674|
|1000|6000|burst|dual|747 / 3000|0.462–0.729|
|1000|6000|burst|replay|3000 / 3000|11.413–11.497|
|5000|256|healthy|single|15000 / 15000|0.459–0.865|
|5000|256|healthy|dual|15000 / 15000|0.495–1.053|
|5000|256|healthy|replay|15000 / 15000|0.527–0.739|
|5000|256|A100|single|297 / 15000|0.422–1.087|
|5000|256|A100|dual|15000 / 15000|0.473–3.959|
|5000|256|A100|replay|15000 / 15000|0.527–0.551|
|5000|256|burst|single|747 / 15000|0.409–0.559|
|5000|256|burst|dual|747 / 15000|0.425–0.470|
|5000|256|burst|replay|15000 / 15000|6.631–6.753|
|5000|6000|healthy|single|15000 / 15000|0.482–0.531|
|5000|6000|healthy|dual|15000 / 15000|0.512–0.540|
|5000|6000|healthy|replay|15000 / 15000|0.465–1.680|
|5000|6000|A100|single|297 / 15000|0.406–0.626|
|5000|6000|A100|dual|15000 / 15000|0.472–1.062|
|5000|6000|A100|replay|15000 / 15000|0.466–0.532|
|5000|6000|burst|single|747 / 15000|0.435–1.664|
|5000|6000|burst|dual|747 / 15000|0.406–0.467|
|5000|6000|burst|replay|15000 / 15000|6.650–6.720|

Only released records enter the nearest-rank percentiles. Count stalled and missing events before comparing delay. Original trace.csv has -1 for missing timestamps. See feed-recovery/README.md for the loss schedule, warm-up and drain.
