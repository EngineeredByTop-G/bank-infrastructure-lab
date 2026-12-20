# Useful in-order delivery · UDP loopback

20261215T042329341-60c18fde · Release, GCC, -O3 -DNDEBUG. One sender thread and a single ordering thread on the same shared host. No affinity. Other activity can affect every repeat. Rates represent scheduled unique events per second.

[Raw trial statistics](results.csv) · [Replay intervals](replay-requests.csv) · [Useful delay](delay.svg) · [First gap](burst.svg)

|Rate|Slots|Fault|Mode|Released / offered across three trials|Range of trial p99 (ms)|
|---:|---:|---|---|---:|---:|
|1000|256|healthy|single|3000 / 3000|0.242–0.320|
|1000|256|healthy|dual|3000 / 3000|0.274–0.294|
|1000|256|healthy|replay|3000 / 3000|0.268–0.318|
|1000|256|A100|single|297 / 3000|0.257–1.163|
|1000|256|A100|dual|3000 / 3000|0.248–0.399|
|1000|256|A100|replay|3000 / 3000|0.216–0.308|
|1000|256|burst|single|747 / 3000|0.228–0.316|
|1000|256|burst|dual|747 / 3000|0.202–0.311|
|1000|256|burst|replay|3000 / 3000|10.316–11.193|
|1000|6000|healthy|single|3000 / 3000|0.229–0.319|
|1000|6000|healthy|dual|3000 / 3000|0.238–0.322|
|1000|6000|healthy|replay|3000 / 3000|0.284–0.348|
|1000|6000|A100|single|297 / 3000|0.282–0.460|
|1000|6000|A100|dual|3000 / 3000|0.253–0.280|
|1000|6000|A100|replay|3000 / 3000|0.271–0.320|
|1000|6000|burst|single|747 / 3000|0.263–0.344|
|1000|6000|burst|dual|747 / 3000|0.222–0.262|
|1000|6000|burst|replay|3000 / 3000|11.187–11.277|
|5000|256|healthy|single|15000 / 15000|0.267–0.317|
|5000|256|healthy|dual|15000 / 15000|0.278–0.915|
|5000|256|healthy|replay|15000 / 15000|0.515–1.398|
|5000|256|A100|single|297 / 15000|0.264–6.327|
|5000|256|A100|dual|15000 / 15000|0.216–0.283|
|5000|256|A100|replay|15000 / 15000|0.205–0.225|
|5000|256|burst|single|747 / 15000|0.197–0.212|
|5000|256|burst|dual|747 / 15000|0.185–0.211|
|5000|256|burst|replay|15000 / 15000|6.368–6.393|
|5000|6000|healthy|single|15000 / 15000|0.196–0.220|
|5000|6000|healthy|dual|15000 / 15000|0.204–0.218|
|5000|6000|healthy|replay|15000 / 15000|0.227–0.290|
|5000|6000|A100|single|297 / 15000|0.220–0.288|
|5000|6000|A100|dual|15000 / 15000|0.218–0.227|
|5000|6000|A100|replay|15000 / 15000|0.211–1.837|
|5000|6000|burst|single|747 / 15000|0.188–0.237|
|5000|6000|burst|dual|747 / 15000|0.186–0.219|
|5000|6000|burst|replay|15000 / 15000|6.369–6.384|

Only released records enter the nearest-rank percentiles. Count stalled and missing events before comparing delay. Original trace.csv has -1 for missing timestamps. See feed-recovery/README.md for the loss schedule, warm-up and drain.
