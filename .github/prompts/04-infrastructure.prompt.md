---
agent: sre-lab-builder
description: "Phase 04: Bicep and azd"
---
Apply the [aca-bicep skill](../skills/aca-bicep/SKILL.md). Write `azure.yaml`, `infra/`, ADR-0002, and compile `infra/azuredeploy.json`.

Verify: `az bicep build`, `az bicep lint`; then ask before running `azd provision --preview` and `azd up`. After deploying, run the smoke test and a second `azd up`.
