using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Tailored.Analyzers;

/// <summary>
/// Flags Tailwind arbitrary values whose meaning the engine (and Tailwind itself) must guess:
/// unlabeled <c>font-[...]</c>/<c>font-(...)</c> that looks like a font family is silently read as
/// a font weight, and multi-segment <c>bg-[...]</c> is ambiguous between background position and
/// size. Both have labels that make the intent explicit; see docs/limitations.md.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TailoredArbitraryValueAnalyzer : DiagnosticAnalyzer
{
    /// <summary>TLD0001: an unlabeled font arbitrary value that looks like a family.</summary>
    public const string FontFamilyRuleId = "TLD0001";

    /// <summary>TLD0002: an unlabeled, multi-segment background arbitrary value.</summary>
    public const string BackgroundAmbiguityRuleId = "TLD0002";

    private static readonly DiagnosticDescriptor FontFamilyRule = new(
        FontFamilyRuleId,
        "Ambiguous font arbitrary value",
        messageFormat: "'{0}' is read as a font weight; write a 'family-name:' label if it sets a font family",
        category: "Tailored",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Tailwind CSS and Tailored both default unlabeled font-[...]/font-(...) arbitrary values to font-weight. Values that look like family names (containing font, family, serif, sans or mono, or a quoted string) almost certainly intend font-family and need font-(family-name:...) or font-[family-name:...]."
    );

    private static readonly DiagnosticDescriptor BackgroundRule = new(
        BackgroundAmbiguityRuleId,
        "Ambiguous background arbitrary value",
        messageFormat: "'{0}' is ambiguous between background position and size; add a 'position:' or 'size:' label",
        category: "Tailored",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "bg-[...] with multiple underscore-separated segments is background-position or background-size; the engine cannot tell. Label it: bg-[position:30%_30%], bg-[size:cover]."
    );

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(FontFamilyRule, BackgroundRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            Check,
            SyntaxKind.InvocationExpression,
            SyntaxKind.ObjectCreationExpression
        );
    }

    // The APIs that take class strings. Matching is by name, like every syntax-only analyzer.
    private static readonly HashSet<string> MergeApiNames = new(StringComparer.Ordinal)
    {
        "Merge",
        "MergeOver",
        "AddClass",
        "AddOverride",
    };

    private static void Check(SyntaxNodeAnalysisContext context)
    {
        var arguments = context.Node switch
        {
            InvocationExpressionSyntax invocation when IsMergeCall(NameOf(invocation.Expression)) =>
                (IEnumerable<ArgumentSyntax>)invocation.ArgumentList.Arguments,
            ObjectCreationExpressionSyntax creation
                when creation.Type is IdentifierNameSyntax type
                    && string.Equals(
                        type.Identifier.Text,
                        "ClassBuilder",
                        StringComparison.Ordinal
                    ) => creation.ArgumentList?.Arguments ?? Enumerable.Empty<ArgumentSyntax>(),
            _ => null,
        };

        if (arguments is null)
        {
            return;
        }

        foreach (
            var literal in arguments
                .SelectMany(argument => argument.Expression.DescendantNodesAndSelf())
                .OfType<LiteralExpressionSyntax>()
        )
        {
            if (!literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                continue;
            }

            CheckClassString(context, literal);
        }
    }

    private static bool IsMergeCall(string? name) =>
        name is not null && MergeApiNames.Contains(name);

    private static string? NameOf(ExpressionSyntax expression) =>
        expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            _ => null,
        };

    private static void CheckClassString(
        SyntaxNodeAnalysisContext context,
        LiteralExpressionSyntax literal
    )
    {
        var tokens = literal.Token.ValueText.Split(
            [' ', '\t', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries
        );

        foreach (var token in tokens)
        {
            if (IsUnlabeledFontArbitrary(token))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(FontFamilyRule, literal.GetLocation(), token)
                );
            }
            else if (IsAmbiguousBackgroundArbitrary(token))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(BackgroundRule, literal.GetLocation(), token)
                );
            }
        }
    }

    // font-(...) or font-[...] without a "label:"; suspicious when the value does not read as a
    // weight (a number) and looks like a family instead.
    private static bool IsUnlabeledFontArbitrary(string token)
    {
        var inner = ArbitraryInner(token, "font-");
        if (inner is null || inner.IndexOf(':') >= 0 || IsPlainNumber(inner))
        {
            return false;
        }

        return inner.IndexOf('\'') >= 0 || inner.IndexOf('"') >= 0 || ContainsFamilyHint(inner);
    }

    // bg-[a_b] style: bracketed, unlabeled, multi-segment, and not a function call (colors/images).
    private static bool IsAmbiguousBackgroundArbitrary(string token)
    {
        var inner = ArbitraryInner(token, "bg-");
        return inner is not null
            && inner.IndexOf('_') >= 0
            && inner.IndexOf(':') < 0
            && inner.IndexOf('(') < 0;
    }

    private static string? ArbitraryInner(string token, string prefix)
    {
        if (
            !token.StartsWith(prefix, StringComparison.Ordinal)
            || token.Length <= prefix.Length + 2
        )
        {
            return null;
        }

        var opener = token[prefix.Length];
        if (opener != '[' && opener != '(')
        {
            return null;
        }

        var closer = opener == '[' ? ']' : ')';
        if (token[token.Length - 1] != closer)
        {
            return null;
        }

        return token.Substring(prefix.Length + 1, token.Length - prefix.Length - 2);
    }

    private static bool IsPlainNumber(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        foreach (var c in value)
        {
            var isDigit = c >= '0' && c <= '9';
            if (!isDigit && c is not ('.' or '-' or '+'))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ContainsFamilyHint(string value)
    {
        return new[] { "font", "family", "serif", "sans", "mono" }.Any(hint =>
            value.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0
        );
    }
}
