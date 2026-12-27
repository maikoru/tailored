# Tailored

<p align="center"><img src="assets/logo.svg" width="88" height="88" alt="Tailored logo"></p>

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10%20%7C%2011-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![CI](https://github.com/Maikoru/Tailored/actions/workflows/ci-light.yml/badge.svg)](https://github.com/Maikoru/Tailored/actions/workflows/ci-light.yml)
[![Security](https://github.com/Maikoru/Tailored/actions/workflows/codeql.yml/badge.svg)](https://github.com/Maikoru/Tailored/actions/workflows/codeql.yml)

Build Tailwind CSS `class` and `style` attributes in C# and let consumers override a component's
classes without style conflicts. For Blazor, Razor and any .NET code that builds class strings.

```csharp
using Tailored;

new ClassBuilder("rounded px-4 py-2 bg-blue-600")
    .AddOverride("px-0 bg-red-600")
    .Build();
// → "rounded py-2 px-0 bg-red-600"
```

Conflict resolution uses the engine and default configuration of
[tailwind-merge](https://github.com/dcastil/tailwind-merge) **3.7.1** (Tailwind CSS v4), ported to
C# and verified against upstream's own test suite. The API is not a port: instead of upstream's
`twMerge(...)`/`twJoin(...)` functions, it offers builders that fit C# components. See
[Relation to tailwind-merge](#relation-to-tailwind-merge).

Three packages: `Tailored` (dependency-free core), `Tailored.DependencyInjection` (`AddTailored`)
and `Tailored.Analyzers` (compile-time warnings about ambiguous class strings).

## Supported versions

| Tailored | tailwind-merge | Tailwind CSS | .NET |
|---|---|---|---|
| current (pre-1.0) | 3.7.1 | v4 | net10.0, net11.0 |

Tailwind CSS v3 is not supported: its config lives on upstream's older tailwind-merge line.
The tracked upstream version is named in `CHANGELOG.md` per release.

## Documentation

- [What is it for](docs/what-is-it-for.md) — the component override problem, solved
- [Features](docs/features.md) — merging rules with examples
- [Configuration](docs/configuration.md) — extension model, themes, prefix, DI
- [API reference](docs/api-reference.md) — every public type and member
- [Limitations](docs/limitations.md) — behavior inherited from tailwind-merge
- [Component libraries](docs/component-library.md) — registering a utility family and testing it

## ClassBuilder

A component has its own classes and accepts the consumer's through a `Class` parameter.
`ClassBuilder` keeps them in two layers:

- `AddClass` adds the component's own classes. They are joined as written and never merged
  against each other, so adding them costs nothing; `MergeBaseClasses()` opts them in.
- `AddOverride` adds the consumer's classes. At `Build()`, an override removes the component
  classes it conflicts with (`px-0` removes `px-4`, `p-0` removes `px-4 py-2`), so the consumer
  wins regardless of stylesheet order. A later override beats an earlier one.
- `Build()` drops exact duplicate classes (first occurrence wins; duplicates are no-ops in CSS)
  and returns `null` when there are no classes, so Blazor leaves the attribute out.

```razor
<button class="@Classes" style="@Styles">@ChildContent</button>

@code {
    [Parameter] public bool Primary { get; set; }
    [Parameter] public bool Disabled { get; set; }
    [Parameter] public string? Class { get; set; }
    [Parameter] public string? Style { get; set; }
    [Parameter] public string? Width { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => new ClassBuilder("rounded px-4 py-2")
        .AddClass("bg-blue-600 text-white", Primary)
        .AddClass("opacity-50 pointer-events-none", () => Disabled)
        .AddOverride(Class)
        .Build();

    private string? Styles => new StyleBuilder()
        .AddStyle("width", Width)
        .AddStyle(Style)
        .Build();
}
```

`<MyButton Primary Class="px-0 bg-red-600" />` renders
`class="rounded py-2 text-white px-0 bg-red-600"`.

## StyleBuilder

Builds an inline `style` attribute. By default it does not merge: declarations are appended in
order and the browser applies the last one for a repeated property. Null or whitespace values are
skipped, so optional parameters need no `if`. `DedupByProperty()` opts into deterministic output:
each property is emitted once, at the position of its last declaration, with shorthand/longhand
pairs (`margin` vs `margin-left`) untouched by the collapse.

```csharp
new StyleBuilder()
    .AddStyle("--card-gap", Gap)               // skipped when Gap is null
    .AddStyle("display", "none", Hidden)       // conditional
    .AddComputedStyle("height", () => Measure(), Tall) // computed only when Tall
    .AddStyle("width", "10rem")
    .AddStyle("max-height", "50vh")
    .AddStyle(Style)                           // raw declarations from the consumer
    .DedupByProperty()                         // deterministic single-declaration output
    .Build();
```

## Configuration

The merger is `Tailor`. Instances are thread-safe: build one per configuration, keep it static or
in DI, and pass it to `ClassBuilder`. Tailwind prefix, theme keys and custom utilities decide which
classes conflict:

```csharp
public static class Tw
{
    public static readonly Tailor Merger = Tailor.Extend(e =>
    {
        e.Prefix = "tw";                                  // classes look like tw:px-4
        e.Extend.Theme[ThemeKeys.Text] = ["body", "headline"]; // your --text-* theme keys
        e.Extend.ClassGroups["glow"] =                    // a custom utility
            [new ClassObject { ["glow"] = ["none", Validators.IsNumber] }];
        e.Extend.ConflictingClassGroups["glow"] = ["shadow"];
        e.Override.ClassGroups["shadow"] = ["shadow-soft", "shadow-hard"];
    });
}

new ClassBuilder(Tw.Merger, "tw:text-body tw:px-4").AddOverride("tw:text-headline").Build();
// → "tw:px-4 tw:text-headline"
```

In Blazor, the `Tailored.DependencyInjection` package registers one in `Program.cs`:

```csharp
builder.Services.AddTailored(e => e.Prefix = "tw");
```

```razor
@inject Tailor Merger

@code {
    private string? Classes => new ClassBuilder(Merger, "rounded px-4").AddOverride(Class).Build();
}
```

Without a merger, `ClassBuilder` uses `Tailor.Default`.

### With or without a Tailwind prefix

Both worlds work, and mixing them is the one thing that cannot work — by design. Without a
configured prefix, everything competes: the whole engine, exactly upstream's semantics. With
`Prefix = "tw"`, classes that start with `tw:` are parsed (prefix stripped) and merged normally —
variants, important in both syntaxes (`tw:p-1!` and `tw:!p-1` are the same conflict key),
arbitrary values, postfixes, shorthand conflicts. Everything unprefixed is external CSS: kept
verbatim, never merged, never a conflict.

The consequence to internalize: an unprefixed consumer override cannot override a prefixed
component class — `AddOverride("px-0")` against a base of `tw:px-4` keeps both and lets the
stylesheet decide. Consumers use the prefix to override, or the component skips the prefix
entirely.

### Class groups, theme scales and validators

A class group is a `List<ClassDefinition>`; strings and `ClassValidator` delegates convert
implicitly, so `["auto", Validators.IsNumber]` works, and a plain lambda goes to
`ClassDefinition.FromFunc(v => ...)`. `ClassDefinition.FromTheme(ThemeKeys.Spacing)` references a
theme scale (`ThemeKeys` names the default config's themes without typo risk);
`new ClassObject { ["px"] = [...] }` nests class parts. `Validators` mirror JavaScript semantics
for upstream fidelity; `Validators.IsStrictNumber` is the .NET-strict alternative for your own
groups.

### Strict themes: import your @theme

The default config classifies utilities permissively — `text-1000xl` reads as a font size because
it *looks* like one. `ThemeImport` narrows each namespace your CSS actually defines to its real
keys:

```csharp
Tailor.Extend(e => ThemeImport.ApplyTo(e, File.ReadAllText("app.css")));
// @theme namespaces become literal keys; unimported ones and dynamic spacing stay permissive.
```

## Tailored.Analyzers

A build-time Roslyn package that turns the engine's two silent guess-cases into editor warnings —
unlabeled family-looking `font-[...]`/`font-(...)` values, which Tailwind and Tailwind-merge both
read as font weights (`TLD0001`), and unlabeled multi-segment `bg-[a_b]` values, which are
position-or-size (`TLD0002`):

```xml
<PackageReference Include="Tailored.Analyzers" PrivateAssets="all" />
```

## Merging class lists directly

`Tailor` also merges whole class lists, for code that does not use a builder:

```csharp
// tailwind-merge semantics: every class competes, later wins.
Tailor.Default.Merge("px-2 py-1 bg-red hover:bg-dark-red", "p-3 bg-[#B91C1C]");
// → "hover:bg-dark-red p-3 bg-[#B91C1C]"

// ClassBuilder's semantics: base classes kept as written, overrides applied over them.
Tailor.Default.MergeOver("p-1 p-2 m-1", "m-4");
// → "p-1 p-2 m-4"   (Merge would give "p-2 m-4")
```

It handles everything tailwind-merge does: variants and their order (`hover:focus:p-1` vs
`focus:hover:p-2`), important modifiers (`p-1!`, legacy `!p-1`), arbitrary values and variables
(`p-[3px]`, `p-(--gap)`), arbitrary properties (`[mask-type:luminance]`), arbitrary variants
(`[&>*]:p-1`), postfix modifiers (`bg-black/50`, `text-lg/7`), negative values (`-m-2`), shorthand
conflicts (`p-3` removes `px-2`), the Tailwind prefix (`tw:`) and theme-aware scales.

## Limitations

Fidelity to tailwind-merge brings a handful of behaviors worth knowing: look-alike classes merge
unless you import your `@theme`, ambiguous arbitrary values need labels (the analyzers package
says so at compile time), external classes are never deduplicated *by the merger* although the
builder collapses them, and a prefix splits the world in two. All of them, with what resolves
each: [docs/limitations.md](docs/limitations.md).

Building a component library on top? [docs/component-library.md](docs/component-library.md)
registers a spacing family into the padding group and pins every eviction example with a test.

## Relation to tailwind-merge

**Ported, and kept in sync with upstream:**

- The conflict engine: class-name parsing, class-group lookup, modifier sorting, conflict
  resolution and a thread-safe result cache (Blazor Server shares one merger across circuits).
- The default configuration. `DefaultConfig.cs` is generated from upstream's `default-config.ts`
  by [`tools/port-default-config/port.mjs`](tools/port-default-config/port.mjs), a translator that
  reads the TypeScript as text, so an upstream release is a re-run, not a hand edit.
- The configuration model: `Tailor.Extend` (`extendTailwindMerge`), `new Tailor(...)`
  (`createTailwindMerge`), `TailoredConfig.GetDefault()`, `Validators`,
  `ClassDefinition.FromTheme` and `ExperimentalParseClassName`.
- Behavior, checked by every literal `expect(twMerge(…)).toBe(…)` assertion of upstream's test
  suite (479 cases at 3.7.1) plus hand ports of the looped, extension, theme, prefix, parser-hook
  and lazy-initialization tests. Validators reproduce JavaScript semantics where .NET differs:
  `IsNumber` follows `Number()` (`0x10`, `1e3`, `Infinity` yes; `NaN`, non-ASCII digits no) and
  regexes use ASCII classes.

**Not ported:**

- `twMerge(...)` taking nested arrays and falsy values, and `twJoin(...)`. These suit
  JavaScript's conditional class expressions; in C#, `ClassBuilder` does that job.
  `Tailor.Merge` takes plain strings.

**Added here:**

- `ClassBuilder` (two layers, `MergeBaseClasses`, duplicate collapsing), `StyleBuilder` and
  `Tailor.MergeOver`.
- Diagnostics: `Tailor.Explain`/`ExplainOver` (which class evicted which, in which group) and
  `Tailor.Check` (advisory findings for silently broken family registrations).
- `ThemeImport`, `ThemeKeys`, `Validators.IsStrictNumber`.
- `Tailored.DependencyInjection` and `Tailored.Analyzers`.

## Installation

Not published yet. The first release ships `Tailored`, `Tailored.DependencyInjection` and
`Tailored.Analyzers` to NuGet; until then, build from source - the core package has no
dependencies.

**Vending the build locally works, but pin your own versions while the repo has no tags.**
Untagged packs all get MinVer's fixed `0.0.0-alpha.0` identity, and NuGet caches by id+version -
two different builds under that one identity poison the cache with whichever landed first.
For a reproducible local feed use an explicit version:

```sh
dotnet pack -c Release -p:MinVerVersion=0.9.0-local.1 -o ../localfeed
# consumers: dotnet nuget add source ../localfeed --name tailored-local
```

Once the repository carries tags, previews follow the normal train:
`./release.ps1 -Preview 1` cuts `release/1.0.0-preview.1`, tags `v1.0.0-preview.1` and merges the branch back; the tag-only release workflow packs and
publishes it to NuGet behind the `release` environment approval, and every preview is a distinct,
immutable version by construction. `0.0.0-alpha.0.N` builds never publish - untagged commits only
produce workflow artifacts.

## Build and test

Targets `net10.0` and `net11.0` (`TargetNetVersions` in `Directory.Build.props`; package versions
in `Directory.Packages.props`); building needs the .NET 11 SDK. Debug builds target `net10.0`
only, Release and CI both. Versions come from git tags via
[MinVer](https://github.com/adamralph/minver). Tests use [TUnit](https://tunit.dev) on
Microsoft.Testing.Platform - 638 cases per target framework, including the 479 extracted upstream
assertions. Formatting is owned by [CSharpier](https://csharpier.com); Release and CI builds
check it.

```sh
dotnet tool restore && dotnet csharpier format .  # after cloning, and before pushing
dotnet build                                      # debug: net10.0 only, checks skipped
dotnet test  --project tests/Tailored.Tests       # after a Release build: per TFM
dotnet run -c Release --project benchmarks/Tailored.Benchmarks
```

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md), including how to sync with a new upstream release.
Report security issues as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE). The conflict engine and default configuration are derived from tailwind-merge
(MIT, © 2021 Dany Castillo); see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
