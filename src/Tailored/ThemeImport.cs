using System.Text;
using System.Text.RegularExpressions;

namespace Tailored;

/// <summary>
/// Narrows a <see cref="ConfigExtension"/> to the theme scales your Tailwind CSS actually defines,
/// by reading <c>@theme</c> declarations: <c>--color-brand: …</c> becomes the literal <c>brand</c>
/// in the <c>color</c> scale, and so on.
/// </summary>
/// <remarks>
/// <para>
/// The default config classifies utilities permissively — any <c>text-&lt;number&gt;xl</c> is a
/// font size, any <c>--&lt;ns&gt;-&lt;name&gt;</c> pattern can match. Replacing a namespace's scale
/// with its real keys makes the engine strict for that namespace: classes that merely look like
/// utilities of it are no longer recognized, so they stop merging against each other and are
/// treated as your own CSS.
/// </para>
/// <para>
/// Namespaces without any imported key keep the permissive default; scalar definitions such as
/// <c>--spacing</c> define no keys and are skipped, so dynamic spacing like <c>p-4</c> keeps
/// working. Import runs at configuration time — it uses the variable <em>names</em>, never the CSS
/// values.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// Tailor.Extend(e => ThemeImport.ApplyTo(e, File.ReadAllText("app.css")));
/// </code>
/// </example>
public static class ThemeImport
{
    // Longest first: --font-weight-bold is font-weight "bold", never font "weight-bold".
    private static readonly string[] Namespaces =
    [
        "inset-shadow",
        "text-shadow",
        "drop-shadow",
        "font-weight",
        "perspective",
        "breakpoint",
        "container",
        "tracking",
        "spacing",
        "leading",
        "animate",
        "shadow",
        "radius",
        "aspect",
        "color",
        "blur",
        "ease",
        "font",
        "text",
    ];

    private static readonly Regex ThemeBlock = new(
        @"@theme\b[^{]*\{",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5)
    );
    private static readonly Regex Variable = new(
        @"--([a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*)\s*:",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5)
    );
    private static readonly Regex Comments = new(
        @"/\*[\s\S]*?\*/",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(5)
    );

    /// <summary>
    /// Applies the <c>@theme</c> namespaces found in <paramref name="tailwindCss"/> to the
    /// extension's <see cref="ConfigExtension.Override"/> theme, replacing each present namespace's scale.
    /// </summary>
    /// <param name="extension">The extension to fill.</param>
    /// <param name="tailwindCss">The CSS source, typically your Tailwind entry file.</param>
    /// <returns>The extension, for chaining.</returns>
    public static ConfigExtension ApplyTo(ConfigExtension extension, string tailwindCss)
    {
        ArgumentNullException.ThrowIfNull(extension);
        ArgumentNullException.ThrowIfNull(tailwindCss);

        foreach (var (namespaceName, keys) in Parse(tailwindCss))
        {
            extension.Override.Theme[namespaceName] = keys;
        }

        return extension;
    }

    private static IEnumerable<(string Namespace, List<ClassDefinition> Keys)> Parse(string css)
    {
        var withoutComments = Comments.Replace(css, " ");
        foreach (Match open in ThemeBlock.Matches(withoutComments))
        {
            var body = ExtractBracedBlock(withoutComments, open.Index + open.Length - 1);
            var byNamespace = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (Match variable in Variable.Matches(body))
            {
                if (!TryMapKey(variable.Groups[1].Value, out var ns, out var key))
                {
                    continue;
                }

                if (!byNamespace.TryGetValue(ns, out var keys))
                {
                    byNamespace[ns] = keys = [];
                }

                if (!keys.Contains(key, StringComparer.Ordinal))
                {
                    keys.Add(key);
                }
            }

            foreach (var (ns, keys) in byNamespace)
            {
                List<ClassDefinition> definitions = [.. keys];
                yield return (ns, definitions);
            }
        }
    }

    // "color-brand-500" → ns "color", key "brand-500". A bare "--spacing" defines no key: it is the
    // scalar spacing, and dynamic spacing must keep working, so it maps to nothing.
    private static bool TryMapKey(string name, out string ns, out string key)
    {
        foreach (var candidate in Namespaces)
        {
            if (
                name.Length > candidate.Length + 1
                && name.StartsWith(candidate, StringComparison.Ordinal)
                && name[candidate.Length] == '-'
            )
            {
                ns = candidate;
                key = name[(candidate.Length + 1)..];
                return true;
            }
        }

        ns = string.Empty;
        key = string.Empty;
        return false;
    }

    // Content between the '{' at openBrace and its matching '}'. Comments are already removed, so
    // braces in the source are only the at-rule's own nesting.
    private static string ExtractBracedBlock(string text, int openBrace)
    {
        var depth = 0;
        var start = openBrace + 1;
        for (var i = openBrace; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                depth++;
            }
            else if (text[i] == '}' && --depth == 0)
            {
                return text[start..i];
            }
        }

        return text[start..];
    }
}
