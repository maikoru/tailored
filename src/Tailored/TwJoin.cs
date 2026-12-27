// Ported from tailwind-merge tw-join.ts, itself based on clsx (MIT, Copyright (c) Luke Edwards); see THIRD-PARTY-NOTICES.md.

using System.Collections;
using System.Text;

namespace Tailored;

/// <summary>
/// Joins class lists into one string without resolving conflicts. Use it where you know
/// there are none; it is cheaper than <see cref="Tailor.Merge(ReadOnlySpan{string?})"/>.
/// </summary>
internal static class TwJoin
{
    /// <summary>Joins the non-empty class lists with single spaces.</summary>
    /// <param name="classLists">Class lists; null and empty entries are skipped.</param>
    /// <returns>The joined class string.</returns>
    internal static string Join(params ReadOnlySpan<string?> classLists)
    {
        if (classLists.Length == 1)
        {
            return classLists[0] ?? string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var classList in classLists)
        {
            Append(builder, classList);
        }

        return builder.ToString();
    }

    /// <summary>Joins the non-empty class lists with single spaces.</summary>
    /// <param name="classLists">Class lists; null and empty entries are skipped.</param>
    /// <returns>The joined class string.</returns>
    internal static string Join(IEnumerable<string?> classLists)
    {
        ArgumentNullException.ThrowIfNull(classLists);
        var builder = new StringBuilder();
        foreach (var classList in classLists)
        {
            Append(builder, classList);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Joins class values with single spaces, like upstream's <c>twJoin</c>: strings are used as-is,
    /// sequences are flattened recursively, and anything else (null, <see langword="false"/>, numbers) is skipped.
    /// </summary>
    /// <param name="classValues">Class values.</param>
    /// <returns>The joined class string.</returns>
    internal static string Join(params object?[] classValues)
    {
        ArgumentNullException.ThrowIfNull(classValues);
        var builder = new StringBuilder();
        AppendValues(builder, classValues);
        return builder.ToString();
    }

    private static void AppendValues(StringBuilder builder, IEnumerable values)
    {
        foreach (var value in values)
        {
            switch (value)
            {
                case string s:
                    Append(builder, s);
                    break;
                case IEnumerable nested:
                    AppendValues(builder, nested);
                    break;
            }
        }
    }

    private static void Append(StringBuilder builder, string? classList)
    {
        if (string.IsNullOrEmpty(classList))
        {
            return;
        }

        if (builder.Length > 0)
        {
            builder.Append(' ');
        }

        builder.Append(classList);
    }
}
