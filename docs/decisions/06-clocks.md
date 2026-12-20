# What delay matters?

Receive latency hides time behind gaps. A synchronous sender would reduce demand during a stall.

Use absolute deadlines in a separate sender thread and a shared steady clock. Measure until contiguous release. Count unresolved records outside the percentile denominator and disclose the counts.

Host scheduling and warm caches affect short trials. Throughput includes the drain, so the offered rate and goodput differ.

Use a longer controlled run and a validated synchronisation method if clocks move to separate machines.
