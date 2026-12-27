<!-- One logical change per PR. The full bar lives in CONTRIBUTING.md. -->

## What & why

## Checklist

- [ ] `./verify.ps1` passes — the pull-request gates (format check, Release build, tests) as
      one local command (`dotnet csharpier format .` if the format step complains)
- [ ] Tests added/updated — merge-result assertions are verbatim behavior specs
- [ ] No hand edits to `src/Tailored/DefaultConfig.cs` or
      `tests/Tailored.Tests/Data/upstream-cases.json` — both are generated, re-run `tools/`
- [ ] New analyzer findings fixed in code, or triaged in `.editorconfig` with a one-sentence
      reason (bare suppressions don't get merged)
- [ ] Merge-engine behavior change? Proposed upstream first and linked here
- [ ] User-visible change? `[Unreleased]` entry added to CHANGELOG.md
