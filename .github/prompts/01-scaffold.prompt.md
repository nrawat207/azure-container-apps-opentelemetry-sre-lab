---
agent: sre-lab-builder
description: "Phase 01: solution skeleton"
---
Check tools first: `dotnet --version` (10.x), `az`, `azd`, `docker`, `az bicep`. Report anything missing.

Create the layout in the spec: solution, projects, `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitignore` (include `.azure/`), `.dockerignore`, one multi-stage non-root `Dockerfile` per service (build context is the repo root), `LICENSE` (MIT), and `scripts/verify`.

Verify: `dotnet build` with zero warnings.
