# API reference

Namespaces: `Tailored` (core), `Tailored.DependencyInjection` (DI extensions).
All public members carry XML docs in the package; this page is the map.

## `Tailor`

The thread-safe merger. Immutable once built; config is materialized lazily on the first merge.

### Construction

```csharp
public static Tailor Default { get; }                            // default config, shared
public Tailor(Func<TailoredConfig> createConfig,
              params Func<TailoredConfig, TailoredConfig>[] transforms)
public Tailor(TailoredConfig config)                             // not copied - do not mutate after
public static Tailor Extend(ConfigExtension extension,
                            params Func<TailoredConfig, TailoredConfig>[] transforms)
public static Tailor Extend(params Func<TailoredConfig, TailoredConfig>[] transforms)
public static Tailor Extend(Action<ConfigExtension> configure)
```

`Extend` merges the extension over the default config. `Extend(configure)` is the terse form for
inline `e => { e.Prefix = "tw"; }` configuration.

### Merging

```csharp
public string Merge(params ReadOnlySpan<string?> classLists)   // tailwind-merge semantics
public string MergeOver(string? baseClasses, string? overrides) // two-layer semantics
```

- `Merge` joins the class lists and resolves conflicts; later classes win. Null/empty lists are
  skipped. The merged result always has no null.
