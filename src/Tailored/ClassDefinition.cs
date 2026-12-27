// Ported from tailwind-merge (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

using System.Collections;

namespace Tailored;

/// <summary>
/// Tests the part of a class name that follows a class group's prefix, e.g. <c>"4"</c> in <c>"p-4"</c>.
/// </summary>
/// <param name="value">The remaining class part.</param>
/// <returns><see langword="true"/> when the value belongs to the class group.</returns>
public delegate bool ClassValidator(string value);

/// <summary>
/// One entry of a class group: a literal class part, a <see cref="ClassValidator"/>,
/// a theme reference or a nested <see cref="ClassObject"/>. Mirrors tailwind-merge's
/// <c>ClassDefinition</c> union.
/// </summary>
/// <remarks>
/// Strings and validators convert implicitly, so a class group can be written as
/// <c>["auto", Validators.IsNumber, ClassDefinition.FromTheme("spacing")]</c>.
/// </remarks>
public abstract class ClassDefinition
{
    private protected ClassDefinition() { }

    /// <summary>A literal class part such as <c>"auto"</c>. The empty string marks the prefix itself as a class.</summary>
    public static implicit operator ClassDefinition(string value) =>
        new LiteralClassDefinition(value);

    /// <summary>A validator that tests the rest of the class name.</summary>
    public static implicit operator ClassDefinition(ClassValidator validator) =>
        new ValidatorClassDefinition(validator);

    /// <summary>A validator that tests the rest of the class name.</summary>
    public static implicit operator ClassDefinition(Func<string, bool> validator) =>
        new ValidatorClassDefinition(new ClassValidator(validator));

    /// <summary>Creates a literal class part.</summary>
    /// <param name="value">The class part.</param>
    /// <returns>The class definition.</returns>
    public static ClassDefinition Literal(string value) => new LiteralClassDefinition(value);

    /// <summary>Creates a validator class definition.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>The class definition.</returns>
    public static ClassDefinition Validator(ClassValidator validator) =>
        new ValidatorClassDefinition(validator);

    /// <summary>Named alternate for the <see cref="string"/> conversion, as CA2225 requires for shipped operators.</summary>
    /// <param name="value">The class part.</param>
    /// <returns>The class definition.</returns>
    public static ClassDefinition FromString(string value) => new LiteralClassDefinition(value);

    /// <summary>Named alternate for the <see cref="ClassValidator"/> conversion.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>The class definition.</returns>
    public static ClassDefinition FromClassValidator(ClassValidator validator) =>
        new ValidatorClassDefinition(validator);

    /// <summary>Named alternate for the <see cref="Func{T,TResult}"/> conversion; takes a method group or lambda directly.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>The class definition.</returns>
    public static ClassDefinition FromFunc(Func<string, bool> validator) =>
        new ValidatorClassDefinition(new ClassValidator(validator));

    /// <summary>
    /// References a theme scale: the class definitions stored under <paramref name="key"/> in
    /// <see cref="TailoredConfig.Theme"/>. Equivalent to tailwind-merge's <c>fromTheme</c>.
    /// </summary>
    /// <param name="key">The theme key, e.g. <c>"spacing"</c> or <c>"color"</c>.</param>
    /// <returns>The theme getter.</returns>
    public static ThemeGetter FromTheme(string key) => new(key);
}

/// <summary>A literal class part.</summary>
public sealed class LiteralClassDefinition : ClassDefinition
{
    /// <summary>Creates a literal class part.</summary>
    /// <param name="value">The class part.</param>
    public LiteralClassDefinition(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    /// <summary>The class part.</summary>
    public string Value { get; }

    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>A validator entry.</summary>
public sealed class ValidatorClassDefinition : ClassDefinition
{
    /// <summary>Creates a validator entry.</summary>
    /// <param name="validator">The validator.</param>
    public ValidatorClassDefinition(ClassValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);
        Validator = validator;
    }

    /// <summary>The validator.</summary>
    public new ClassValidator Validator { get; }
}

/// <summary>A reference to a theme scale, resolved when the class map is built.</summary>
public sealed class ThemeGetter : ClassDefinition
{
    internal ThemeGetter(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        Key = key;
    }

    /// <summary>The theme key.</summary>
    public string Key { get; }

    /// <summary>Returns the theme scale, or an empty list when the theme has no such key.</summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The theme scale.</returns>
    public IReadOnlyList<ClassDefinition> Resolve(
        IReadOnlyDictionary<string, List<ClassDefinition>> theme
    ) => theme.TryGetValue(Key, out var scale) ? scale : [];

    /// <inheritdoc />
    public override string ToString() => $"theme({Key})";
}

/// <summary>
/// Nested class parts: each key is a class prefix and each value the class group under it.
/// <c>new ClassObject { ["p"] = [Validators.IsNumber] }</c> matches <c>p-4</c>.
/// Keys keep their insertion order, which decides precedence like upstream's object key order.
/// </summary>
public sealed class ClassObject
    : ClassDefinition,
        IEnumerable<KeyValuePair<string, IReadOnlyList<ClassDefinition>>>
{
    private readonly OrderedDictionary<string, List<ClassDefinition>> _entries = new(
        StringComparer.Ordinal
    );

    /// <summary>Gets or sets the class group under a prefix.</summary>
    /// <param name="key">The class prefix.</param>
    public IReadOnlyList<ClassDefinition> this[string key]
    {
        get => _entries[key];
        set => _entries[key] = [.. value];
    }

    /// <summary>Gets the number of prefixes.</summary>
    public int Count => _entries.Count;

    /// <summary>Gets the prefixes in insertion order.</summary>
    public ICollection<string> Keys => _entries.Keys;

    /// <summary>Gets the class group under a prefix.</summary>
    /// <param name="key">The class prefix.</param>
    /// <param name="value">The class group, when the prefix exists.</param>
    /// <returns>Whether the prefix exists.</returns>
    public bool TryGetValue(string key, out IReadOnlyList<ClassDefinition>? value)
    {
        var found = _entries.TryGetValue(key, out var list);
        value = list;
        return found;
    }

    /// <summary>Adds a class group under a prefix.</summary>
    /// <param name="key">The class prefix.</param>
    /// <param name="value">The class group.</param>
    public void Add(string key, IReadOnlyList<ClassDefinition> value) =>
        _entries.Add(key, [.. value]);

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, IReadOnlyList<ClassDefinition>>> GetEnumerator()
    {
        foreach (var (key, value) in _entries)
        {
            yield return new KeyValuePair<string, IReadOnlyList<ClassDefinition>>(key, value);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
