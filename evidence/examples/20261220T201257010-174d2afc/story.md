# TX19 → EV19 · SIMULATED · FOUR_MEMBER_FIXTURE

20261220T201257010-174d2afc · b1fede0a94fad3ed1c3be4a501ebe25d2a810cee480abb0ba598ae82df92818b

[Path](timeline.csv) · [Preflight](prediction.json) · [Defer](defer.json) · [Receiver trace](conflict/trace.csv)

Reply lost after commit. Both publishers withheld EV19. The independent ending manifest exposed gap [19,19]. Head 19, ending mirror cursor 18. One shared host.

|Evaluation|A|Applied|Decision|
|---|---:|---:|---|
|f17b46804faa48b7a3a819f9058fc2c5|48|18|HOLD_RECONCILIATION|
|d7acb3fa23fe450aa32d866f17a535be|48|18|HOLD_INSUFFICIENT|
|70c9af517f4a4d6da2da67e393e99a49|51|18|PENDING_SYNC|
|90d22614158e41a6b071939d88ba7faa|51|18|HOLD_CONFLICT|

A 48 vs 54 (+6) · B 32 vs 29 (-3) · C 20 vs 17 (-3)
