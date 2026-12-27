# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow
[Semantic Versioning](https://semver.org/). Versions come from git tags (MinVer).

The conflict engine and default configuration track [tailwind-merge](https://github.com/dcastil/tailwind-merge);
each release names the upstream version it is based on. Syncing to a new upstream release is a minor
version, or a major one if upstream's merge results change in a breaking way.

## [Unreleased]

## [1.0.0] - 2026-12-27

Engine: tailwind-merge 3.7.1.

### Added

- `Tailor`: the thread-safe merger — `Tailor.Default`, `Tailor.Extend(...)`, `new Tailor(config)`,
  `Merge(...)` (tailwind-merge semantics) and `MergeOver(base, overrides)` (two-layer semantics).
- `ClassBuilder`: fluent `class` attribute builder with a base layer (`AddClass`, kept as written;
  `MergeBaseClasses()` merges it against itself on demand) and an override layer (`AddOverride`,
  merged over the base at `Build()`). `Build()` collapses exact duplicate classes and returns
  `null` when empty, so Blazor omits the attribute.
- `StyleBuilder`: fluent inline `style` builder with conditional values, `AddComputedStyle`
  lazy values and opt-in `DedupByProperty()` for deterministic attribute text.
- Diagnostics: `Tailor.Explain` / `Tailor.ExplainOver` return the exact merge result plus one
  decision per input class (which later class evicted it, in which group); `Tailor.Check`
  probes intended vocabulary and reports advisory findings for silently broken registrations
  (unregistered variant of a literal family; class that only the default config resolves).
  Diagnostic paths share the merge walk but are deliberately never cached.
- Configuration ported from tailwind-merge: `TailoredConfig.GetDefault()`, `ConfigExtension` with
  `Override`/`Extend`, `Validators`, `ClassDefinition` (literal, validator, `FromTheme`,
  `ClassObject`), Tailwind prefix support and `ExperimentalParseClassName`.
- `ThemeKeys`: constants for the default theme namespaces, for typo-safe `FromTheme` and config use.
- `Validators.IsStrictNumber`: invariant, finite .NET number check for hand-written class groups,
  alongside the JavaScript-faithful `IsNumber`.
- `ThemeImport.ApplyTo(extension, css)`: narrows permissive default scales to the keys a real
  `@theme` block defines, per namespace; unimported namespaces and dynamic spacing stay permissive.
- `Tailored.DependencyInjection`: `services.AddTailored(...)` registers a configured `Tailor`
  as a DI singleton (default, `Action<ConfigExtension>` and factory overloads).
- `Tailored.Analyzers`: Roslyn analyzers flagging ambiguous arbitrary values in class-string
  literals — `TLD0001` unlabeled family-looking `font-[...]`/`font-(...)`, `TLD0002` unlabeled
  multi-segment `bg-[a_b]`.
- Tests for every literal upstream assertion (479 cases at 3.7.1) plus hand ports of the looped
  quoted-delimiter, mask-position, color-function, prefix, theme, extension, parser-hook and
  lazy-initialization tests; prefix-mode behavior matrix, in-memory analyzer tests, fuzz
  idempotence and stability properties, thread-safety, DI integration.
- `docs/limitations.md`: every fidelity behavior and what resolves it.
- Targets `net10.0` and `net11.0`; AOT-compatible, dependency-free core.
- CI (build, test, pack), CodeQL, tag-triggered release workflow; CSharpier formatting gate and
  analyzer stack (NetAnalyzers, SonarAnalyzer, Meziantou, Roslynator, AsyncFixer) triaged in
  `.editorconfig`.
