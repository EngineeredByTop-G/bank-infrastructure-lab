# Client A · 51 FUND at event 18

HOLD_RECONCILIATION protects a client whose official 48 units fall three short. A mirror showing 54 could lead operations to release somebody else's units. Both totals are 100. At the same cutoff A has six extra on the mirror, B and C each have three fewer. The absolute deviations total twelve. Moving six corrects the allocation because every misplaced unit appears on two sides.

Preserve the suspect snapshot. Rebuild the derived view from 15 and compare the union of keys with register/sql/reconcile.sql. At 48/32/20 a second decision is HOLD_INSUFFICIENT. A correction cannot create a credit. Require a new committed transfer, an independently observed head and contiguous mirror receipts before a fresh check. Keep the first evaluation immutable.

Reproduce with make register-demo. Inspect decision.json, reconciliation.csv, concurrency.json and restart-test.json. The tests exercise lost responses and process interruption on one filesystem. They cannot prove recovery from disk loss or establish legal settlement. Revisit the policy if the source ceases to be authoritative.
