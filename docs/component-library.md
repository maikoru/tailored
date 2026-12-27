# Registering Your Component Library's Utilities

Tailored's engine merges Tailwind's vocabulary faithfully. A component library usually
wants more: its own scale families (`pad-md`, `card-gap-lg`) that participate in the same
conflict rules as the utilities they complement. This chapter walks through registering a
spacing family into the padding group and getting the eviction semantics right — every
example here is pinned by a test in `tests/Tailored.Tests/ComponentLibraryScenarios.cs`,
so what you read is what the engine does.

## The one fact that drives everything else

Conflict direction comes from `ConflictingClassGroups`: the group `p` (box padding) lists
the axis groups (`px`, `py`, `ps`, `pe`, `pt`, `pr`, `pb`, …) as its conflicts. That list
is one-way. A later `p`-group class removes earlier axis classes; an axis class never
removes a `p`-group class.

## Registering a family into an existing group

```csharp
static Tailor Merger { get; } = Tailor.Extend(config =>
{
    config.ClassGroups["p"] =
    [
        .. config.ClassGroups["p"],                  // spread the defaults first
        new ClassObject { ["pad"] = ["xs", "md", "lg"] },
    ];
    return config;
});
```

`pad-xs`, `pad-md`, `pad-lg` now live *inside* the `p` group: they conflict with the axis
groups exactly like `p-4` does, and they conflict with each other (last wins).

## The semantics you should be able to rely on

```csharp
Merger.Merge("px-2 pad-md");    // → "pad-md"        later p-group evicts earlier axes
Merger.Merge("pad-md px-4");    // → "pad-md px-4"   axes do not evict earlier p-group
Merger.Merge("pad-md pad-lg");  // → "pad-lg"        same family: last wins
Merger.Merge("pt-1 pad-md pb-2");
                                // → "pad-md pb-2"   evicts only axes BEFORE it; pb-2 wins its own race
Merger.Merge("px-4 py-2");      // → "px-4 py-2"     different axes coexist, as in CSS
```

That asymmetry is deliberate and it mirrors what the browser's cascade would do with
longhand-after-shorthand declarations — but you get it in the *output string*, so the
attribute you ship is already minimal.

## The two mistakes to write tests against

**1. An unregistered scale value is unknown, not "wrong".** If a consumer writes
`pad-sm` and your registered variants are `xs|md|lg`, the class silently passes through —
it neither wins nor is evicted:

```csharp
Merger.Merge("pad-md pad-sm");  // → "pad-md pad-sm"   ← pad-sm is unknown, NOT part of the family
```

Write the pass-through test and the "new scale value" test for every family you add:
`Merge("pad-md pad-sm")` keeping both is the fingerprint of a forgotten variant.

**2. Assignment replaces the group; spread-assignment extends it.**

```csharp
// WRONG: wipes Tailwind's own p-scale out of the group
config.ClassGroups["p"] = [new ClassObject { ["pad"] = ["md"] }];
// p-4 is now an unknown class: Merge("p-4 pad-md") keeps BOTH - nothing merges at all.

// RIGHT: defaults first, then your family
config.ClassGroups["p"] = [.. config.ClassGroups["p"], new ClassObject { ["pad"] = ["md"] }];
```

There is no startup validation that catches the wrong form — a group can legitimately be
replaced — so the check is a merge test with at least one default class in it
(`Merge("p-4 pad-md")` must drop `p-4`).

## Own the vocabulary, not the engine

Anything your library *means* but Tailwind doesn't express should be a family in a group,
not a new rule. The engine's groups and conflict directions are its ported, faithful
semantics; your additions live inside that system, which is exactly what keeps merges
predictable when Tailwind itself evolves.

## When a merge does not do what you expect

Two diagnostic calls turn "which class evicted which, and in which group?" from a manual
simulation into data:

```csharp
tailor.Explain("px-2 pad-md").Decisions;
// [ { px-2, group px,   kept: false, evicted by pad-md },
//   { pad-md, group p,  kept: true } ]
tailor.ExplainOver(base, overrides)   // same, per layer - base may be evicted, never evicts
```

Results are identical to `Merge`/`MergeOver` by contract (pinned by tests); Explain is
never cached on purpose - naming the winner keeps information the fast path discards.

For the two registration mistakes above, `Check` probes your intended vocabulary and
returns suspects with reasons:

```csharp
var findings = tailor.Check("pad-sm", "p-4");
// pad-sm: family "pad" registers [xs, md, lg]; the suffix "sm" is not among them
```

Call `Check` in a startup test asserting an empty report. It abstains where it cannot be
sure (validator-driven families) and it never decides intent - a wiped group is only a
mistake if you did not mean it.

## Static, singleton, or injected?

| Situation | Do |
|---|---|
| Fixed configuration, any app or library | one static `Tailor` (as above) — it is thread-safe by contract; the first merge pays cache setup, everything after is shared |
| Configuration per tenant / per theme at runtime | hold one `Tailor` per distinct config (a keyed cache); `ThemeImport` and `Extend` results are immutable, so sharing is safe |
| The merger must be replaceable in tests, or lives beside other DI-registered services | `AddTailored(...)` from `Tailored.DependencyInjection` and inject `Tailor` |

Default to the static. Reach for DI only when a consumer genuinely needs to substitute or
discover the instance — a thread-safe immutable merger adds nothing to a container that a
static field doesn't already provide, and libraries that must stay dependency-light (for
example, theming layers that other frameworks consume) should hold statics, not take
registrations. `ClassBuilder`/`StyleBuilder` stay allocator-cheap either way: pass the
static in as `Tailor.Default` is avoided by using the explicit constructor overload.
