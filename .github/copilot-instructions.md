# Repository instructions

You are building `azure-container-apps-opentelemetry-sre-lab`. Read `docs/spec/requirements.md` before changing anything.

## Working loop
1. Open `docs/BUILD_PROGRESS.md` and take the first unchecked phase.
2. Read that phase's file in `.github/prompts/` and the skills it names.
3. Write complete code. No `TODO`, `...`, stubs or "left as an exercise".
4. Run the phase's verification commands. Fix failures before moving on.
5. Tick the box and record the commands run and their result.
6. Continue to the next phase without asking for permission.

## Stop and ask only when
- an Azure login, subscription, region, email address or Azure DevOps organisation is needed;
- a step would create billable resources or delete anything (`azd up`, `azd down`);
- the same failure persists after three different fixes.
If blocked on one phase, record why and continue with work that does not depend on it.

## Always
- Verify package versions, Azure API versions and CLI flags against the installed tool or official docs; do not guess. Pin what you use.
- No secrets, keys, connection strings with keys, or subscription IDs in the repo.
- Never weaken or delete a test to make it pass.
- Never claim something works unless you ran it. Mark unverified items as unverified.
