# Which two holdings should be compared?

A last-seen balance can lag a later commit. Comparing latest values would turn latency into a false allocation break.

Freeze both cursors in one transaction. Compare the inventory union only at a common stream, epoch and cutoff. Display a rewind separately as historical evidence.

An unavailable head delays eligibility even during a harmless outage.

Revisit if an authenticated watermark with a precisely bounded staleness policy becomes available.
