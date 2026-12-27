# Features

The merge engine follows [tailwind-merge](https://github.com/dcastil/tailwind-merge) 3.7.1
(Tailwind CSS v4) semantics exactly. The rules below are the parts you interact with; every
example is covered by the test suite.

## Merging class lists

`Tailor.Merge` resolves conflicts across class lists; later classes win.

```csharp
Tailor.Default.Merge("px-2 py-1 bg-red hover:bg-dark-red", "p-3 bg-[#B91C1C]")
// → "hover:bg-dark-red p-3 bg-[#B91C1C]"
```

`params ReadOnlySpan<string?>` accepts several lists; null and empty entries are skipped:

```csharp
Tailor.Default.Merge("some-class", "another-class yet-another-class", null, "so-many-classes")
// → "some-class another-class yet-another-class so-many-classes"
```

For component composition, `MergeOver` and `ClassBuilder` keep two layers instead — base classes
are not merged against each other, overrides remove what they conflict with:

```csharp
Tailor.Default.MergeOver("p-1 p-2 m-1", "m-4")
// → "p-1 p-2 m-4"     (Merge would return "p-2 m-4")

new ClassBuilder("rounded px-4 py-2")
    .AddClass("bg-blue-600", Primary)
    .AddOverride("px-0")
    .Build()
// → "rounded py-2 bg-blue-600 px-0"
```

## What merges

- **Last conflicting class wins** — `p-5 p-2 p-4` → `p-4`.
- **Refinements are kept** — `p-3 px-5` → `p-3 px-5`; `inset-x-4 right-4` → both kept. A more
  specific utility does not evict a shorthand it refines.
- **Non-trivial conflicts** — `inset-x-px -inset-1` → `-inset-1`; `bottom-auto inset-y-6` →
  `inset-y-6`; `inline block` → `block`; `hover:p-2 hover:p-4` → `hover:p-4`.
- **Modifiers and stacked modifiers** — `hover:focus:p-2 focus:hover:p-4` →
  `focus:hover:p-4`. Standard modifier order is normalized; order-sensitive modifiers
  (`*`, pseudo-elements) are kept in place.
- **Prefixes** — with `Prefix = "tw"`, `tw:px-2 tw:p-4` merges; unprefixed classes are external
  CSS and always kept.
- **Arbitrary values and variables** — `bg-black bg-(--my-color)` → `bg-(--my-color)`;
  `bg-[color:var(--x)]` is understood by its label.
- **Arbitrary properties** — `[mask-type:luminance] [mask-type:alpha]` → `[mask-type:alpha]`.
  Conflicts between an arbitrary property and its matching Tailwind class are not resolved
  (inherited limitation: `[padding:1rem] p-8` keeps both).
- **Arbitrary variants** — `[&:nth-child(3)]:py-0 [&:nth-child(3)]:py-4` → `[&:nth-child(3)]:py-4`.
  Conflicts between an arbitrary variant and an equivalent predefined modifier are not resolved.
- **Important modifier** — `p-3! p-4! p-5` → `p-4! p-5`; legacy `!p-3` and `p-3!` are the same
  conflict key.
- **Postfix modifiers** — `text-sm leading-6 text-lg/7` → `text-lg/7`.
- **Non-Tailwind classes are preserved** — `p-5 p-2 my-non-tailwind-class p-4` →
  `my-non-tailwind-class p-4`.
- **Negative values** — `-m-2` participates in the margin group as expected.
- **Custom colors out of the box** — `text-red text-secret-sauce` → `text-secret-sauce` (upstream
  recognizes color-like suffixes that cannot be other text utilities).

## Composition helpers

- `ClassBuilder` — `AddClass` (base layer, kept as written, exact duplicates collapsed at
  `Build()`), `AddOverride` (merged over the base; later override wins), `MergeBaseClasses()` to
  merge base classes against themselves on demand. Optional `bool` or `Func<bool>` conditions on
  both layers. `Build()` returns `null` when empty so Blazor omits the attribute.
- `StyleBuilder` — appends inline declarations in order (`AddStyle`), with null/whitespace skipped,
  conditional overloads, `AddComputedStyle` for lazy values, and `DedupByProperty()` for
  deterministic single-declaration output. `Build()` returns `null` when empty.
- `ThemeImport.ApplyTo` — read a Tailwind `@theme` block from CSS and replace permissive default
  scales with the real keys.

## Diagnostics

- `Explain(classList)` / `ExplainOver(base, overrides)` — the same result as `Merge`/`MergeOver`,
  plus one `MergeDecision` per input class (`ClassName`, `ClassGroupId`, `Kept`, `EvictedBy`).
  Never cached; meant for tests and debugging.
- `Check(samples)` — probes intended class strings against the configured merger and returns
  `CheckFinding`s for likely registration mistakes (an unregistered variant of a literal family,
  or a class the default config resolves but this one does not). Advisory; abstains where
  variants are validator-driven.

## Performance

- Results are cached; default `TailoredConfig.CacheSize` is 500 entries. `0` disables caching.
- `Tailor` instances are thread-safe (two-generation cache), safe to share as a static or
  singleton across Blazor circuits.
- Config is built lazily on the first merge.
- `Explain`/`ExplainOver` deliberately bypass the caches so the decision trace can name winners.
