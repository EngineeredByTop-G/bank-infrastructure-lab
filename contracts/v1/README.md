# v1 on disk
UTF-8 without BOM, LF including final LF, no quotes, whitespace or escaping. See fixtures/v1 for exact header order. IDs are case-sensitive [A-Za-z0-9_-]{1,64}. Canonical nonnegative signed Int64 decimal, no leading zeros. One unit per FUND or BOND. No fractional units. Positive amount and sequence, distinct accounts. Empty units on imported comparisons mean unknown. Missing row means absent. Zero is a holding.

Each wire event is one LF-terminated record of at most 1024 bytes. Prepend literal v1, to the nine committed.csv fields in order. Hash those bytes with SHA-256. EV19.sha256 is the shared test vector. Stream, epoch and sequence identify one posting. Event and instruction IDs are unique per stream and epoch. Path, leg, attempt, run, scenario and timestamps are transport observations only. Reusing any identity with a changed payload stops publication.

checkpoint = opening.csv (complete one-stream snapshot at a single cutoff). head.txt = v1,stream,epoch,last_committed LF from an independent end marker. Absence leaves freshness unknown. A cursor records only contiguous applications. Reset requires loading a validated checkpoint for a new epoch into a new store. Never merge epochs. The fixture trusts the local source and filesystem. A digest detects a change but cannot authenticate an adversarial source.

Change the version for new fields, units or semantics. Keep previous byte vectors and add cross-language tests before accepting a new version.
