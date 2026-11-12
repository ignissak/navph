# Instructions for AI assistants

## Tests

- Do not write tests by default.
- If a test is needed to check your own work locally, put it under `Assets/Tests/`. That folder is git-ignored.
- Never commit or push test files, test assembly definitions (`*.Tests.asmdef`) or temporary test-runner scripts.
- Before committing, run `git status --short` and stage exact paths only. Never use `git add -A` or `git add .`.
- Never mention tests anywhere in the repo or on GitHub: not in commit messages, PR titles or descriptions, PR or issue comments, code comments or docs. This includes local or throwaway tests and their results. Do not add a "Testing" section to PRs.

## Generated code

- Match the style of the existing code in the repo. Keep comments short and only where a human would write them.
- Do not add generated scaffolding, helper docs, reports or changelogs unless asked.

# Feature creation

- Always create a new branch per new feature or bugfix. Name it after the feature or bugfix, e.g. `feature/ai-assistant` or `bugfix/ai-assistant`.
- Always test and create a new featrue in separate scene in unity
