# TX19 → EV19 · SIMULATED · FOUR_MEMBER_FIXTURE

20261215T042805130-ea6f963e · b1fede0a94fad3ed1c3be4a501ebe25d2a810cee480abb0ba598ae82df92818b

[Path](timeline.csv) · [Preflight](prediction.json) · [Defer](defer.json) · [Replay](conflict/trace.csv)

Reply lost after commit. publisher feed_a + feed_b withheld 19. Head 19, gap [19,19], ending mirror cursor 18. One shared host.

|Evaluation|A|Applied|Decision|
|---|---:|---:|---|
|6bb3bfd0ddf14640b9e1cbb5a557ac16|48|18|HOLD_RECONCILIATION|
|764ea6c56e63402680927bcfc5c8c297|48|18|HOLD_INSUFFICIENT|
|acec91ae8d4341f2852dad0db0eb41f3|51|18|PENDING_SYNC|
|636d9bdeb2ab41e082223970701e1fae|51|18|HOLD_CONFLICT|

A 48 vs 54 (+6) · B 32 vs 29 (-3) · C 20 vs 17 (-3)
