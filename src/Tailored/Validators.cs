// Ported from tailwind-merge validators.ts (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

using System.Globalization;
using System.Text.RegularExpressions;

namespace Tailored;

/// <summary>
/// The validators tailwind-merge's default config is built from. Use them in your own
/// class groups: <c>["auto", Validators.IsNumber]</c>.
/// </summary>
/// <remarks>
/// The fields are <see cref="ClassValidator"/> delegates rather than methods so they convert
/// implicitly to <see cref="ClassDefinition"/> inside a class group.
/// Regexes are written with ASCII classes (<c>[0-9]</c> instead of <c>\d</c>) to match
/// JavaScript semantics. A regex that hits its timeout counts as a non-match rather than
/// throwing, so merge calls never fail on pathological input; JavaScript has no timeouts.
/// </remarks>
public static partial class Validators
{
    private const int TimeoutMs = 5_000;

    [GeneratedRegex(
        @"^\[(?:([a-zA-Z0-9_][a-zA-Z0-9_-]*):)?(.+)\]$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex ArbitraryValueRegex();

    [GeneratedRegex(
        @"^\((?:([a-zA-Z0-9_][a-zA-Z0-9_-]*):)?(.+)\)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex ArbitraryVariableRegex();

    [GeneratedRegex(
        @"^[0-9]+(?:\.[0-9]+)?/[0-9]+(?:\.[0-9]+)?$",
        RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex FractionRegex();

    [GeneratedRegex(
        @"^([0-9]+(\.[0-9]+)?)?(xs|sm|md|lg|xl)$",
        RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex TshirtUnitRegex();

    // Includes Tailwind's `--spacing()`, which resolves to `calc(var(--spacing) * n)`.
    [GeneratedRegex(
        @"[0-9]+(%|px|r?em|[sdl]?v([hwib]|min|max)|pt|pc|in|cm|mm|Q|cap|ch|ex|r?lh|cq(w|h|i|b|min|max))|\b(calc|min|max|clamp)\(.+\)|^--spacing\(.+\)|^0$",
        RegexOptions.ECMAScript,
        TimeoutMs
    )]
    private static partial Regex LengthUnitRegex();

    // Case-insensitive because CSS function names are; includes Tailwind's `--alpha()`.
    [GeneratedRegex(
        @"^(rgba?|hsla?|hwb|(ok)?(lab|lch)|color-mix|color|light-dark|contrast-color|device-cmyk|--alpha)\(.+\)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex ColorFunctionRegex();

    [GeneratedRegex(
        @"^(?:_*[+-]?(?:[0-9]|\.[0-9])|[a-zA-Z0-9_-]+\(|_*(?:inherit|initial|revert(?:-layer)?|unset)_*$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex MaskPositionRegex();

    // A shadow begins with an x and a y offset separated by an underscore, optionally prefixed by inset.
    [GeneratedRegex(
        @"^(inset_)?-?(([0-9]+)?\.?([0-9]+)[a-z]+|0)_-?(([0-9]+)?\.?([0-9]+)[a-z]+|0)",
        RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex ShadowRegex();

    [GeneratedRegex(
        @"^(url|image|image-set|cross-fade|element|(repeating-)?(linear|radial|conic)-gradient)\(.+\)$",
        RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex ImageRegex();

    // JavaScript's StrDecimalLiteral (without the Infinity forms, handled separately).
    [GeneratedRegex(
        @"^[+-]?(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?$",
        RegexOptions.CultureInvariant,
        TimeoutMs
    )]
    private static partial Regex DecimalRegex();

    /// <summary><c>1/2</c>, <c>1.5/3</c>.</summary>
    public static readonly ClassValidator IsFraction = static value => Test(FractionRegex(), value);

    /// <summary>Any value JavaScript's <c>Number()</c> accepts, except the empty string.</summary>
    public static readonly ClassValidator IsNumber = static value =>
        value.Length > 0 && TryParseJsNumber(value, out _);

    /// <summary>A number with no fractional part.</summary>
    public static readonly ClassValidator IsInteger = static value =>
        value.Length > 0
        && TryParseJsNumber(value, out var n)
        && double.IsFinite(n)
        && Math.Floor(n) == n;

    /// <summary>A number followed by <c>%</c>.</summary>
    public static readonly ClassValidator IsPercent = static value =>
        value.EndsWith('%') && IsNumber(value[..^1]);

    /// <summary><c>xs</c>, <c>sm</c>, <c>md</c>, <c>lg</c>, <c>xl</c>, optionally preceded by a number (<c>2xl</c>).</summary>
    public static readonly ClassValidator IsTshirtSize = static value =>
        Test(TshirtUnitRegex(), value);

    /// <summary>Accepts anything.</summary>
    public static readonly ClassValidator IsAny = static _ => true;

    /// <summary>
    /// A .NET-strict finite number: invariant-culture parsing that also rejects JavaScript forms
    /// like <c>0x10</c> and <c>0o17</c>, and the <c>Infinity</c>/<c>NaN</c> words
    /// <see cref="double.TryParse(string, NumberStyles, IFormatProvider, out double)"/> would
    /// accept on its own. Unlike <see cref="IsNumber"/>, which follows JavaScript's
    /// <c>Number()</c> for upstream fidelity, this is the check to reach for in your own class
    /// groups when values come from C# code rather than a browser.
    /// </summary>
    public static readonly ClassValidator IsStrictNumber = static value =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
        && double.IsFinite(number);

    /// <summary>Anything that is not an arbitrary value (<c>[...]</c>) or variable (<c>(...)</c>).</summary>
    public static readonly ClassValidator IsAnyNonArbitrary = static value =>
        !Test(ArbitraryValueRegex(), value) && !Test(ArbitraryVariableRegex(), value);

    /// <summary><c>@container/name</c>, <c>@container-size/name</c>, <c>@container-normal/name</c>.</summary>
    public static readonly ClassValidator IsNamedContainerQuery = static value =>
        value.StartsWith("@container", StringComparison.Ordinal)
        && (
            (CharAt(value, 10) == '/' && value.Length > 11)
            || (
                CharAt(value, 11) == 's'
                && value.Length > 16
                && string.CompareOrdinal(value, 10, "-size/", 0, 6) == 0
            )
            || (
                CharAt(value, 11) == 'n'
                && value.Length > 18
                && string.CompareOrdinal(value, 10, "-normal/", 0, 8) == 0
            )
        );

    /// <summary>An arbitrary value <c>[...]</c>.</summary>
    public static readonly ClassValidator IsArbitraryValue = static value =>
        Test(ArbitraryValueRegex(), value);

    /// <summary>An arbitrary variable <c>(...)</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariable = static value =>
        Test(ArbitraryVariableRegex(), value);

    /// <summary>An arbitrary value labelled as a size: <c>[length:...]</c>, <c>[size:...]</c>, <c>[bg-size:...]</c>.</summary>
    public static readonly ClassValidator IsArbitrarySize = static value =>
        GetIsArbitraryValue(value, IsLabelSize, IsNever);

    /// <summary>An arbitrary value that is a length, or labelled <c>length</c>.</summary>
    public static readonly ClassValidator IsArbitraryLength = static value =>
        GetIsArbitraryValue(value, IsLabelLength, IsLengthOnly);

    /// <summary>An arbitrary value that is a mask position, or labelled anything but <c>color</c>.</summary>
    public static readonly ClassValidator IsArbitraryMaskPosition = static value =>
        GetIsArbitraryValue(value, IsLabelMaskPosition, IsMaskPosition);

    /// <summary>An arbitrary value that is a number, or labelled <c>number</c>.</summary>
    public static readonly ClassValidator IsArbitraryNumber = static value =>
        GetIsArbitraryValue(value, IsLabelNumber, value => IsNumber(value));

    /// <summary>Any unlabelled arbitrary value, or one labelled <c>number</c> / <c>weight</c>.</summary>
    public static readonly ClassValidator IsArbitraryWeight = static value =>
        GetIsArbitraryValue(value, IsLabelWeight, static _ => true);

    /// <summary>An arbitrary value labelled <c>family-name</c>.</summary>
    public static readonly ClassValidator IsArbitraryFamilyName = static value =>
        GetIsArbitraryValue(value, IsLabelFamilyName, IsNever);

    /// <summary>An arbitrary value labelled <c>position</c> or <c>percentage</c>.</summary>
    public static readonly ClassValidator IsArbitraryPosition = static value =>
        GetIsArbitraryValue(value, IsLabelPosition, IsNever);

    /// <summary>An arbitrary value that is an image, or labelled <c>image</c> / <c>url</c>.</summary>
    public static readonly ClassValidator IsArbitraryImage = static value =>
        GetIsArbitraryValue(value, IsLabelImage, IsImage);

    /// <summary>An arbitrary value that is a shadow, or labelled <c>shadow</c>.</summary>
    public static readonly ClassValidator IsArbitraryShadow = static value =>
        GetIsArbitraryValue(value, IsLabelShadow, IsShadow);

    /// <summary>An arbitrary variable labelled <c>length</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableLength = static value =>
        GetIsArbitraryVariable(value, IsLabelLength);

    /// <summary>An unlabelled arbitrary variable, or one labelled anything but <c>color</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableMaskPosition = static value =>
        GetIsArbitraryVariable(value, IsLabelMaskPosition, true);

    /// <summary>An arbitrary variable labelled <c>family-name</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableFamilyName = static value =>
        GetIsArbitraryVariable(value, IsLabelFamilyName);

    /// <summary>An arbitrary variable labelled <c>position</c> or <c>percentage</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariablePosition = static value =>
        GetIsArbitraryVariable(value, IsLabelPosition);

    /// <summary>An arbitrary variable labelled <c>length</c>, <c>size</c> or <c>bg-size</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableSize = static value =>
        GetIsArbitraryVariable(value, IsLabelSize);

    /// <summary>An arbitrary variable labelled <c>image</c> or <c>url</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableImage = static value =>
        GetIsArbitraryVariable(value, IsLabelImage);

    /// <summary>An unlabelled arbitrary variable, or one labelled <c>shadow</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableShadow = static value =>
        GetIsArbitraryVariable(value, IsLabelShadow, true);

    /// <summary>An unlabelled arbitrary variable, or one labelled <c>number</c> / <c>weight</c>.</summary>
    public static readonly ClassValidator IsArbitraryVariableWeight = static value =>
        GetIsArbitraryVariable(value, IsLabelWeight, true);

    // Color functions can contain percentages (hsl(0 0% 0%)), which would otherwise read as lengths.
    private static bool IsLengthOnly(string value) =>
        Test(LengthUnitRegex(), value) && !Test(ColorFunctionRegex(), value);

    // Mask stops default to positions for variables and non-color CSS functions.
    private static bool IsMaskPosition(string value) =>
        Test(MaskPositionRegex(), value) && !Test(ColorFunctionRegex(), value);

    private static bool IsNever(string value) => false;

    private static bool IsShadow(string value) => Test(ShadowRegex(), value);

    private static bool IsImage(string value) => Test(ImageRegex(), value);

    /// <summary>Runs a regex with <see cref="TimeoutMs"/>; a timeout counts as a non-match (see type remarks).</summary>
    private static bool Test(Regex regex, string value)
    {
        try
        {
            return regex.IsMatch(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static char CharAt(string value, int index) =>
        index < value.Length ? value[index] : '\0';

    private static bool GetIsArbitraryValue(
        string value,
        Func<string, bool> testLabel,
        Func<string, bool> testValue
    )
    {
        Match? match;
        try
        {
            match = ArbitraryValueRegex().Match(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }

        if (!match.Success)
        {
            return false;
        }

        return match.Groups[1].Success && match.Groups[1].Length > 0
            ? testLabel(match.Groups[1].Value)
            : testValue(match.Groups[2].Value);
    }

    private static bool GetIsArbitraryVariable(
        string value,
        Func<string, bool> testLabel,
        bool shouldMatchNoLabel = false
    )
    {
        Match? match;
        try
        {
            match = ArbitraryVariableRegex().Match(value);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }

        if (!match.Success)
        {
            return false;
        }

        return match.Groups[1].Success && match.Groups[1].Length > 0
            ? testLabel(match.Groups[1].Value)
            : shouldMatchNoLabel;
    }

    private static bool IsLabelPosition(string label) => label is "position" or "percentage";

    private static bool IsLabelImage(string label) => label is "image" or "url";

    private static bool IsLabelSize(string label) => label is "length" or "size" or "bg-size";

    private static bool IsLabelLength(string label) => label is "length";

    private static bool IsLabelMaskPosition(string label) => label is not "color";

    private static bool IsLabelNumber(string label) => label is "number";

    private static bool IsLabelFamilyName(string label) => label is "family-name";

    private static bool IsLabelWeight(string label) => label is "number" or "weight";

    private static bool IsLabelShadow(string label) => label is "shadow";

    /// <summary>
    /// JavaScript <c>Number(value)</c> without NaN: trims whitespace, accepts decimals with
    /// exponents, <c>Infinity</c>, and unsigned <c>0x</c> / <c>0o</c> / <c>0b</c> integers.
    /// An all-whitespace string is 0, as in JavaScript.
    /// </summary>
    internal static bool TryParseJsNumber(string value, out double result)
    {
        var s = value.AsSpan().Trim();
        result = 0;
        if (s.Length == 0)
        {
            return true;
        }

        if (s is "Infinity" or "+Infinity")
        {
            result = double.PositiveInfinity;
            return true;
        }

        if (s is "-Infinity")
        {
            result = double.NegativeInfinity;
            return true;
        }

        if (s.Length > 2 && s[0] == '0')
        {
            var radix = s[1] switch
            {
                'x' or 'X' => 16,
                'o' or 'O' => 8,
                'b' or 'B' => 2,
                _ => 0,
            };
            if (radix != 0)
            {
                return TryParseRadix(s[2..], radix, out result);
            }
        }

        var str = s.ToString();
        if (!DecimalRegex().IsMatch(str))
        {
            return false;
        }

        result = double.Parse(str, NumberStyles.Float, CultureInfo.InvariantCulture);
        return true;
    }

    private static bool TryParseRadix(ReadOnlySpan<char> digits, int radix, out double result)
    {
        result = 0;
        foreach (var c in digits)
        {
            var digit = c switch
            {
                >= '0' and <= '9' => c - '0',
                >= 'a' and <= 'z' => c - 'a' + 10,
                >= 'A' and <= 'Z' => c - 'A' + 10,
                _ => int.MaxValue,
            };
            if (digit >= radix)
            {
                result = 0;
                return false;
            }

            result = (result * radix) + digit;
        }

        return true;
    }
}
