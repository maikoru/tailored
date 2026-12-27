using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Tailored.Analyzers;

namespace Tailored.Tests;

/// <summary>
/// Runs Tailored.Analyzers' syntax analyzer over in-memory compilations and asserts exactly which
/// TLD diagnostics fire for given class strings.
/// </summary>
public class AnalyzerTests
{
    private static async Task<string[]> DiagnosticsFor(string classString)
    {
        var escaped = classString.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var source =
            "class Sample { void Method() { "
            + "var b = new ClassBuilder(\""
            + escaped
            + "\"); "
            + "Tailor.Merge(\""
            + escaped
            + "\"); } }";

        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => path.EndsWith(".dll", StringComparison.Ordinal))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();

        // Semantic errors are irrelevant: the analyzer works on syntax, and the API names match.
        var compilation = CSharpCompilation.Create(
            "analyzed",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
        );

        var analysis = compilation.WithAnalyzers(
            ImmutableArray.Create<DiagnosticAnalyzer>(new TailoredArbitraryValueAnalyzer())
        );
        var diagnostics = await analysis.GetAnalyzerDiagnosticsAsync();
        return
        [
            .. diagnostics
                .Where(diagnostic => diagnostic.Id.StartsWith("TLD", StringComparison.Ordinal))
                .Select(diagnostic => diagnostic.Id)
                .Distinct(StringComparer.Ordinal),
        ];
    }

    [Test]
    [Arguments("font-(--my-font-family)", "TLD0001")]
    [Arguments("font-(--font-display)", "TLD0001")]
    [Arguments("font-[family-name:var(--display)]", "")]
    [Arguments("font-(family-name:--display)", "")]
    [Arguments("font-[600]", "")]
    [Arguments("font-(--stroke-width)", "")]
    [Arguments("font-[bold]", "")]
    [Arguments("font-serif", "")]
    [Arguments("bg-[30%_30%]", "TLD0002")]
    [Arguments("bg-[top_20px]", "TLD0002")]
    [Arguments("bg-[position:30%_30%]", "")]
    [Arguments("bg-[size:cover]", "")]
    [Arguments("bg-[#B91C1C]", "")]
    [Arguments("bg-[url(a_b.png)]", "")]
    [Arguments("bg-linear-to-r", "")]
    [Arguments("text-lg rounded px-4", "")]
    public async Task Reports_only_ambiguous_arbitrary_values(string classString, string expected)
    {
        string[] expectedIds = expected.Length == 0 ? [] : [expected];
        var found = await DiagnosticsFor(classString);
        await Assert.That(found).IsEquivalentTo(expectedIds);
    }

    [Test]
    public async Task Reports_both_rules_in_one_string()
    {
        var found = await DiagnosticsFor("font-(--my-font-family) bg-[10px_20px] p-4");
        await Assert.That(found).IsEquivalentTo(["TLD0001", "TLD0002"]);
    }
}
