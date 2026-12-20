# How should the standby be exercised?

Equal-cost multipath can split the flow and obscure which router actually carried a request.

Assign 10 to primary links and 30 to alternate links in both directions. Withdraw primary on this isolated copy, prove both directions and a write, then restore before evaluating maintenance.

The standby normally carries no business traffic. The controlled canary is itself a disruption.

Use ECMP and per-flow tracing if the objective changes to aggregate capacity or active-active behaviour.
