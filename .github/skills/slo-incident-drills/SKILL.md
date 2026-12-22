---
name: slo-incident-drills
description: "Define SLOs, burn-rate alerts, KQL, load tests, fault drills and runbooks. Use for monitoring and incident work."
---
## KQL
Use workspace tables `AppRequests`, `AppDependencies`, `AppTraces`, `AppExceptions`, `AppMetrics`. Count with `sum(ItemCount)`, never `count()`. Correlate on `OperationId`.

Burn rate = observed bad ratio / (1 - SLO). Each alert requires both its long and short window above the threshold, and a minimum request count to avoid low-traffic noise. Deploy alerts as `Microsoft.Insights/scheduledQueryRules`.

## Workbook
SLI and error budget remaining, request rate, errors, p50/p95/p99, dependency latency, queue depth and dead letters (platform metrics), replica count.

## Drills and runbooks
`scripts/fault` changes env vars (creating a new revision), prints the expected alert and the stop command, and refuses `prod`. `stop` restores the exact prior setting.

Runbook sections: symptom, alert, impact, triage queries (copy-paste), trace walkthrough, mitigation, verification, follow-up.
