---
agent: sre-lab-builder
description: "Phase 03: traces, metrics, logs"
---
Apply the [otel-instrumentation skill](../skills/otel-instrumentation/SKILL.md). Add ADR-0001.

Verify: unit tests assert the custom metrics and spans using in-memory exporters; locally, one order shows a single trace from gateway to worker in the Aspire dashboard with logs attached.
