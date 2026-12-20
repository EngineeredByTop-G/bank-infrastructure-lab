# What should the first benchmark claim?

The 30-second measurement windows in the proposal were starting values. A full factor grid over two rates, two capacities, three receiver modes, three loss patterns and three repeats requires 108 trials. Use 100 warm-up datagrams and one measured second per trial, with ten consecutive omissions every 500 records so the lowest rate encounters two bursts. Use 1000 and 5000 events/s on the shared guest.

The trade-off is a small sample for tail measurements and sensitivity to competing activity. Preserve both the latency distribution and the number of undelivered events. Repeat longer on a dedicated host before asserting sustained capacity. Never combine a file profile with loopback timings.
