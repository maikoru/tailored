using System.Globalization;
using BenchmarkDotNet.Attributes;
using Tailored;

namespace Tailored.Benchmarks;

/// <summary>
/// The claims the README makes about performance. The interesting comparison is always
/// first use (cache miss, full parse) versus steady state (cache hit), because a Blazor
/// app renders the same class lists thousands of times.
/// </summary>
[MemoryDiagnoser]
public class MergeBenchmarks
{
    private const string Typical = "rounded px-4 py-2 bg-blue-600 text-white hover:bg-blue-700";
    private const string Override = "px-0 bg-red-600";

    private string[] _coldInputs = [];

    [GlobalSetup]
    public void Setup()
    {
        _coldInputs = new string[50_000];
        for (var i = 0; i < _coldInputs.Length; i++)
        {
            _coldInputs[i] = $"{Typical} m-{i % 600}";
        }
    }

    [Benchmark(Baseline = true)]
    public string Merge_warm() => Tailor.Default.Merge(Typical, Override);

    [Benchmark]
    public string Merge_cold()
    {
        var sum = 0;
        foreach (var input in _coldInputs)
        {
            sum += Tailor.Default.Merge(input).Length;
        }

        return sum.ToString(CultureInfo.InvariantCulture);
    }

    [Benchmark]
    public string MergeOver_warm() => Tailor.Default.MergeOver(Typical, Override);

    [Benchmark]
    public string? ClassBuilder_component_render()
    {
        return new ClassBuilder(Typical)
            .AddClass("opacity-50 pointer-events-none", when: false)
            .AddOverride(Override)
            .Build();
    }

    [Benchmark]
    public string Merge_large_list_cold()
    {
        var classes = string.Join(
            ' ',
            Enumerable.Range(1, 200).Select(i => $"m-{i} hover:mx-{i} text-[{i}px]")
        );
        var sum = 0;
        for (var i = 0; i < 20; i++)
        {
            // A distinct p-{i} keeps every call a cache miss; the 200 classes are really parsed.
            sum += Tailor.Default.Merge($"{classes} p-{i}", "m-999").Length;
        }

        return sum.ToString(CultureInfo.InvariantCulture);
    }
}
