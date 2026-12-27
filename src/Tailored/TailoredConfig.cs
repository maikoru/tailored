// Ported from tailwind-merge types.ts and merge-configs.ts (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

namespace Tailored;

/// <summary>
/// The full configuration of a <see cref="Tailor"/> instance. Mirrors tailwind-merge's
/// <c>Config</c>. Get the default one from <see cref="GetDefault"/>; every call returns a fresh,
/// independently mutable copy.
/// </summary>
public sealed class TailoredConfig
{
    /// <summary>Maximum number of merge results kept in the cache. 0 disables caching. Default 500.</summary>
    public int CacheSize { get; set; } = 500;

    /// <summary>
    /// Tailwind prefix without the trailing colon, e.g. <c>"tw"</c> for <c>tw:px-4</c>.
    /// When set, classes without the prefix are treated as non-Tailwind classes and always kept.
    /// </summary>
    public string? Prefix { get; set; }

    /// <summary>
    /// Experimental hook to customize how a class name is parsed. Receives the class name and the
    /// default parser. Breaking changes may happen in minor versions, as upstream.
    /// </summary>
    public Func<
        ExperimentalParseClassNameParam,
        ParsedClassName
    >? ExperimentalParseClassName { get; set; }

    /// <summary>Theme scales referenced by <see cref="ClassDefinition.FromTheme"/>.</summary>
    public OrderedDictionary<string, List<ClassDefinition>> Theme { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Class group id → the class definitions belonging to it.</summary>
    public OrderedDictionary<string, List<ClassDefinition>> ClassGroups { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Class group id → group ids a class of this group overrides (e.g. <c>p</c> → <c>px</c>, <c>py</c>, …).</summary>
    public OrderedDictionary<string, List<string>> ConflictingClassGroups { get; } =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Class group id → group ids a class of this group overrides only when it has a postfix
    /// modifier (e.g. <c>text-lg/7</c> overrides <c>leading-*</c>).
    /// </summary>
    public OrderedDictionary<string, List<string>> ConflictingClassGroupModifiers { get; } =
        new(StringComparer.Ordinal);

    /// <summary>
    /// Class groups whose <c>/</c> may be part of the value rather than a postfix modifier.
    /// For these, the full class (with postfix) is looked up too, e.g. <c>@container/name</c>.
    /// </summary>
    public List<string> PostfixLookupClassGroups { get; set; } = [];

    /// <summary>
    /// Modifiers whose position matters (pseudo-elements, <c>*</c>). They are not sorted and act
    /// as barriers when other modifiers are sorted.
    /// </summary>
    public List<string> OrderSensitiveModifiers { get; set; } = [];

    /// <summary>Returns a new copy of tailwind-merge's default configuration (Tailwind CSS v4).</summary>
    /// <returns>The default configuration.</returns>
    public static TailoredConfig GetDefault() => DefaultConfig.Create();

    /// <summary>
    /// Merges <paramref name="extension"/> into this config, mutating it, and returns it.
    /// Overrides are applied first, then extensions, as upstream's <c>mergeConfigs</c>.
    /// </summary>
    /// <param name="extension">The extension to merge in.</param>
    /// <returns>This config.</returns>
    public TailoredConfig Merge(ConfigExtension extension)
    {
        ArgumentNullException.ThrowIfNull(extension);

        if (extension.CacheSize is { } cacheSize)
        {
            CacheSize = cacheSize;
        }

        if (extension.Prefix is { } prefix)
        {
            Prefix = prefix;
        }

        if (extension.ExperimentalParseClassName is { } parse)
        {
            ExperimentalParseClassName = parse;
        }

        var o = extension.Override;
        OverrideAll(Theme, o.Theme);
        OverrideAll(ClassGroups, o.ClassGroups);
        OverrideAll(ConflictingClassGroups, o.ConflictingClassGroups);
        OverrideAll(ConflictingClassGroupModifiers, o.ConflictingClassGroupModifiers);
        if (o.PostfixLookupClassGroups is { } postfixOverride)
        {
            PostfixLookupClassGroups = [.. postfixOverride];
        }

        if (o.OrderSensitiveModifiers is { } orderOverride)
        {
            OrderSensitiveModifiers = [.. orderOverride];
        }

        var e = extension.Extend;
        ExtendAll(Theme, e.Theme);
        ExtendAll(ClassGroups, e.ClassGroups);
        ExtendAll(ConflictingClassGroups, e.ConflictingClassGroups);
        ExtendAll(ConflictingClassGroupModifiers, e.ConflictingClassGroupModifiers);
        if (e.PostfixLookupClassGroups is { } postfixExtend)
        {
            PostfixLookupClassGroups = [.. PostfixLookupClassGroups, .. postfixExtend];
        }

        if (e.OrderSensitiveModifiers is { } orderExtend)
        {
            OrderSensitiveModifiers = [.. OrderSensitiveModifiers, .. orderExtend];
        }

        return this;
    }

    private static void OverrideAll<T>(
        OrderedDictionary<string, List<T>> target,
        OrderedDictionary<string, List<T>> source
    )
    {
        foreach (var (key, value) in source)
        {
            target[key] = [.. value];
        }
    }

    private static void ExtendAll<T>(
        OrderedDictionary<string, List<T>> target,
        OrderedDictionary<string, List<T>> source
    )
    {
        foreach (var (key, value) in source)
        {
            // A new list, as upstream's concat: a list shared between keys must not grow twice.
            target[key] = target.TryGetValue(key, out var existing)
                ? [.. existing, .. value]
                : [.. value];
        }
    }
}

/// <summary>
/// A partial configuration merged into an existing one. Mirrors tailwind-merge's <c>ConfigExtension</c>:
/// <see cref="Override"/> replaces entries, <see cref="Extend"/> appends to them.
/// </summary>
public sealed class ConfigExtension
{
    /// <summary>Replaces <see cref="TailoredConfig.CacheSize"/> when set.</summary>
    public int? CacheSize { get; set; }

    /// <summary>Replaces <see cref="TailoredConfig.Prefix"/> when set.</summary>
    public string? Prefix { get; set; }

    /// <summary>Replaces <see cref="TailoredConfig.ExperimentalParseClassName"/> when set.</summary>
    public Func<
        ExperimentalParseClassNameParam,
        ParsedClassName
    >? ExperimentalParseClassName { get; set; }

    /// <summary>Entries that replace the existing ones with the same key.</summary>
    public ConfigGroups Override { get; } = new();

    /// <summary>Entries appended to the existing ones with the same key, or added when new.</summary>
    public ConfigGroups Extend { get; } = new();
}

/// <summary>The keyed parts of a config that a <see cref="ConfigExtension"/> can override or extend.</summary>
public sealed class ConfigGroups
{
    /// <summary>Theme scales.</summary>
    public OrderedDictionary<string, List<ClassDefinition>> Theme { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Class groups.</summary>
    public OrderedDictionary<string, List<ClassDefinition>> ClassGroups { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Conflicting class groups.</summary>
    public OrderedDictionary<string, List<string>> ConflictingClassGroups { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Conflicting class groups that apply only with a postfix modifier.</summary>
    public OrderedDictionary<string, List<string>> ConflictingClassGroupModifiers { get; } =
        new(StringComparer.Ordinal);

    /// <summary>Class groups whose <c>/</c> may be part of the value.</summary>
    public List<string>? PostfixLookupClassGroups { get; set; }

    /// <summary>Order-sensitive modifiers.</summary>
    public List<string>? OrderSensitiveModifiers { get; set; }
}
