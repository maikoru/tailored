# What is it for?

Tailored solves one everyday problem of component-based UIs — Blazor, Razor, or any .NET code that
builds CSS class strings:

A component defines its own Tailwind classes. A consumer wants to change one of them for one
instance. The CSS cascade does not help: class order in the HTML `class` attribute does not matter.

```razor
@* MyCard.razor *@
<div class="rounded p-4">@ChildContent</div>

@* Page.razor — consumer wants less padding *@
<MyCard Class="p-2">…</MyCard>
```

Without merging, the rendered class is `rounded p-4 p-2`: both padding rules apply and the
stylesheet order decides which one wins — not the consumer's intent. The only reliable way for
`p-2` to win is to remove `p-4` from the string.

Tailored removes the conflicting class for you:

```razor
@* MyCard.razor *@
<div class="@Classes">@ChildContent</div>

@code {
    [Parameter] public string? Class { get; set; }
    private string? Classes => new ClassBuilder("rounded p-4").AddOverride(Class).Build();
}
```

`MyCard Class="p-2"` renders `rounded p-2`. The override participates in real Tailwind conflict
rules — `p-2` removes `p-4`, `px-0` removes `px-4`, `bg-red-600` removes `bg-blue-600` — and a
prefix-aware configuration keeps your own utilities honest.

## What you get

- **The conflict engine of tailwind-merge**, ported to C# and verified against upstream's test
  cases: what counts as a conflicting Tailwind class, in every variant/important/arbitrary form.
- **Component-shaped API** on top of it: `ClassBuilder` (two layers: base classes and overrides),
  `StyleBuilder` for inline styles, and `Tailor.MergeOver` for direct two-layer merges.
- **Configuration that stays out of the way** when defaults suffice — and a full extension model
  (theme keys, custom class groups, validators, prefix, `@theme` import) when they do not.
- **No guessing about conflicts**: `Explain`/`ExplainOver` name the class that evicted another;
  `Check` flags the common registration mistakes.

Read [features](features.md) for the merging rules, [configuration](configuration.md) for custom
setups, [api-reference](api-reference.md) for the full surface, and
[limitations](limitations.md) for the behaviors inherited from tailwind-merge.

Choose Tailored over the plain `tailwind-merge` function when you want an idiomatic .NET API for
Blazor components — `ClassBuilder` and `StyleBuilder` stay out of your way while composing
`class` and `style` attributes.
