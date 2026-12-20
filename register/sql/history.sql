.bail on
SELECT rec.stream, rec.epoch, d.id AS evaluation, d.account, d.asset, d.request,
       d.cut AS official_cursor, rec.applied AS mirror_cursor, rec.head,
       rec.source AS mirror_source, d.outcome, d.flags, d.shortfall,
       (SELECT count(*) FROM exceptions x WHERE x.evaluation=d.id) AS exceptions,
       resolution.resolved_by, d.at AS evaluated_utc
FROM decisions d
JOIN decision_records rec ON rec.evaluation=d.id
LEFT JOIN resolutions resolution ON resolution.evaluation=d.id
ORDER BY d.rowid;
