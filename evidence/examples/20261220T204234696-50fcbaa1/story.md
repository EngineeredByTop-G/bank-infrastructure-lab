# TX19 → EV19 · SIMULATED · FOUR_MEMBER_FIXTURE

20261220T204234696-50fcbaa1 · b1fede0a94fad3ed1c3be4a501ebe25d2a810cee480abb0ba598ae82df92818b

[Path](timeline.csv) · [Preflight](prediction.json) · [Defer](defer.json) · [Receiver trace](conflict/trace.csv)

Reply lost after commit. Both publishers withheld EV19. The independent ending manifest exposed gap [19,19]. Head 19, ending mirror cursor 18. One shared host.

|Evaluation|A|Applied|Decision|
|---|---:|---:|---|
|f00abb092b4b4f91a0546296da374d54|48|18|HOLD_RECONCILIATION|
|06aa0a8e923944ce9a566f30671ed62f|48|18|HOLD_INSUFFICIENT|
|072cf2ed087a4fa4884f9f94af4e4a6c|51|18|PENDING_SYNC|
|3e800e9abd38434dbde34d571d0f16a6|51|18|HOLD_CONFLICT|

A 48 vs 54 (+6) · B 32 vs 29 (-3) · C 20 vs 17 (-3)