- `MergeOver` keeps `baseClasses` as written (base classes are never merged against each other or
  each other's conflicts), removes any base classes conflicting with `overrides`, and merges the
  overrides; a later override beats an earlier one.
- Both use the configured cache; `CacheSize = 0` disables caching.

### Diagnostics

```csharp
public MergeOutcome Explain(string classList)
public MergeOutcome ExplainOver(string baseList, string overrideList)
public CheckReport Check(params string[] samples)
```

- `Explain` / `ExplainOver` return `Result` identical to `Merge` / `MergeOver`, plus one
  `MergeDecision` per input class in input order. Base classes come first in `ExplainOver`.
  Diagnostic paths never use the caches (the owner of a conflict must be retained to name it).
- `Check` probes class strings meant to merge under this config and reports advisory
  `CheckFinding`s: (a) a registered literal family prefix with an unregistered suffix, (b) a class
  resolved by the default config but not by this one (likely a group replaced instead of extended).
  Validator/theme-driven families are skipped — the check cannot enumerate them. An empty report
  means `IsClean`.

### Diagnostic records

```csharp
public sealed record MergeDecision(string ClassName, string? ClassGroupId,
                                   bool Kept, string? EvictedBy);
public sealed record MergeOutcome(string Result, IReadOnlyList<MergeDecision> Decisions);
public sealed record CheckFinding(string ClassName, string Reason);
public sealed record CheckReport(IReadOnlyList<CheckFinding> Findings) { bool IsClean { get; } }
```

`ClassGroupId` is `null` for external/unrecognized classes (always kept); `EvictedBy` is the later
class that won the group, or `null` when kept.

## `ClassBuilder`

Two-layer `class` attribute builder.

```csharp
public ClassBuilder()                                  // uses Tailor.Default
public ClassBuilder(string? value)                     // base classes, via Tailor.Default
public ClassBuilder(Tailor merger, string? value)      // base classes
public ClassBuilder AddClass(string? value)
public ClassBuilder AddClass(string? value, bool when)
public ClassBuilder AddClass(string? value, Func<bool> when)
public ClassBuilder AddOverride(string? value)
public ClassBuilder AddOverride(string? value, bool when)
public ClassBuilder AddOverride(string? value, Func<bool> when)
public ClassBuilder MergeBaseClasses()                 // opt base classes into merging themselves
public string? Build()                                 // null when empty
public override string ToString()                      // "" when empty
```

Base classes (`AddClass`) are kept as written; exact duplicate classes collapse at `Build()`
(first occurrence wins). Overrides (`AddOverride`) merge over the base at `Build()`. Conditions
skip the add without evaluating the value; `Func<bool>` is evaluated once.

## `StyleBuilder`

Inline `style` attribute builder. Declarations are appended in order; by default repeated
properties are emitted (the browser applies the last). Null/whitespace values are skipped.

```csharp
public StyleBuilder()
public StyleBuilder(string? style)
public StyleBuilder AddStyle(string? style)                          // raw declarations
public StyleBuilder AddStyle(string? style, bool when)
public StyleBuilder AddStyle(string? style, Func<bool> when)
public StyleBuilder AddStyle(string property, string? value)        // property: value
public StyleBuilder AddStyle(string property, string? value, bool when)
public StyleBuilder AddStyle(string property, string? value, Func<bool> when)
public StyleBuilder AddComputedStyle(string property, Func<string?> value, bool when = true)
public StyleBuilder AddComputedStyle(string property, Func<string?> value, Func<bool> when)
public StyleBuilder DedupByProperty()
public string? Build()
public override string ToString()
```

`AddComputedStyle` computes the value lazily — a false `when` never calls the delegate.
`AddStyle(string, null)` has a documented two-way literal ambiguity with
`AddStyle(string?, Func<bool>)`; cast `(string?)null` or use a typed variable.

`DedupByProperty()` opts into deterministic output: one declaration per property at the position
of its last occurrence. Keys follow CSS identity: custom properties (`--*`) are case-sensitive,
other names ASCII-case-insensitive; shorthand/longhand pairs (`margin` vs `margin-left`) are
distinct keys. Escaped quotes and quoted/parenthesized semicolons are handled; malformed CSS
reduces dedup effectiveness but never drops declarations. `Build()` returns `null` when empty
(including after dedup).

## Configuration types

### `TailoredConfig`

Mutable config model (built lazily by `Tailor`).

```csharp
public int CacheSize { get; set; } = 500
public string? Prefix { get; set; }
public Func<ExperimentalParseClassNameParam, ParsedClassName>? ExperimentalParseClassName { get; set; }
public OrderedDictionary<string, List<ClassDefinition>> Theme { get; }
public OrderedDictionary<string, List<ClassDefinition>> ClassGroups { get; }
public OrderedDictionary<string, List<string>> ConflictingClassGroups { get; }
public OrderedDictionary<string, List<string>> ConflictingClassGroupModifiers { get; }
public List<string> PostfixLookupClassGroups { get; set; }
public List<string> OrderSensitiveModifiers { get; set; }
public static TailoredConfig GetDefault()
public TailoredConfig Merge(ConfigExtension extension)
```

### `ConfigExtension`

```csharp
public int? CacheSize { get; set; }
public string? Prefix { get; set; }
public Func<ExperimentalParseClassNameParam, ParsedClassName>? ExperimentalParseClassName { get; set; }
public ConfigGroups Override { get; }    // applied first, replacing default entries
public ConfigGroups Extend { get; }      // applied after, appending to defaults
```

### `ConfigGroups`

`Theme`, `ClassGroups`, `ConflictingClassGroups`, `ConflictingClassGroupModifiers`,
`PostfixLookupClassGroups`, `OrderSensitiveModifiers`.

### `ClassDefinition`

Abstract base for class entries; implicit conversions from `string` and `ClassValidator`.

```csharp
public delegate bool ClassValidator(string value);
public abstract class ClassDefinition
public static ClassDefinition Literal(string value)
public static ClassDefinition Validator(ClassValidator validator)
public static ClassDefinition FromString(string value)
public static ClassDefinition FromClassValidator(ClassValidator validator)
public static ClassDefinition FromFunc(Func<string, bool> validator)
public static ThemeGetter FromTheme(string key)
```

Concrete types: `LiteralClassDefinition` (`Value`), `ValidatorClassDefinition` (`Validator`),
`ThemeGetter` (`Key`, `Resolve(theme)`), and `ClassObject` (implements
`IEnumerable<KeyValuePair<string, IReadOnlyList<ClassDefinition>>>` with indexer, `Count`, `Keys`,
`TryGetValue`, `Add`).

### `ThemeKeys`

Constants for the default theme scales: `Animate`, `Aspect`, `Blur`, `Breakpoint`, `Color`,
`Container`, `DropShadow`, `Ease`, `Font`, `FontWeight`, `InsetShadow`, `Leading`, `Perspective`,
`Radius`, `Shadow`, `Spacing`, `Text`, `TextShadow`, `Tracking`, and the theme keys used by the
default config.

### `ThemeImport`

```csharp
public static ConfigExtension ApplyTo(ConfigExtension extension, string tailwindCss)
```

Parses a Tailwind CSS `@theme` block and converts defined namespaces into literal keys.

### `Validators`

Static `ClassValidator` fields mirroring tailwind-merge's JavaScript validators:
`IsAny`, `IsFraction`, `IsNumber`, `IsInteger`, `IsPercent`, `IsTshirtSize`, `IsAnyNonArbitrary`,
`IsNamedContainerQuery`, `IsArbitraryValue`, `IsArbitraryVariable`, `IsArbitrarySize`,
`IsArbitraryLength`, `IsArbitraryMaskPosition`, `IsArbitraryNumber`, `IsArbitraryWeight`,
`IsArbitraryFamilyName`, `IsArbitraryPosition`, `IsArbitraryImage`, `IsArbitraryShadow`,
`IsArbitraryVariableLength`, `IsArbitraryVariableMaskPosition`, `IsArbitraryVariableFamilyName`,
`IsArbitraryVariablePosition`, `IsArbitraryVariableSize`, `IsArbitraryVariableImage`,
`IsArbitraryVariableShadow`, `IsArbitraryVariableWeight`, and the strict .NET extra
`IsStrictNumber`.

### Parser hook types

```csharp
public sealed record ParsedClassName(
    IReadOnlyList<string> Modifiers, bool HasImportantModifier, string BaseClassName,
    int? MaybePostfixModifierPosition, bool IsExternal = false)
public sealed record ExperimentalParseClassNameParam(string ClassName,
    Func<string, ParsedClassName> ParseClassName)
```

`ExperimentalParseClassName` is upstream's experimental hook; its shape may change in minor
versions as upstream's does.

## `Tailored.DependencyInjection`

```csharp
public static IServiceCollection AddTailored(this IServiceCollection services)
public static IServiceCollection AddTailored(this IServiceCollection services,
                                             Action<ConfigExtension> configure)
public static IServiceCollection AddTailored(this IServiceCollection services,
                                             Func<IServiceProvider, Tailor> createMerger)
```

Each registers one singleton `Tailor` via `TryAddSingleton`. The first uses `Tailor.Default`.

## `Tailored.Analyzers`

Roslyn analyzer package (netstandard2.0, syntax-only, no code fixes). Diagnostic IDs:

| ID | Meaning |
|---|---|
| `TLD0001` | Arbitrary `font-[...]`/`font-(...)` without a label that looks like a font family — Tailwind reads unlabeled values as weight; use `family-name:` |
| `TLD0002` | Arbitrary `bg-[a_b]` without a label for a multi-segment value — ambiguous between background position and size |

Reference with `PrivateAssets="all"`. See `README.md` for the one-line package reference.

## Other members

- `ClassBuilder` / `StyleBuilder` expose `Build()` as the nullable string and `ToString()` as the
  never-null variant for plain concatenation contexts.
- `Tailor` implements no interfaces; callers use it directly or via DI.
