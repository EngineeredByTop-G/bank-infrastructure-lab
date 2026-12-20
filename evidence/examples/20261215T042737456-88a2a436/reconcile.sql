WITH inventory AS (
 SELECT asset,account FROM expected_accounts
 UNION SELECT asset,account FROM official_at_cut
 UNION SELECT asset,account FROM mirror_at_cut
)
SELECT k.asset,k.account,o.units AS official_units,m.units AS mirror_units,
       m.units-o.units AS signed_delta,
       CASE WHEN o.account IS NULL AND m.account IS NULL THEN 'MISSING_BOTH'
            WHEN o.account IS NULL THEN 'MISSING_OFFICIAL'
            WHEN m.account IS NULL THEN 'MISSING_MIRROR'
            WHEN o.units IS NULL OR m.units IS NULL THEN 'UNKNOWN'
            WHEN o.units=m.units THEN 'MATCH' ELSE 'MISMATCH' END AS status
FROM inventory k
LEFT JOIN official_at_cut o USING (asset,account)
LEFT JOIN mirror_at_cut m USING (asset,account)
ORDER BY k.asset,k.account;
