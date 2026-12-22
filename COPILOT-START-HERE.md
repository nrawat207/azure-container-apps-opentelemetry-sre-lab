# Build this repo with GitHub Copilot

1. Unzip, then `git init && git add -A && git commit -m "Copilot build kit"`.
2. Install .NET 10 SDK, Docker, Azure CLI with Bicep, and Azure Developer CLI. Open the folder in VS Code with GitHub Copilot.
3. Open Copilot Chat, choose Agent mode, select the `sre-lab-builder` agent and a strong coding model.
4. Run `/00-build-all`. Approve terminal commands after reading them, especially anything that runs `azd` or `az`.
5. If it pauses, send `continue`. In a new chat: `Resume from docs/BUILD_PROGRESS.md`.
6. Commit after each phase so you can roll back.
7. When done, select `sre-reviewer` and ask for a review.

Prompt files work in IDEs. With another Copilot surface, paste: "Follow .github/prompts/00-build-all.prompt.md".

`README.md` describes the finished product. Do not send it to a client until the definition of done in `docs/spec/requirements.md` is met and verified.
