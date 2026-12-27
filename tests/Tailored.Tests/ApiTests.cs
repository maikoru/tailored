namespace Tailored.Tests;

public class ApiTests
{
    private static readonly Tailor Merger = Tailor.Default;

    [Test]
    public async Task Readme_example()
    {
        await Assert
            .That(Merger.Merge("px-2 py-1 bg-red hover:bg-dark-red", "p-3 bg-[#B91C1C]"))
            .IsEqualTo("hover:bg-dark-red p-3 bg-[#B91C1C]");
    }

    [Test]
    public async Task Readme_configuration_example()
    {
        var merger = Tailor.Extend(e =>
        {
            e.Prefix = "tw";
            e.Extend.Theme["text"] = ["body", "headline"];
            e.Extend.ClassGroups["glow"] =
            [
                new ClassObject { ["glow"] = ["none", Validators.IsNumber] },
            ];
            e.Extend.ConflictingClassGroups["glow"] = ["shadow"];
            e.Override.ClassGroups["shadow"] = ["shadow-soft", "shadow-hard"];
        });

        await Assert
            .That(merger.Merge("tw:text-body tw:text-headline"))
            .IsEqualTo("tw:text-headline");
        await Assert
            .That(merger.Merge("tw:text-body tw:text-red-500"))
            .IsEqualTo("tw:text-body tw:text-red-500");
        await Assert.That(merger.Merge("tw:shadow-soft tw:glow-2")).IsEqualTo("tw:glow-2");
        await Assert
            .That(merger.Merge("tw:shadow-soft tw:shadow-hard"))
            .IsEqualTo("tw:shadow-hard");
    }

    [Test]
    public async Task Null_and_empty_arguments_are_skipped()
    {
        await Assert.That(Merger.Merge(null, "", "p-2", null, "p-4")).IsEqualTo("p-4");
        await Assert.That(Merger.Merge((string?)null)).IsEqualTo("");
        await Assert.That(Merger.Merge("")).IsEqualTo("");
    }

    [Test]
    public async Task Whitespace_is_normalized()
    {
        await Assert.That(Merger.Merge("  p-2 \n\t p-4  ")).IsEqualTo("p-4");
        await Assert.That(Merger.Merge("foo bar")).IsEqualTo("foo bar");
    }

    [Test]
    public async Task Wonky_inputs_do_not_throw()
    {
        string[] inputs =
        [
            "-:-:-:::---h-",
            "[",
            "]",
            "[]",
            "(",
            "!",
            "!!",
            "/",
            "a/",
            "/a",
            ":",
            "-",
            "--",
            "[:]",
            "['\"]",
            "\\",
            "\"",
            "p-[calc(1px",
        ];
        foreach (var input in inputs)
        {
            await Assert.That(Merger.Merge(input, input)).IsNotNull();
            await Assert.That(Merger.MergeOver(input, input)).IsNotNull();
        }
    }

    [Test]
    public async Task MergeOver_keeps_base_classes_as_written()
    {
        // Merge would collapse the base's own p-1 p-2; MergeOver leaves the base alone.
        await Assert.That(Merger.MergeOver("p-1 p-2 m-1", "m-4")).IsEqualTo("p-1 p-2 m-4");
        await Assert.That(Merger.Merge("p-1 p-2 m-1", "m-4")).IsEqualTo("p-2 m-4");
    }

    [Test]
    public async Task MergeOver_override_removes_conflicting_base_classes()
    {
        await Assert
            .That(Merger.MergeOver("rounded px-4 py-2 bg-blue-600 text-white", "px-0 bg-red-600"))
            .IsEqualTo("rounded py-2 text-white px-0 bg-red-600");
        await Assert.That(Merger.MergeOver("px-4 py-2", "p-0")).IsEqualTo("p-0");
        await Assert.That(Merger.MergeOver("p-4", "px-0")).IsEqualTo("p-4 px-0");
        await Assert.That(Merger.MergeOver("p-4 hover:p-2", "p-0")).IsEqualTo("hover:p-2 p-0");
    }

    [Test]
    public async Task MergeOver_merges_overrides_against_each_other()
    {
        await Assert.That(Merger.MergeOver("p-4", "p-1 p-2")).IsEqualTo("p-2");
        await Assert.That(Merger.MergeOver("", "p-1 p-2")).IsEqualTo("p-2");
        await Assert.That(Merger.MergeOver(null, null)).IsEqualTo("");
        await Assert.That(Merger.MergeOver(" p-1 p-2 ", "  ")).IsEqualTo("p-1 p-2");
    }

    [Test]
    public async Task MergeOver_cache_does_not_mix_up_lists()
    {
        // Same concatenation, different split between base and overrides.
        await Assert.That(Merger.MergeOver("p-1", "p-2 m-1")).IsEqualTo("p-2 m-1");
        await Assert.That(Merger.MergeOver("p-1 p-2", "m-1")).IsEqualTo("p-1 p-2 m-1");
    }

    [Test]
    public async Task Cache_is_bounded()
    {
        var merge = Tailor.Extend(e => e.CacheSize = 10);
        for (var i = 0; i < 100; i++)
        {
            merge.Merge($"p-{i} p-{i + 1}");
            merge.MergeOver($"p-{i}", $"p-{i + 1}");
        }

        await Assert.That(merge.CachedEntryCount).IsLessThanOrEqualTo(44);
    }

    [Test]
    public async Task Cache_disabled_still_merges()
    {
        var merge = Tailor.Extend(e => e.CacheSize = 0);
        await Assert.That(merge.Merge("p-1 p-2")).IsEqualTo("p-2");
        await Assert.That(merge.MergeOver("p-1", "p-2")).IsEqualTo("p-2");
        await Assert.That(merge.CachedEntryCount).IsEqualTo(0);
    }

    [Test]
    public async Task Concurrent_merges_agree()
    {
        var merge = Tailor.Extend(e => e.CacheSize = 16);
        var results = new string[2000];
        Parallel.For(0, results.Length, i =>
            results[i] = merge.MergeOver($"p-{i % 50} hover:p-1", $"p-{(i % 50) + 1}")
        );

        for (var i = 0; i < results.Length; i++)
        {
            await Assert.That(results[i]).IsEqualTo($"hover:p-1 p-{(i % 50) + 1}");
        }
    }

    [Test]
    public async Task Internal_join_flattens_like_twJoin()
    {
        await Assert
            .That(TwJoin.Join("a", new object?[] { "b", null, false, new[] { "c" } }))
            .IsEqualTo("a b c");
    }
}
