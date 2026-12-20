#!/usr/bin/env bash
set -eu -o pipefail
out=${1:-runs/foundation-$(date -u +%s%N)}
mkdir -p "$out"
tail -1 fixtures/v1/committed.csv | sed 's/^/v1,/' | sha256sum | cut -d' ' -f1 > "$out/EV19.sha256"
diff contracts/v1/EV19.sha256 "$out/EV19.sha256"
sqlite3 -bail :memory: <<SQL
.mode csv
.import fixtures/v1/opening.csv opening
.import fixtures/v1/committed.csv journal
.import fixtures/v1/bad-mirror-18.csv bad
CREATE VIEW expected_accounts AS SELECT account,asset FROM opening;
CREATE VIEW official_at_cut AS
 SELECT o.asset,o.account,CAST(o.units AS INTEGER)+sum(CASE WHEN j.from_account=o.account THEN -j.units WHEN j.to_account=o.account THEN j.units ELSE 0 END) units
 FROM opening o JOIN journal j USING(stream_id,epoch,asset)
 WHERE CAST(j.seq AS INTEGER) BETWEEN 16 AND 18 GROUP BY o.asset,o.account;
CREATE VIEW mirror_at_cut AS SELECT asset,account,CAST(units AS INTEGER) units FROM bad WHERE stream_id='S1' AND epoch='E1' AND as_of_seq='18';
.headers on
.once "$out/reconciliation.csv"
.read register/sql/reconcile.sql
.headers off
.once "$out/control.txt"
SELECT sum(units), (SELECT sum(units) FROM mirror_at_cut),
 CASE WHEN sum(units)=(SELECT sum(units) FROM mirror_at_cut) THEN 'CLEAR' ELSE 'HOLD' END FROM official_at_cut;
SQL
sed -i 's/\r$//' "$out/"{control.txt,reconciliation.csv}
cat "$out/"{control.txt,reconciliation.csv}
if grep -qx '100,100,HOLD' "$out/control.txt"; then echo 'broken comparison unexpectedly passed'; exit 1; fi
grep -qx '100,100,CLEAR' "$out/control.txt"
echo 'EXPECTED FAIL: totals-only missed all three breaks' | tee -a "$out/control.txt"
diff -u fixtures/v1/expected-18.csv "$out/reconciliation.csv"
