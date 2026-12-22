---
agent: sre-lab-builder
description: "Phase 05: SLOs, alerts, drills"
---
Apply the [slo-incident-drills skill](../skills/slo-incident-drills/SKILL.md). Create `docs/slo.md`, `docs/kql/`, alert rules and workbook in Bicep, `scripts/fault`, `scripts/load`, `tests/load/orders.js`, and one runbook per scenario.

Verify: k6 script runs; KQL executes against the workspace; each scenario is started, observed and stopped. Record alert firing times. Without Azure access, mark unverified.
