# Limitations

What Tailored inherits from tailwind-merge, plus the places where its two-layer model adds its own
rules. Each one names what resolves it — often something already in the box: the builder layer,
`ThemeImport`, `IsStrictNumber`, or the `Tailored.Analyzers` package. What remains is fundamental
to how Tailwind itself works, not an artifact of this port.

## Classes that only look like Tailwind classes still merge

tailwind-merge recognizes utilities by pattern, not by your Tailwind build output. `text-1000xl`
does not exist in a default Tailwind CSS v4 config, but it matches the font-size T-shirt pattern,
so it removes an earlier `text-lg`.

**Resolvable per namespace: `ThemeImport.ApplyTo`.** It reads your `@theme` block and replaces
each defined namespace's permissive scale with the real keys:

```csharp
var tailor = Tailor.Extend(e => ThemeImport.ApplyTo(e, File.ReadAllText("app.css")));
tailor.Merge("text-hero text-1000xl"); // → both kept: your theme says "hero" is the only text key
```

Namespaces your CSS doesn't define keep the permissive default — that is correct: Tailwind's own
built-ins (spacing numbers, t-shirt sizes) are pattern-defined too. Fundamentally, an engine that
cannot see your compiled CSS can only guess; this shrinks the guessing to what you truly use.

## Arbitrary `font-family` values need the `family-name:` label

Both font weight and font family use the `font-*` prefix. Without a label the engine cannot know
which one an arbitrary value sets, so, like Tailwind itself, it defaults to weight:

```csharp
Tailor.Default.Merge("font-(--my-family) font-(--my-weight)");
// → "font-(--my-weight)" — the family class is treated as a weight and removed!
Tailor.Default.Merge("font-(family-name:--my-family) font-(--my-weight)");
// → both kept.
```

**Detectable, not resolvable:** the ambiguity exists in CSS itself — even a human cannot know what
`--my-family` sets. `Tailored.Analyzers` turns it into a compile-time warning instead of a runtime
mystery (see below). Label families with `family-name:`; weights need no label.

## Arbitrary `background-position` / `background-size` values need labels

The same ambiguity exists for `bg-[30%_30%]`: position or size? Label positions with `position:`
and sizes with `length:`, `size:` or `percentage:` (`bg-[position:30%_30%]`).
Again: flagged at compile time by `Tailored.Analyzers` (`TLD0002`).

## External classes are never merged — but the builder deduplicates

The engine never touches classes it does not recognize (`card`, component classes, unprefixed
classes under a prefix config), not even against an identical copy of themselves:

```csharp
Tailor.Default.Merge("card card"); // → "card card" (upstream parity, tested)
```

**Resolved in `ClassBuilder`:** `Build()` removes exact duplicates, keeping the first occurrence.
Two equal classes are a no-op in CSS, so rendering never changes — repeated override applications
do not accumulate copies:

```csharp
new ClassBuilder("card").AddOverride("card p-0").Build(); // → "card p-0"
```

## Base classes are not merged against each other — by default

`ClassBuilder.AddClass` keeps the base layer as written: a component adding `p-1` and later `p-2`
itself renders both, and CSS order decides. That is what makes base classes cost nothing.

**Resolved on demand: `MergeBaseClasses()`** opts the base layer into merging as well (one cached
pass):

```csharp
new ClassBuilder("p-1 p-2").MergeBaseClasses().Build(); // → "p-2"
```

## JavaScript-semantics validators

`Validators.IsNumber` and friends reproduce JavaScript `Number()`, which is more permissive than
`double.TryParse`: `0x10`, `1e3` and `Infinity` are numbers, non-ASCII digits are not. The generated
regexes use ASCII character classes for the same reason.

**The alternative exists: `Validators.IsStrictNumber`** for hand-written class groups whose values
come from C# rather than a browser. The upstream-mirroring validators stay as they are — they are
the fidelity contract, not a surprise worth breaking.

A pathological value that hits a regex timeout counts as a non-match, so `Merge` never throws.

## A prefix splits the world in two — consumers must use it

With `Prefix = "tw"` configured, classes that start with `tw:` compete with each other exactly
like unprefixed classes do without the config. Classes that do not start with `tw:` are external:
kept verbatim, never merged against anything, not even against their own `tw:` counterparts.

The sharp edge: an unprefixed consumer override silently loses its power over a prefixed base.

```csharp
var merger = Tailor.Extend(e => e.Prefix = "tw");
new ClassBuilder(merger, "tw:px-4").AddOverride("px-0").Build();
// → "tw:px-4 px-0" — both survive; the stylesheet decides, and tw:px-4 is not "removed".
```

Correct behavior, upstream semantics, and a documentation duty: your consumers must write
overrides with the same prefix as the component classes, or the component should skip the prefix
altogether. Also note `!tw:p-1` is external (the prefix comes first: `tw:!p-1` or `tw:p-1!`), so
legacy-important-before-prefix never overrides anything.

## Tailored.Analyzers

For code, not classes: a Roslyn analyzer package that watches class strings passed to
`ClassBuilder`, `Tailor.Merge`/`MergeOver` and `AddClass`/`AddOverride`:

- `TLD0001` — unlabeled `font-[...]`/`font-(...)` that looks like a family (heuristic: contains
  font/family/serif/sans/mono or a quoted string; numbers are legitimately weights and are not
  flagged).
- `TLD0002` — unlabeled multi-segment `bg-[a_b]`, ambiguous between position and size.

Reference it as a development dependency:

```xml
<PackageReference Include="Tailored.Analyzers" PrivateAssets="all" />
```

It is syntax-based (no symbol resolution), so it flags matching strings anywhere they are passed
to those API names. Interpolated strings are not analyzed — only constant parts.

---

[Back to README](../README.md)
