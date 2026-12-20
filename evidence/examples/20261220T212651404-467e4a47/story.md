# TX19 → EV19 · SIMULATED · FOUR_MEMBER_FIXTURE

20261220T212651404-467e4a47 · b1fede0a94fad3ed1c3be4a501ebe25d2a810cee480abb0ba598ae82df92818b

[Path](timeline.csv) · [Preflight](prediction.json) · [Defer](defer.json) · [Receiver trace](conflict/trace.csv)

Reply lost after commit. Both publishers withheld EV19. The independent ending manifest exposed gap [19,19]. Head 19, ending mirror cursor 18. One shared host.

|Evaluation|A|Applied|Decision|
|---|---:|---:|---|
|f1708ec13b0f44dfa1096c7c37080466|48|18|HOLD_RECONCILIATION|
|9000ed9de07740619901291f6e080a01|48|18|HOLD_INSUFFICIENT|
|d1cd898fb0834109ae92506a4722fd20|51|18|PENDING_SYNC|
|4c326121b4104a65abd5b6a22cc85539|51|18|HOLD_CONFLICT|

A 48 vs 54 (+6) · B 32 vs 29 (-3) · C 20 vs 17 (-3)
