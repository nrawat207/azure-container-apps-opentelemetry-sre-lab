---
description: "C# coding standards"
applyTo: "**/*.cs,**/*.csproj,**/*.props"
---
- .NET 10, nullable enabled, warnings as errors, central package management.
- Minimal APIs with endpoint groups; ProblemDetails for errors; validate all input.
- `IHttpClientFactory` with `Microsoft.Extensions.Http.Resilience`. Retry only idempotent calls; `POST /orders` accepts an `Idempotency-Key`.
- Pass `CancellationToken` through. No `.Result` or `.Wait()`.
- Source-generated `LoggerMessage` with structured properties. Never log payment or personal data.
- Azure clients are singletons and use `ManagedIdentityCredential` in Azure, `DefaultAzureCredential` locally.
- Liveness checks the process only; readiness checks dependencies.
