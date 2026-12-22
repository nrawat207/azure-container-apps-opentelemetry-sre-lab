---
name: azdo-pipelines
description: "Create the Azure DevOps multi-stage pipeline for this repo. Use for anything under .azdo."
---
## Stages
1. `Validate` (all branches and PRs): restore, build, test with coverage, Bicep build and lint, secret and vulnerable-package scan.
2. `Dev` (main): `azd provision`, `azd deploy`, smoke test.
3. `UAT`: same, behind environment approval. 4. `Prod`: same, behind approval, after a `what-if` artifact is published.

## Rules
- Authenticate inside `AzureCLI@2` with a per-environment workload identity federation service connection; run `azd config set auth.useAzCliAuth true`. Install azd with the `setup-azd` task if the extension is present, and document the script install otherwise.
- Build images once. Promote the same image to later registries (`az acr import`) and deploy it (check the current `azd deploy --from-package` behavior).
- Variable groups `srelab-<env>` hold `AZURE_ENV_NAME`, `AZURE_LOCATION`, `AZURE_SUBSCRIPTION_ID`, `ALERT_EMAIL`.
- The setup doc covers: `azd pipeline config --provider azdo` as the shortcut, then manual service connections, variable groups, environments, approvals and the pipeline identity's roles (deploy resources and assign roles, scoped as narrowly as the subscription-level template allows).
