# Contributing

Thanks for helping. Bug reports, fixes and upstream syncs are all welcome.

## Ground rules

The conflict engine is a port of [tailwind-merge](https://github.com/dcastil/tailwind-merge), and
`Tailor.Merge` should give exactly the results upstream's `twMerge` gives. The builders and
`MergeOver` are this project's own API and can change freely. So:

- If a `Tailor.Merge` result differs from upstream, that is a bug here. Include the upstream
  version and the output of `twMerge(...)` in your report.
- If you want a merge result upstream does not give, propose it upstream first. Project-specific
  behavior belongs in your own `Tailor.Extend(...)` configuration.
- Do not edit `src/Tailored/DefaultConfig.cs` or
  `tests/Tailored.Tests/Data/upstream-cases.json` by hand. Both are generated.

## Layout

```
src/Tailored/                      the library (no dependencies)
src/Tailored.DependencyInjection/  AddTailored(...) registrations
src/Tailored.Analyzers/            Roslyn analyzers (TLD rules), netstandard2.0
tests/Tailored.Tests/              TUnit suite + Data/upstream-cases.json
benchmarks/Tailored.Benchmarks/    BenchmarkDotNet baselines
tools/                             Node scripts that port upstream config and tests
docs/                              limitations and other prose docs
```

## Setup

You need the .NET 11 SDK (see `global.json`) and, for the port tools and formatting, Node.js 20+
and `dotnet tool restore`.

The target range (`net10.0` + `net11.0`) is deliberate: `params` spans, the modern runtime types
the engine uses, and .NET 8 having left support in November 2026. If an older target would block
you, open an issue before building on it. Debug builds target `net10.0` only for speed; Release
and CI build and test both.

```sh
./verify.ps1
```

`verify.ps1` is the sanctioned local command: it runs the same gates a pull request runs —
tool restore, format check, Release build, tests — in the same order, so "green here" and
"green in CI" are the same fact, not a coincidence. For a fast inner loop `dotnet build`
(Debug) is fine; every gate that decides merge lives in Release.

## Formatting and analyzers

[CSharpier](https://csharpier.com) owns layout; nothing else formats and nothing hand-tunes
against it. Apply with `dotnet csharpier format .`; Release and CI builds *check* (Debug skips
the check). `src/Tailored/DefaultConfig.cs` is excluded — the port tool owns its formatting.

Analyzer packages (NetAnalyzers, SonarAnalyzer, Meziantou, Roslynator, AsyncFixer — versions in
`Directory.Packages.props`, wiring in `Directory.Build.props`) run in every build with
warnings-as-errors. Policy for a new finding: fix it in code, or add a line to `.editorconfig`
with a one-sentence reason. Suppressions without reasons do not get merged. Rules that have
caught real bugs (the ordinal-string `MA0006` family) stay enforced.

## Tests

Tests assert merge results verbatim, so they double as behavior specs:

- `UpstreamCaseTests` runs every literal upstream assertion extracted from upstream's suite.
- `ManualPortTests` holds the hand ports extract.mjs reports as skipped (test.each loops).
- `PrefixBehaviorTests` pins the with-prefix / without-prefix semantics end to end.
- `AnalyzerTests` drives the TLD analyzers over in-memory Roslyn compilations.
- Everything else (`ConfigTests`, `ApiTests`, builders, fuzz, DI) is this project's own surface.

A change to the engine must keep all of them green; upstream cases are not editable to fit code.

## Syncing with a new upstream release

1. Check out the upstream tag, for example
   `git clone --branch tailwind-merge@3.8.0 https://github.com/dcastil/tailwind-merge`.
2. Regenerate the config and test data:

   ```sh
   node tools/port-default-config/port.mjs <upstream>/packages/tailwind-merge/src/lib/default-config.ts src/Tailored/DefaultConfig.cs 3.8.0
   node tools/port-tests/extract.mjs <upstream>/packages/tailwind-merge/tests tests/Tailored.Tests/Data/upstream-cases.json
   ```

3. Read the upstream changelog. Port any change to the merge algorithm, parser or validators by
   hand, and port the tests the extractor reports as skipped into `ManualPortTests.cs`.
4. Update the upstream version in `README.md`, `THIRD-PARTY-NOTICES.md`, the package
   `Description` and `CHANGELOG.md`. An upstream sync is a minor release.

## Releasing

Versions come from git tags through [MinVer](https://github.com/adamralph/minver); there is no
version number in the project files. Publishing runs through the Release workflow on any `v*`
tag pushed to GitHub — no local `dotnet nuget push` needed.

One-time setup, in order:

1. Reserve the package IDs `Tailored`, `Tailored.DependencyInjection` and `Tailored.Analyzers`
   on nuget.org (first owner wins).
2. On each package ID: API Keys → owner → **GitHub OIDC**, bound to `Maikoru/Tailored` and the
   `release.yml` workflow. This is the only credential relationship NuGet needs.
3. In this repo: Settings → Environments → create `release`, add required reviewers so a tag
   alone cannot publish; set the repository variable `NUGET_ACCOUNT` to the NuGet.org owner.

Releases run through `./release.ps1` (OneFlow): `main` is the only permanent branch; cutting a
release creates a short-lived `release/<version>` branch, and every release is a tag.

```sh
./release.ps1 -DryRun          # preview target version, branch and changelog diff
./release.ps1                  # start + finish from main
./release.ps1 -PrepareOnly     # create release/X.Y.Z and commit the changelog, then stop
./release.ps1 -Version 1.2.0   # explicit version when starting
./release.ps1 -Preview 1       # release/X.Y.Z-preview.1, tag vX.Y.Z-preview.1
```

From clean `main` (synced with `origin/main`, non-empty `[Unreleased]` - or a previous preview
section to carry forward), the driver cuts `release/X.Y.Z`, commits the changelog move as
`chore(release): X.Y.Z`, runs the gates (`./verify.ps1 -Full`; a repo heavy tier in `verify.full.ps1` joins when present), tags the
release-branch tip, merges the branch into `main` with `--no-ff`, pushes tag and branch
atomically, and deletes the release branch. For QA before the tag: `-PrepareOnly`, work on the
branch, then `./release.ps1` on it finishes. Pushing a `release/**` or `hotfix/**` branch runs
the full CI tier there too.

### Hotfixes

```sh
git switch -c hotfix/1.0.1 v1.0.0    # branch from the released tag
# fix + test commits on hotfix/1.0.1, changelog entry as usual
./release.ps1                        # on the branch: verify, tag v1.0.1, merge into main
./release.ps1 -Into release/1.1.0    # merge into an active release branch instead;
                                     # the next release carries the fix to main
```

The workflow builds, tests, packs, publishes the three packages plus symbol packages to NuGet,
and creates a GitHub release carrying the `.nupkg`/`.snupkg` files as assets. Untagged commits
build as prereleases (e.g. `0.0.0-alpha.0.N`) and never publish; the `<Version>` scan in
`release.ps1` and the preset drift gate keep versions tag-driven only.

### Writing the release notes

The GitHub release body is assembled automatically as: **your CHANGELOG section for the version**
(verbatim markdown — feel free to include migration tables and code samples, the `## [x.y.z]`
section is the announcement draft), plus generated **What's Changed** (commit list since the
previous tag), **Full Changelog** link and **Contributors**. So before running `release.ps1`,
flesh out `[Unreleased]` the way you want the release to read; a terse bullet list yields terse
notes. For breaking releases, the convention is to start the section with why it is breaking and
how to migrate — the changelog's `Changed`/`Added` headings carry the rest.

## Pull requests

- One change per pull request, with tests.
- Run `./verify.ps1` before review. A pull request triggers the light CI tier — format check,
  Release build, tests — which `./verify.ps1` reproduces, plus the preset drift gate and the
  CodeQL scan; no heavier build or test tier runs before merge.
- The full tier (the same build and tests plus pack and a reviewable artifact drop) runs on
  `main`, `release/**` and `hotfix/**` pushes and `v*` tags; compute belongs after merge, not
  before review. Pushes to feature branches trigger no CI.
- Describe what changed and why in the pull request description.

By contributing you agree that your contribution is licensed under the MIT license in `LICENSE`.
