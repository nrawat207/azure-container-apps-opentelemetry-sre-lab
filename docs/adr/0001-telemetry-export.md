# ADR-0001: Direct OpenTelemetry export, not the ACA managed OpenTelemetry agent

Status: Accepted

## Context

The lab emits traces, metrics and logs from five .NET services and one worker. Azure Container Apps offers a managed OpenTelemetry agent that forwards telemetry to Application Insights. That path does not accept metrics, and the lab's SLOs and alerts depend on custom metrics such as `srelab.orders.created` and `srelab.order.fulfillment.duration`.

## Decision

- Every service exports directly from the process to Application Insights when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set. Export uses Entra ID through `DefaultAzureCredential`, not an instrumentation key.
- All telemetry setup lives in one place, `AddSreLabTelemetry` in `src/SreLab.ServiceDefaults/Telemetry/TelemetryExtensions.cs`. Every service calls it through `AddServiceDefaults`.
- The exporter package is `Azure.Monitor.OpenTelemetry.Exporter` (1.10.0), added per signal to the shared OpenTelemetry pipeline. The spec names `Azure.Monitor.OpenTelemetry.AspNetCore`. That package is a one-call wrapper that configures the same pipeline. This lab already configures the pipeline explicitly in ServiceDefaults, so the wrapper would duplicate it. Both export the same data.
- Locally, OTLP goes to the Aspire dashboard when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.
- Trace context crosses Service Bus in `ApplicationProperties` as W3C `traceparent` and `tracestate`. The producer span is `order-created publish`, the consumer span is `order-created process`, and the worker's fulfilment span is `fulfil order`.
- Order IDs appear only as span attributes and log properties (`srelab.order.id`). They are never metric tags, to keep metric cardinality bounded.

## Consequences

- Telemetry reaches Application Insights without an agent, so metrics and traces both arrive.
- Each service needs the connection string and a managed identity with the Monitoring Metrics Publisher role. Phase 04 wires this in Bicep.
- Changing the exporter package later touches one file.
