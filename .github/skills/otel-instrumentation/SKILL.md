---
name: otel-instrumentation
description: "Instrument .NET services with OpenTelemetry and Azure Monitor. Use when adding or fixing traces, metrics, logs, sampling or context propagation."
---
## Setup (`AddServiceDefaults`)
- Resource attributes: `service.name`, `service.version` (build SHA), `service.instance.id`, `deployment.environment.name`.
- Instrument ASP.NET Core, HttpClient and runtime; add `ActivitySource` and `Meter` named `SreLab`, plus Azure SDK sources.
- If `APPLICATIONINSIGHTS_CONNECTION_STRING` is set, use Azure Monitor with the service's managed identity credential. If `OTEL_EXPORTER_OTLP_ENDPOINT` is set, add OTLP. Both absent must not crash.
- Logs go through `ILogger` with scopes, so trace and span IDs are attached. Exclude `/health/*` from traces.
- Sampling: the lab keeps 100% of traces. Check the installed distro's defaults (it may rate-limit) and set sampling explicitly.

## Service Bus and worker
- Azure SDK messaging spans may need `AppContext.SetSwitch("Azure.Experimental.EnableActivitySource", true)` before clients are created. Confirm for the pinned version.
- Producer stores `traceparent`/`tracestate` on the message; consumer starts a `Consumer` span that continues or links to it. Test this; do not assume it.
- The worker uses the generic host, so wire the exporter package directly.

## Custom metrics
| Name | Type | Tags |
|---|---|---|
| `srelab.orders.created` | counter | `outcome` |
| `srelab.order.fulfillment.duration` | histogram, seconds | `outcome` |
| `srelab.messaging.deadlettered` | counter | `reason` |
