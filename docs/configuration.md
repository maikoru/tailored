# Configuration

Default Tailwind utilities work out of the box via `Tailor.Default`. Everything else is decided by
the merger you configure. A merger is immutable once built (lazy, thread-safe) — build one per
configuration and reuse it.

## The options

Everything configurable lives on `ConfigExtension` (what you pass to `Tailor.Extend`) or on
`TailoredConfig` (when you build a config directly):

| Setting | Where | Meaning |
|---|---|---|
| `Prefix` | both | Tailwind prefix without colon, e.g. `"tw"` for `tw:px-4` |
| `CacheSize` | both | Merge-result cache entries; default 500, `0` disables |
| `Theme` | both | Theme scales referenced by `ClassDefinition.FromTheme(key)` |
| `ClassGroups` | both | Class-group id → list of class definitions |
| `ConflictingClassGroups` | both | Group id → group ids a class of this group overrides |
| `ConflictingClassGroupModifiers` | both | Conflicts that apply only with a postfix modifier |
| `PostfixLookupClassGroups` | both | Groups where `/` may be part of the value, e.g. `@container/name` |
| `OrderSensitiveModifiers` | both | Modifiers whose position matters (pseudo-elements, `*`) |
| `ExperimentalParseClassName` | both | Hook to replace the default class-name parser |

`Tailor.Extend(extension)` applies **override** entries first, then **extend** entries (upstream's
`mergeConfigs`). Most configuration goes in `Extend`, which appends to the defaults:

```csharp
public static class Tw
{
    public static readonly Tailor Merger = Tailor.Extend(e =>
    {
        e.Prefix = "tw";
        e.Extend.Theme[ThemeKeys.Text] = ["body", "headline"];
        e.Extend.ClassGroups["glow"] =
            [new ClassObject { ["glow"] = ["none", Validators.IsNumber] }];
        e.Extend.ConflictingClassGroups["glow"] = ["shadow"];
        e.Override.ClassGroups["shadow"] = ["shadow-soft", "shadow-hard"];
    });
}
```

`Override` replaces a default group wholesale; `Extend` adds to it. Use `Extend` for new families
(see the component-library guide), `Override` only when the default group itself is wrong for your
Tailwind config.

## Three ways to make a merger

```csharp
Tailor.Default                                      // shared default config
Tailor.Extend(e => { e.Prefix = "tw"; })            // default + extension
Tailor.Extend(config => { /* transform */ return config; })   // upstream-style transform
new Tailor(TailoredConfig.GetDefault().Merge(extension))     // pre-built config
new Tailor(() => TailoredConfig.GetDefault(), transforms)    // lazy factory
Tailor.Default                                      // ...
```

`Tailor.Extend` is lazy: the config is built on first merge. A `TailoredConfig` passed to
`new Tailor(config)` is not copied — do not mutate it after construction.

## Class groups, theme scales, validators

- `ClassGroups[id]` is a `List<ClassDefinition>`. Strings and `ClassValidator` delegates convert
  implicitly: `["auto", Validators.IsNumber]`.
- A lambda goes through `ClassDefinition.FromFunc(v => ...)`.
- `ClassDefinition.FromTheme(ThemeKeys.Spacing)` references a theme scale;
  `TailoredConfig.GetDefault()` seeds the standard theme keys. `ThemeKeys` names them without
  typo risk.
- `new ClassObject { ["px"] = [...] }` nests prefixes inside one class definition.
- `Validators` mirror JavaScript semantics for upstream fidelity. `Validators.IsStrictNumber` is a
  strict .NET alternative for your own groups.

### Strict themes: import your `@theme`

The default config classifies utilities permissively — `text-1000xl` reads as a font size because
it looks like one. `ThemeImport` narrows each namespace your CSS actually defines to the real keys:

```csharp
Tailor.Extend(e => ThemeImport.ApplyTo(e, File.ReadAllText("app.css")));
```

`@theme` namespaces become literal keys; namespaces not present in the CSS stay permissive, and
dynamic spacing continues to work.

## Prefix

With `Prefix = "tw"`, classes beginning with `tw:` are parsed and merged normally; everything
unprefixed is external CSS (kept verbatim, never merged). Mixing prefixed and unprefixed
components: an unprefixed override cannot override a prefixed base class — see
[the prefix limitation in the README](../README.md#with-or-without-a-tailwind-prefix).

## Using with DI

```csharp
// Program.cs
builder.Services.AddTailored(e => e.Prefix = "tw");
```

```razor
@inject Tailor Merger
@code { private string? Classes => new ClassBuilder(Merger, "tw:px-4").AddOverride(Class).Build(); }
```

`AddTailored()` registers `Tailor.Default`; `AddTailored(Action<ConfigExtension>)` registers a
merger from an extension; `AddTailored(Func<IServiceProvider, Tailor>)` lets a factory build it.
All register a singleton via `TryAddSingleton`.

For a static merger, hold one `Tailor` in a `static readonly` field (configuration stays out of a
container; libraries can stay dependency-free). Use DI when the merger must be replaceable in
tests or resolved alongside other services.

## Validate a configuration

`Check` looks for the two registration mistakes that otherwise fail silently:

```csharp
var report = Merger.Check("pad-sm", "p-4");
// pad-sm: family "pad" registers [xs, md, lg]; the suffix "sm" is not among them
```

Call it from a startup test and assert `report.IsClean`. It abstains where variants are
validator-driven (it cannot enumerate them), and its findings are advisory. For a full walk through
registering a family into an existing group, see
[component-library.md](component-library.md).

## Diagnostics for merge results

`Explain` and `ExplainOver` return the merge result plus one decision per input class:

```csharp
Merger.Explain("px-2 pad-md").Decisions
// [ { px-2, group px, Kept: false, EvictedBy: pad-md },
//   { pad-md, group p, Kept: true } ]
```

They never touch the merge caches. See [api reference](api-reference.md#diagnostics).
