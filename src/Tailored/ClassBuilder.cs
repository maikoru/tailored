using System.Text;

namespace Tailored;

/// <summary>
/// Fluent builder for a <c>class</c> attribute with two layers: the component's own classes and
/// the consumer's overrides.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="AddClass(string?)"/> writes the base layer. Base classes are appended as written and
/// never merged against each other, so they cost nothing to add; <see cref="MergeBaseClasses"/>
/// opts in to merging them against each other as well.
/// </para>
/// <para>
/// <see cref="AddOverride(string?)"/> writes the override layer, typically a component's
/// <c>Class</c> parameter. <see cref="Build"/> applies it with <see cref="Tailor.MergeOver"/>:
/// an override removes the base classes it conflicts with (<c>px-0</c> removes <c>px-4</c>), so the
/// consumer wins regardless of stylesheet order, and a later override beats an earlier one.
/// </para>
/// <para>
/// <see cref="Build"/> removes exact duplicate classes, keeping the first occurrence. Two equal
/// classes are a no-op in CSS, so nothing rendered changes; this stops external classes
/// (<c>card</c>, or unprefixed classes under a prefix config — which the merger never touches)
/// from accumulating across repeated applications. <see cref="Tailor.Merge"/> and
/// <see cref="Tailor.MergeOver"/> keep upstream's verbatim behavior.
/// </para>
/// <para>
/// <see cref="Build"/> returns <see langword="null"/> when there are no classes, so Blazor leaves
/// the attribute out: <c>class="@Classes"</c>.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// protected string? Classes => new ClassBuilder("rounded px-4 py-2")
///     .AddClass("bg-blue-600 text-white", Primary)
///     .AddClass("opacity-50", () => Disabled)
///     .AddOverride(Class)
///     .Build();
/// </code>
/// </example>
public sealed class ClassBuilder
{
    private readonly Tailor _merger;
    private readonly StringBuilder _base = new();
    private StringBuilder? _overrides;
    private bool _mergeBase;

    /// <summary>Creates an empty builder that merges with <see cref="Tailor.Default"/>.</summary>
    public ClassBuilder()
        : this(Tailor.Default, null) { }

    /// <summary>Creates a builder seeded with base classes that merges with <see cref="Tailor.Default"/>.</summary>
    /// <param name="value">The initial base classes; ignored when null or whitespace.</param>
    public ClassBuilder(string? value)
        : this(Tailor.Default, value) { }

    /// <summary>Creates a builder seeded with base classes that merges with <paramref name="merger"/>.</summary>
    /// <param name="merger">The merger, for example one configured with a prefix or theme.</param>
    /// <param name="value">The initial base classes; ignored when null or whitespace.</param>
    public ClassBuilder(Tailor merger, string? value)
    {
        ArgumentNullException.ThrowIfNull(merger);
        _merger = merger;
        Append(_base, value);
    }

    /// <summary>Appends base classes. No-op when <paramref name="value"/> is null or whitespace.</summary>
    /// <param name="value">The classes to append.</param>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder AddClass(string? value)
    {
        Append(_base, value);
        return this;
    }

    /// <summary>Appends base classes when <paramref name="when"/> is true.</summary>
    /// <param name="value">The classes to append.</param>
    /// <param name="when">Whether to append them.</param>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder AddClass(string? value, bool when) => when ? AddClass(value) : this;

    /// <summary>Appends base classes when <paramref name="when"/> returns true.</summary>
    /// <param name="value">The classes to append.</param>
    /// <param name="when">Evaluated once, now, to decide whether to append them.</param>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder AddClass(string? value, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(when);
        return when() ? AddClass(value) : this;
    }

    /// <summary>
    /// Appends override classes, applied over the base classes at <see cref="Build"/>.
    /// No-op when <paramref name="value"/> is null or whitespace.
    /// </summary>
    /// <param name="value">The overriding classes, typically the consumer's <c>Class</c> parameter.</param>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder AddOverride(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            Append(_overrides ??= new StringBuilder(), value);
        }

        return this;
    }

    /// <summary>Appends override classes when <paramref name="when"/> is true.</summary>
    /// <param name="value">The overriding classes.</param>
    /// <param name="when">Whether to append them.</param>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder AddOverride(string? value, bool when) => when ? AddOverride(value) : this;

    /// <summary>Appends override classes when <paramref name="when"/> returns true.</summary>
    /// <param name="value">The overriding classes.</param>
    /// <param name="when">Evaluated once, now, to decide whether to append them.</param>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder AddOverride(string? value, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(when);
        return when() ? AddOverride(value) : this;
    }

    /// <summary>
    /// Merges the base layer against itself at <see cref="Build"/>, like <see cref="Tailor.Merge"/>:
    /// the component's own later classes remove its earlier conflicting ones. Off by default, where
    /// adding base classes costs nothing; enabling it costs one cached merge pass.
    /// </summary>
    /// <returns>This builder, for chaining.</returns>
    public ClassBuilder MergeBaseClasses()
    {
        _mergeBase = true;
        return this;
    }

    /// <summary>
    /// Returns the base classes with the overrides applied, or <see langword="null"/> when there are none.
    /// Duplicates are removed, keeping the first occurrence.
    /// </summary>
    /// <returns>The class string, or <see langword="null"/>.</returns>
    public string? Build()
    {
        var baseLayer = _mergeBase ? _merger.Merge(_base.ToString()) : _base.ToString();
        var result = _overrides is null
            ? baseLayer
            : _merger.MergeOver(baseLayer, _overrides.ToString());
        result = Deduplicate(result);
        return result.Length == 0 ? null : result;
    }

    /// <summary>Returns <see cref="Build"/>, or an empty string when there are no classes.</summary>
    /// <returns>The class string.</returns>
    public override string ToString() => Build() ?? string.Empty;

    private static string Deduplicate(string classes)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // seen.Add returns false for a repeat, so Where keeps only the first of each class.
        var unique = classes
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(seen.Add);

        return string.Join(' ', unique);
    }

    private static void Append(StringBuilder buffer, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (buffer.Length > 0)
        {
            buffer.Append(' ');
        }

        buffer.Append(value.AsSpan().Trim());
    }
}
