# Where should a transfer become visible?

A lost response must leave an answerable ID. Separate services introduce a second failure boundary.

Admit a durable receipt and then atomically move both balances, append the event and finish the receipt in SQLite. The journal is the outbox. BEGIN IMMEDIATE serialises writers.

One file and one writer limit availability and throughput. Pending work needs reconciliation after a crash.

Revisit if sustained contention or independent failover requires a replicated authority. Keep the idempotency tests.
