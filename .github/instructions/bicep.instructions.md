---
description: "Bicep standards"
applyTo: "infra/**/*.bicep,infra/**/*.json"
---
- `main.bicep` is subscription scoped, creates `rg-<env>`, and calls modules. Follow the aca-bicep skill.
- Parameters have `@description`; names use `uniqueString(subscription().id, environmentName, location)`.
- Tag everything with `azd-env-name`; tag each container app with `azd-service-name`.
- Role assignments use `guid()` names and the narrowest scope. No secrets in outputs.
- `az bicep build` and `az bicep lint` must report no warnings.
