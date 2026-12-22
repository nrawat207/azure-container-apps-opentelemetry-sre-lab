# Build progress
- [x] 01 Scaffold
- [x] 02 Services and tests
- [x] 03 Observability
- [ ] 04 Infrastructure and azd
- [ ] 05 SLOs, alerts, incident drills
- [ ] 06 Azure DevOps pipelines
- [ ] 07 Docs and final verification

## Evidence log
| Phase | Command | Result |
|---|---|---|
| 01 | `dotnet build SreLab.sln` | 0 warnings, 0 errors |
| 01 | `docker build` for GatewayApi, OrderApi, InventoryApi, PaymentApi, FulfillmentWorker | All five images built, run as UID 1654 |
| 01 | `GET /health/live` on the four HTTP services (container host ports 18081 to 18084) | HTTP 200 for each; FulfillmentWorker stays Up |
| 01 | `powershell -File scripts\verify.ps1` | format, build, secret/stub scan PASSED; test, bicep, compose SKIPPED (not present yet); exit 0 |
| 02 | `docker compose config --quiet` | PASSED |
| 02 | `docker compose up -d --build` | All nine services running; order-api, inventory-api, fulfillment-worker healthy after the Cosmos emulator finished starting |
| 02 | `powershell -File scripts\smoke-test.ps1` | PASSED: stock seeded, order accepted (202), order reached `fulfilled`, replayed Idempotency-Key returned the same order id |
| 02 | `dotnet test SreLab.sln` | 28 passed, 0 failed (unit and architecture tests) |
| 02 | `powershell -File scripts\verify.ps1` | format, build (warnings as errors), test, compose config, secret/stub scan PASSED; bicep SKIPPED (no infra yet); exit 0 |
| 03 | `docker compose up -d --build` then `scripts\smoke-test.ps1` | PASSED after rebuild |
| 03 | Aspire dashboard (`http://localhost:18888`), one trace | gateway-api `POST /orders/` to order-api to `order-created publish` to fulfillment-worker `order-created process` to `fulfil order` and Cosmos calls, with logs |
| 03 | `powershell -File scripts\verify.ps1` | format, build, 33 tests, compose config, secret scan PASSED; bicep SKIPPED; exit 0 |

Phase 03 deviations: the exporter is `Azure.Monitor.OpenTelemetry.Exporter` rather than the spec's `Azure.Monitor.OpenTelemetry.AspNetCore`. See [ADR-0001](./adr/0001-telemetry-export.md). Trace propagation uses an explicit `TraceContextPropagator`, because the global default is a no-op unless a host sets it.

## Open problems / unverified
- `scripts/verify.sh` fails under bash (WSL) with `dotnet: command not found`. It exits 1 and reports FAILED, as designed. Not verified on a machine with .NET SDK in bash.
- azd is 1.9.3 (1.41.0 available). Bicep CLI is 0.46.1 (0.50.24 available). Upgrade decision pending.
- MIT copyright holder name taken from README.md; confirm.
- Phase 02 deviation: integration tests with `WebApplicationFactory` were not written. Cosmos and Service Bus registrations make them heavy. The end-to-end path is covered by `scripts/smoke-test.ps1` against the compose stack instead.
- `scripts/smoke-test.sh` passes `bash -n` only. It has not been executed.
- Cosmos vnext emulator needs `GATEWAY_PUBLIC_ENDPOINT=cosmos-emulator:8081`, or containers hang on stock PUT. Set in `docker-compose.yml`.
- Test project uses `global.json` `test.runner = Microsoft.Testing.Platform`, which .NET 10 `dotnet test` requires.
