# TX19 → EV19 · SIMULATED · FOUR_MEMBER_FIXTURE

20261220T210757509-6e061963 · b1fede0a94fad3ed1c3be4a501ebe25d2a810cee480abb0ba598ae82df92818b

[Path](timeline.csv) · [Preflight](prediction.json) · [Defer](defer.json) · [Receiver trace](conflict/trace.csv)

Reply lost after commit. Both publishers withheld EV19. The independent ending manifest exposed gap [19,19]. Head 19, ending mirror cursor 18. One shared host.

|Evaluation|A|Applied|Decision|
|---|---:|---:|---|
|b3a678fe28ba461ca51f30d7c3367259|48|18|HOLD_RECONCILIATION|
|c7ab559bb0bf42ddaee641db70ff6b95|48|18|HOLD_INSUFFICIENT|
|17e8ce7ede17464f80eba0239fb57635|51|18|PENDING_SYNC|
|4c58eaee8aa94bcab7ab8a828f57268a|51|18|HOLD_CONFLICT|

A 48 vs 54 (+6) · B 32 vs 29 (-3) · C 20 vs 17 (-3)
