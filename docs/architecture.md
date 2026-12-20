# One instruction, three observations

```text
Client -- R1 -- R2 (10 each link) -- R4 -- HTTP service
           \--- R3 (30 each link) ---/        |
                                               v
    H health writes                 Register instructions
                                     positions + events + receipt
                                               |
                         +----------+----------+----------+
                         |          |                     |
                     head.txt    A and B             replay.log
                         |          |                     |
                         +-------> C++ receiver <---------+
                                    |
                               ordered.csv
                                    |
                    mirror receipt + positions + cursor
                                    |
        official snapshot --> common-cut SQL --> decisions
```

One .NET build exposes independent subcommands. The service is a separate Kestrel process. The probe launches curl for each HTTP observation so the same client can run inside a network namespace. In the integrated run, after seeding through 18 the only official business transfer goes through POST. A separate H stream carries the canary and progress probes. The C++ process receives an export of the service's committed range. The control record comes from a separate status read. Both ultimately trust the same source.

The driver publishes the pre-replay report before starting a new receiver at the same validated checkpoint. The C++ receiver writes an ordered journal. The C# mirror validates that output against committed identities, ignores old receipts and applies only new ones. A conflicting copy quarantines the batch before mirror publication. On the conflict path the receiver may have tentatively reached 19 while the last externally trusted mirror stays at 18.

The live path carries HTTP and journal export through Linux routers. Publisher loss is separately injected at the application boundary. Leg A and B are logical copies. The lab never treats a routing change as evidence of packet loss. The separate UDP experiment runs on loopback. No money, public chain, real validator or financial finality is involved.

## Failure domains

Client and service depend on R1 and R4. R2 and R3 protect only transit. A dedicated collector and telemetry endpoint on 10.80.99.0/24 can communicate during a data outage. An out-of-band namespace observer reads kernel and FRR evidence without any forwarding link into that network. Quorum is a membership fixture on one service. There is no validator network in this profile. All processes share host resources, storage and a failure domain.
