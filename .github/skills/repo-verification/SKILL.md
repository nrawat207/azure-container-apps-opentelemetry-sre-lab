---
name: repo-verification
description: "Quality gate and final checks. Use before marking any phase complete."
---
`scripts/verify` runs, stopping on first failure: format check, build with warnings as errors, tests, Bicep build and lint, compiled template freshness, YAML parse of `azure.yaml` and `.azdo`, `docker compose config`, and a check that README-referenced paths exist.

Also search for `TODO`, `NotImplementedException`, `AccountKey=`, `SharedAccessKey=` and hardcoded GUIDs that are not built-in role IDs. The Service Bus and Cosmos emulators use published dummy keys: allow those only in local compose files.

Report results exactly. A skipped check is "skipped", not "passed".
