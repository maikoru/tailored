namespace Tailored;

/// <summary>
/// The theme keys of the default configuration, for <see cref="ClassDefinition.FromTheme(string)"/>
/// and <see cref="TailoredConfig.Theme"/>: <c>FromTheme(ThemeKeys.Spacing)</c> cannot have a typo.
/// </summary>
/// <remarks>
/// These are the namespaces Tailwind CSS v4 exposes as <c>--{key}-*</c> theme variables, as listed
/// by upstream's <c>DefaultThemeGroupIds</c>. Any other string is also a valid key for your own
/// scales; this class only guards the built-in ones. The set tracks the upstream version named in
/// <c>DefaultConfig.UpstreamVersion</c> and may change with it.
/// </remarks>
public static class ThemeKeys
{
    /// <summary><c>--animate-*</c>, e.g. <c>animate-spin</c>.</summary>
    public const string Animate = "animate";

    /// <summary><c>--aspect-*</c>, e.g. <c>aspect-video</c>.</summary>
    public const string Aspect = "aspect";

    /// <summary><c>--blur-*</c>, e.g. <c>blur-lg</c>.</summary>
    public const string Blur = "blur";

    /// <summary><c>--breakpoint-*</c>, the container query sizes.</summary>
    public const string Breakpoint = "breakpoint";

    /// <summary><c>--color-*</c>, e.g. <c>bg-red-500</c>.</summary>
    public const string Color = "color";

    /// <summary><c>--container-*</c>, the <c>container</c> query widths.</summary>
    public const string Container = "container";

    /// <summary><c>--drop-shadow-*</c>, e.g. <c>drop-shadow-md</c>.</summary>
    public const string DropShadow = "drop-shadow";

    /// <summary><c>--ease-*</c>, e.g. <c>ease-in</c>.</summary>
    public const string Ease = "ease";

    /// <summary><c>--font-*</c>, font families, e.g. <c>font-sans</c>.</summary>
    public const string Font = "font";

    /// <summary><c>--font-weight-*</c>, e.g. <c>font-bold</c>.</summary>
    public const string FontWeight = "font-weight";

    /// <summary><c>--inset-shadow-*</c>, e.g. <c>inset-shadow-sm</c>.</summary>
    public const string InsetShadow = "inset-shadow";

    /// <summary><c>--leading-*</c>, e.g. <c>leading-7</c>.</summary>
    public const string Leading = "leading";

    /// <summary><c>--perspective-*</c>, e.g. <c>perspective-dramatic</c>.</summary>
    public const string Perspective = "perspective";

    /// <summary><c>--radius-*</c>, e.g. <c>rounded-lg</c>.</summary>
    public const string Radius = "radius";

    /// <summary><c>--shadow-*</c>, e.g. <c>shadow-md</c>.</summary>
    public const string Shadow = "shadow";

    /// <summary><c>--spacing</c> and <c>--spacing-*</c>, the spacing scale.</summary>
    public const string Spacing = "spacing";

    /// <summary><c>--text-*</c>, font sizes, e.g. <c>text-lg</c>.</summary>
    public const string Text = "text";

    /// <summary><c>--text-shadow-*</c>, e.g. <c>text-shadow-sm</c>.</summary>
    public const string TextShadow = "text-shadow";

    /// <summary><c>--tracking-*</c>, e.g. <c>tracking-tight</c>.</summary>
    public const string Tracking = "tracking";
}
