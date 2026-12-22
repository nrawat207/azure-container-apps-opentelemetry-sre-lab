---
description: "Telemetry standards"
applyTo: "src/**/*.cs"
---
- All telemetry setup lives in `SreLab.ServiceDefaults`. Follow the otel-instrumentation skill.
- `service.name` equals the service name in the spec.
- Custom metrics use meter `SreLab`; names are lowercase dotted; tags are low cardinality (never order IDs).
- Order IDs may be span attributes and log properties.
