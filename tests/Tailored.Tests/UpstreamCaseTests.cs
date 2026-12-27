using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tailored.Tests;

/// <summary>
/// Every literal <c>expect(twMerge(...)).toBe(...)</c> assertion from tailwind-merge 3.7.1's test suite,
/// extracted by tools/port-tests/extract.mjs into Data/upstream-cases.json.
/// </summary>
public class UpstreamCaseTests
{
    public static IEnumerable<Func<UpstreamCase>> Cases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "upstream-cases.json");
        var cases = JsonNode.Parse(File.ReadAllText(path))!.AsArray();
        foreach (var node in cases)
        {
            var testCase = new UpstreamCase(
                node!["name"]!.GetValue<string>(),
                node["args"]!.AsArray().Select(ToClassValue).ToArray(),
                node["expected"]!.GetValue<string>()
            );
            yield return () => testCase;
        }
    }

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Matches_upstream(UpstreamCase testCase)
    {
        // Upstream passes nested arrays and falsy values; the internal joiner flattens them as twJoin does.
        await Assert
            .That(Tailor.Default.Merge(TwJoin.Join(testCase.Args)))
            .IsEqualTo(testCase.Expected);
    }

    [Test]
    public async Task All_cases_are_loaded()
    {
        await Assert.That(Cases().Count()).IsGreaterThan(350);
    }

    // JSON → twMerge argument: strings stay strings, arrays become nested object arrays,
    // null/false/0 become values the joiner skips.
    private static object? ToClassValue(JsonNode? node) =>
        node switch
        {
            null => null,
            JsonArray array => array.Select(ToClassValue).ToArray(),
            JsonValue value when value.GetValueKind() == JsonValueKind.String =>
                value.GetValue<string>(),
            JsonValue value
                when value.GetValueKind() is JsonValueKind.False or JsonValueKind.True =>
                value.GetValue<bool>(),
            JsonValue value => value.GetValue<double>(),
            _ => throw new InvalidOperationException($"Unsupported argument {node}"),
        };
}

public sealed record UpstreamCase(string Name, object?[] Args, string Expected)
{
    public override string ToString() => Name;
}
