.bail on
CREATE TEMP VIEW pair AS SELECT official,mirror,cut FROM decisions WHERE outcome='HOLD_RECONCILIATION' ORDER BY rowid LIMIT 1;
CREATE TEMP VIEW official_at_cut AS SELECT s.asset,s.account,s.units FROM snapshots s,pair p WHERE s.id=p.official AND s.book='official' AND s.stream='S1' AND s.epoch='E1' AND s.cut=p.cut;
CREATE TEMP VIEW mirror_at_cut AS SELECT s.asset,s.account,s.units FROM snapshots s,pair p WHERE s.id=p.mirror AND s.book='mirror' AND s.stream='S1' AND s.epoch='E1' AND s.cut=p.cut;
CREATE TEMP VIEW expected_accounts AS SELECT asset,account FROM inventory WHERE stream='S1' AND epoch='E1';
.read register/sql/reconcile.sql
