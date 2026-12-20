# Useful in-order delivery · UDP loopback

20261220T212345902-ea236cf9 · Release, GCC, -O3 -DNDEBUG. One sender thread and a single ordering thread on the same shared host. No affinity. Other activity can affect every repeat. Rates represent scheduled unique events per second.

[Raw trial statistics](results.csv) · [Replay intervals](replay-requests.csv) · [Useful delay](delay.svg) · [First gap](burst.svg)

|Rate|Slots|Fault|Mode|Released / offered across three trials|Range of trial p99 (ms)|
|---:|---:|---|---|---:|---:|
|1000|256|healthy|single|3000 / 3000|0.247–0.294|
|1000|256|healthy|dual|3000 / 3000|0.305–0.325|
|1000|256|healthy|replay|3000 / 3000|0.308–9.288|
|1000|256|A100|single|297 / 3000|0.255–0.293|
|1000|256|A100|dual|3000 / 3000|0.239–0.323|
|1000|256|A100|replay|3000 / 3000|0.282–0.365|
|1000|256|burst|single|747 / 3000|0.204–0.298|
|1000|256|burst|dual|747 / 3000|0.288–0.368|
|1000|256|burst|replay|3000 / 3000|11.198–11.292|
|1000|6000|healthy|single|3000 / 3000|0.228–0.336|
|1000|6000|healthy|dual|3000 / 3000|0.281–0.324|
|1000|6000|healthy|replay|3000 / 3000|0.297–0.329|
|1000|6000|A100|single|297 / 3000|0.243–0.342|
|1000|6000|A100|dual|3000 / 3000|0.251–0.293|
|1000|6000|A100|replay|3000 / 3000|0.237–0.272|
|1000|6000|burst|single|747 / 3000|0.260–0.278|
|1000|6000|burst|dual|747 / 3000|0.321–0.371|
|1000|6000|burst|replay|3000 / 3000|11.254–11.618|
|5000|256|healthy|single|15000 / 15000|0.241–0.775|
|5000|256|healthy|dual|15000 / 15000|0.262–0.299|
|5000|256|healthy|replay|15000 / 15000|0.274–0.279|
|5000|256|A100|single|297 / 15000|0.309–0.333|
|5000|256|A100|dual|15000 / 15000|0.216–10.421|
|5000|256|A100|replay|15000 / 15000|0.187–0.273|
|5000|256|burst|single|747 / 15000|0.217–0.241|
|5000|256|burst|dual|747 / 15000|0.184–0.201|
|5000|256|burst|replay|15000 / 15000|6.378–6.577|
|5000|6000|healthy|single|15000 / 15000|0.221–0.230|
|5000|6000|healthy|dual|15000 / 15000|0.215–5.598|
|5000|6000|healthy|replay|15000 / 15000|0.202–0.239|
|5000|6000|A100|single|297 / 15000|0.246–0.294|
|5000|6000|A100|dual|15000 / 15000|0.230–7.823|
|5000|6000|A100|replay|15000 / 15000|0.210–0.285|
|5000|6000|burst|single|747 / 15000|0.202–0.459|
|5000|6000|burst|dual|747 / 15000|0.184–0.306|
|5000|6000|burst|replay|15000 / 15000|6.449–6.490|

Only released records enter the nearest-rank percentiles. Count stalled and missing events before comparing delay. Original trace.csv has -1 for missing timestamps. See feed-recovery/README.md for the loss schedule, warm-up and drain.
