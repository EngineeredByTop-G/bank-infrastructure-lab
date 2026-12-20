# How long may an out-of-order record wait?

Unbounded buffering can exhaust memory. Immediate replay can compete with the second leg.

Bound the map by records and wire bytes. Retain exact identity history up to 65,536 records. Give a second leg 5 ms, batch adjacent holes and cap at two attempts and 100 ms in the deterministic recovery path.

A full map or unverifiable prefix becomes incomplete. Restart requires a validated checkpoint. The byte cap counts payload bytes, so map overhead remains additional.

Measure peak occupancy and real path skew before tuning grace or introducing durable rolling checkpoints.
