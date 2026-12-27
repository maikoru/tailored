using System.Text;

namespace Tailored;

/// <summary>
/// Fluent builder for an inline <c>style</c> attribute. Declarations are appended in order as
/// <c>property: value;</c>; when a property repeats, the browser applies the last one.
/// </summary>
/// <remarks>
/// Null or whitespace values are skipped, so optional parameters need no <c>if</c> around them.
/// <see cref="Build"/> returns <see langword="null"/> when there are no declarations, so Blazor
/// leaves the attribute out: <c>style="@Styles"</c>.
/// </remarks>
/// <example>
/// <code>
/// protected string? Styles => new StyleBuilder()
///     .AddStyle("--card-padding", Padding)
///     .AddStyle("width", Width)
///     .AddStyle("display", "none", Hidden)
///     .AddStyle(Style)
///     .Build();
/// </code>
/// </example>
public sealed class StyleBuilder
{
    private readonly StringBuilder _buffer = new();

    /// <summary>Creates an empty builder.</summary>
    public StyleBuilder() { }

    /// <summary>Creates a builder seeded with raw declarations.</summary>
    /// <param name="style">Declarations such as <c>"color: red"</c>; ignored when null or whitespace.</param>
    public StyleBuilder(string? style) => AddStyle(style);

    /// <summary>
    /// Appends raw declarations (for example <c>"color: red; margin: 0"</c>), adding a trailing
    /// <c>;</c> when missing. No-op when <paramref name="style"/> is null or whitespace.
    /// </summary>
    /// <param name="style">The declarations to append.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddStyle(string? style)
    {
        if (string.IsNullOrWhiteSpace(style))
        {
            return this;
        }

        if (_buffer.Length > 0)
        {
            _buffer.Append(' ');
        }

        var trimmed = style.AsSpan().Trim();
        _buffer.Append(trimmed);
        if (trimmed[^1] != ';')
        {
            _buffer.Append(';');
        }

        return this;
    }

    /// <summary>Appends raw declarations when <paramref name="when"/> is true.</summary>
    /// <param name="style">The declarations to append.</param>
    /// <param name="when">Whether to append them.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddStyle(string? style, bool when) => when ? AddStyle(style) : this;

