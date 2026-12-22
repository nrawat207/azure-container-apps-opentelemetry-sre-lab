---
description: "Azure DevOps YAML standards"
applyTo: ".azdo/**/*.yml"
---
- Follow the azdo-pipelines skill. Workload identity federation only; no client secrets or PATs in YAML.
- Reusable stage templates; deployment jobs bound to Azure DevOps Environments `dev`, `uat`, `prod`.
- Pull requests run validation only. Only `main` deploys.
