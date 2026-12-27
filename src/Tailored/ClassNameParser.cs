// Ported from tailwind-merge parse-class-name.ts (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

namespace Tailored;

/// <summary>A class name split into the parts that decide conflicts.</summary>
/// <param name="Modifiers">Variant modifiers in their original order, e.g. <c>["hover", "md"]</c> for <c>hover:md:p-4</c>.</param>
/// <param name="HasImportantModifier">Whether the class has <c>!</c> (suffix, or the legacy v3 prefix).</param>
/// <param name="BaseClassName">The class without modifiers and important flag, e.g. <c>bg-black/50</c>.</param>
/// <param name="MaybePostfixModifierPosition">Index of the <c>/</c> starting a postfix modifier in <paramref name="BaseClassName"/>, if any.</param>
/// <param name="IsExternal">Whether the class is not a Tailwind class (e.g. it lacks the configured prefix) and must be kept as-is.</param>
public sealed record ParsedClassName(
    IReadOnlyList<string> Modifiers,
    bool HasImportantModifier,
    string BaseClassName,
    int? MaybePostfixModifierPosition,
    bool IsExternal = false
);

/// <summary>Argument of <see cref="TailoredConfig.ExperimentalParseClassName"/>.</summary>
/// <param name="ClassName">The class name to parse.</param>
/// <param name="ParseClassName">The parser that would run without the hook.</param>
public sealed record ExperimentalParseClassNameParam(
    string ClassName,
    Func<string, ParsedClassName> ParseClassName
);

internal static class ClassNameParser
{
    internal const char ImportantModifier = '!';
    private const char ModifierSeparator = ':';

    internal static Func<string, ParsedClassName> Create(TailoredConfig config)
    {
        Func<string, ParsedClassName> parse = Parse;

        if (!string.IsNullOrEmpty(config.Prefix))
        {
            var fullPrefix = config.Prefix + ModifierSeparator;
            var inner = parse;
            parse = className =>
                className.StartsWith(fullPrefix, StringComparison.Ordinal)
                    ? inner(className[fullPrefix.Length..])
                    : new ParsedClassName([], false, className, null, true);
        }

        if (config.ExperimentalParseClassName is { } experimental)
        {
            var inner = parse;
            parse = className =>
                experimental(new ExperimentalParseClassNameParam(className, inner));
        }

        return parse;
    }

    // Inspired by Tailwind's splitAtTopLevelOnly: ':' and '/' count only outside [] and ().
    private static ParsedClassName Parse(string className)
    {
        List<string>? modifiers = null;
        var bracketDepth = 0;
        var parenDepth = 0;
        var modifierStart = 0;
        int? postfixModifierPosition = null;

        var len = className.Length;
        for (var index = 0; index < len; index++)
        {
            var c = className[index];

            if (bracketDepth == 0 && parenDepth == 0)
            {
                if (c == ModifierSeparator)
                {
                    (modifiers ??= []).Add(className[modifierStart..index]);
                    modifierStart = index + 1;
                    continue;
                }

                if (c == '/')
                {
                    postfixModifierPosition = index;
                    continue;
                }
            }

            switch (c)
            {
                case '[':
                    bracketDepth++;
                    break;
                case ']':
                    bracketDepth--;
                    break;
                case '(':
                    parenDepth++;
                    break;
                case ')':
                    parenDepth--;
                    break;
                case '\\':
                    index++;
                    break;
                case '"' or '\'':
                    // Quoted delimiters neither nest nor separate modifiers.
                    while (++index < len)
                    {
                        var quoted = className[index];
                        if (quoted == '\\')
                        {
                            index++;
                        }
                        else if (quoted == c)
                        {
                            break;
                        }
                    }

                    break;
            }
        }

        var withImportant = modifiers is null ? className : className[modifierStart..];
        var baseClassName = withImportant;
        var hasImportant = false;
        var importantOffset = 0;

        if (withImportant.EndsWith(ImportantModifier))
        {
            baseClassName = withImportant[..^1];
            hasImportant = true;
        }
        else if (withImportant.StartsWith(ImportantModifier))
        {
            // Tailwind CSS v3 put the important modifier first; still supported.
            baseClassName = withImportant[1..];
            hasImportant = true;
            importantOffset = 1;
        }

        // Upstream treats position 0 as "no postfix" (it is falsy in JavaScript).
        int? maybePostfix =
            postfixModifierPosition is > 0 and var p && p > modifierStart
                ? p - modifierStart - importantOffset
                : null;

        return new ParsedClassName(
            (IReadOnlyList<string>?)modifiers ?? [],
            hasImportant,
            baseClassName,
            maybePostfix
        );
    }
}