    /// <summary>Appends raw declarations when <paramref name="when"/> returns true.</summary>
    /// <param name="style">The declarations to append.</param>
    /// <param name="when">Evaluated once, now, to decide whether to append them.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddStyle(string? style, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(when);
        return when() ? AddStyle(style) : this;
    }

    /// <summary>
    /// Appends <c>property: value;</c>. No-op when <paramref name="property"/> or
    /// <paramref name="value"/> is null or whitespace.
    /// </summary>
    /// <param name="property">The CSS property, or a custom property such as <c>--gap</c>.</param>
    /// <param name="value">The value.</param>
    /// <returns>This builder, for chaining.</returns>
    /// <remarks>
    /// A bare <c>null</c> literal as <paramref name="value"/> is ambiguous with
    /// <c>AddStyle(string?, Func&lt;bool&gt;)</c>; cast it (<c>(string?)null</c>) or pass a
    /// typed variable, which resolves without ceremony.
    /// </remarks>
    public StyleBuilder AddStyle(string property, string? value)
    {
        if (string.IsNullOrWhiteSpace(property) || string.IsNullOrWhiteSpace(value))
        {
            return this;
        }

        if (_buffer.Length > 0)
        {
            _buffer.Append(' ');
        }

        _buffer
            .Append(property.AsSpan().Trim())
            .Append(": ")
            .Append(value.AsSpan().Trim())
            .Append(';');
        return this;
    }

    /// <summary>Appends <c>property: value;</c> when <paramref name="when"/> is true.</summary>
    /// <param name="property">The CSS property.</param>
    /// <param name="value">The value.</param>
    /// <param name="when">Whether to append the declaration.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddStyle(string property, string? value, bool when) =>
        when ? AddStyle(property, value) : this;

    /// <summary>Appends <c>property: value;</c> when <paramref name="when"/> returns true.</summary>
    /// <param name="property">The CSS property.</param>
    /// <param name="value">The value.</param>
    /// <param name="when">Evaluated once, now, to decide whether to append the declaration.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddStyle(string property, string? value, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(when);
        return when() ? AddStyle(property, value) : this;
    }

    /// <summary>Appends <c>property: value;</c> with a value computed only when <paramref name="when"/> is true.</summary>
    /// <param name="property">The CSS property.</param>
    /// <param name="value">Produces the value; not called when <paramref name="when"/> is false.</param>
    /// <param name="when">Whether to append the declaration.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddComputedStyle(string property, Func<string?> value, bool when = true)
    {
        ArgumentNullException.ThrowIfNull(value);
        return when ? AddStyle(property, value()) : this;
    }

    /// <summary>Appends <c>property: value;</c> with a value computed only when <paramref name="when"/> returns true.</summary>
    /// <param name="property">The CSS property.</param>
    /// <param name="value">Produces the value; not called when <paramref name="when"/> returns false.</param>
    /// <param name="when">Evaluated once, now, to decide whether to append the declaration.</param>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder AddComputedStyle(string property, Func<string?> value, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(when);
        return when() ? AddStyle(property, value()) : this;
    }

    /// <summary>Enables deterministic one-declaration-per-property output in <see cref="Build"/>
    /// and <see cref="ToString"/>: when a property is set more than once, only the last
    /// declaration is emitted, at the position it was added.</summary>
    /// <remarks>
    /// The purpose is deterministic attribute text (stable markup for diffing and snapshot tests),
    /// not a rendering change: last-declaration-wins is what the browser already applies.
    /// Malformed CSS (unbalanced quotes) may reduce the dedup effectiveness; declarations are
    /// never dropped.
    /// </remarks>
    /// <returns>This builder, for chaining.</returns>
    public StyleBuilder DedupByProperty()
    {
        _dedup = true;
        return this;
    }

    /// <summary>Returns the declarations, or <see langword="null"/> when there are none -
    /// including none left after <see cref="DedupByProperty"/> collapsing.</summary>
    /// <returns>The style string, or <see langword="null"/>.</returns>
    public string? Build()
    {
        var result = Serialize(_buffer.ToString());
        return result.Length == 0 ? null : result;
    }

    /// <summary>Returns <see cref="Build"/>, or an empty string when there are no declarations.</summary>
    /// <returns>The style string.</returns>
    public override string ToString() => Serialize(_buffer.ToString());

    private bool _dedup;

    private string Serialize(string declarations) => _dedup ? Dedup(declarations) : declarations;

    /// <summary>
    /// Keeps the last declaration for each property, emitted at its original position.
    /// Keys: text up to the first top-level colon; custom properties (--*) compare case-sensitively,
    /// other names ASCII-case-insensitively, per CSS. Fragments without a colon are opaque: never
    /// merged, never moved. Semicolons inside quotes or parentheses do not split.
    /// </summary>
    private static string Dedup(string declarations)
    {
        List<(string? Key, string Text)> parts = [];
        var current = 0;
        var depth = 0;
        var escaped = false;
        char inQuote = '\0';
        for (var i = 0; i < declarations.Length; i++)
        {
            var c = declarations[i];
            if (inQuote != '\0')
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == inQuote)
                {
                    inQuote = '\0';
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                inQuote = c;
            }
            else if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && depth > 0)
            {
                depth--;
            }
            else if (c == ';' && depth == 0)
            {
                AddPart(declarations.AsSpan(current, i - current));
                current = i + 1;
            }
        }

        // Tail flush: covers text with no trailing separator, and text ending inside an
        // unbalanced quote or paren - nothing a consumer wrote is ever dropped.
        if (current < declarations.Length)
        {
            AddPart(declarations.AsSpan(current));
        }

        void AddPart(ReadOnlySpan<char> raw)
        {
            var text = raw.TrimEnd(';').Trim();
            if (!text.IsEmpty)
            {
                parts.Add((PropertyKey(text), text.ToString()));
            }
        }

        var lastForKey = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < parts.Count; i++)
        {
            var key = parts[i].Key;
            if (key is not null)
            {
                lastForKey[key] = i;
            }
        }

        var sb = new StringBuilder();
        for (var i = 0; i < parts.Count; i++)
        {
            var key = parts[i].Key;
            if (key is null || lastForKey[key] == i)
            {
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(parts[i].Text).Append(';');
            }
        }

        return sb.Length == 0 ? string.Empty : sb.ToString();
    }

    /// <summary>The dedup key for one declaration, or null for a fragment without a colon.
    /// Standard property names are folded to invariant upper case - CSS identifiers are
    /// ASCII, so this is exactly case-insensitive comparison for every name a browser accepts;
    /// custom properties keep their exact case, as CSS requires. The choice is baked into the
    /// stored key so one dictionary serves both rules.</summary>
    private static string? PropertyKey(ReadOnlySpan<char> text)
    {
        var colon = text.IndexOf(':');
        if (colon < 0)
        {
            return null;
        }

        var name = text[..colon].Trim();
        return name.StartsWith("--", StringComparison.Ordinal)
            ? name.ToString()
            : name.ToString().ToUpperInvariant();
    }
}
