namespace Tailored.Tests;

/// <summary>
/// Pins for the diagnostics API (docs/superpowers/specs/2026-12-08-explain-check-design.md):
/// trace shape, the Explain-over-Merge equivalence contract, base asymmetry, and the two
/// Check finding classes with their deliberately conservative abstentions.
/// </summary>
public class ExplainCheckTests
{
    private static Tailor PadLibrary()
    {
        return Tailor.Extend(config =>
        {
            config.ClassGroups["p"] =
            [
                .. config.ClassGroups["p"],
                new ClassObject { ["pad"] = ["xs", "md", "lg"] },
            ];
            return config;
        });
    }

    [Test]
    public async Task Explain_Reports_Which_Later_Class_Evicted_Which()
    {
        var outcome = PadLibrary().Explain("px-2 pad-md");
        await Assert.That(outcome.Result).IsEqualTo("pad-md");
        await Assert
            .That(outcome.Decisions)
            .IsEquivalentTo([
                new MergeDecision("px-2", "px", false, "pad-md"),
                new MergeDecision("pad-md", "p", true, null),
            ]);
    }

    [Test]
    public async Task Explain_Keeps_Unknown_With_Null_Group()
    {
        var outcome = PadLibrary().Explain("hover:btn-primary");
        await Assert.That(outcome.Decisions[0].ClassGroupId).IsNull();
        await Assert.That(outcome.Decisions[0].Kept).IsTrue();
        await Assert.That(outcome.Decisions[0].EvictedBy).IsNull();
    }

    [Test]
    public async Task Explain_Result_Matches_Merge()
    {
        var tailor = PadLibrary();
        string[] samples =
        [
            "p-1 p-2",
            "hover:text-sm focus:hover:text-lg",
            "px-2 pad-md",
            "text-[#fff] p-0! mt-1",
            "rounded px-4 py-2 bg-blue-600 pad-lg px-1",
            "",
        ];
        foreach (var sample in samples)
        {
            await Assert.That(tailor.Explain(sample).Result).IsEqualTo(tailor.Merge(sample));
        }
    }

    [Test]
    public async Task ExplainOver_Base_Is_Evicted_But_Never_Evicts()
    {
        var outcome = PadLibrary().ExplainOver("pt-1 px-2", "pad-md");
        await Assert.That(outcome.Result).IsEqualTo("pad-md");
        await Assert
            .That(outcome.Decisions)
            .IsEquivalentTo([
                new MergeDecision("pt-1", "pt", false, "pad-md"),
                new MergeDecision("px-2", "px", false, "pad-md"),
                new MergeDecision("pad-md", "p", true, null),
            ]);
    }

    [Test]
    public async Task ExplainOver_Results_Match_MergeOver()
    {
        var tailor = PadLibrary();
        await Assert
            .That(tailor.ExplainOver("p-2", "px-4 p-3").Result)
            .IsEqualTo(tailor.MergeOver("p-2", "px-4 p-3"));
        await Assert
            .That(tailor.ExplainOver("text-lg px-2", "pad-md text-sm").Result)
            .IsEqualTo(tailor.MergeOver("text-lg px-2", "pad-md text-sm"));
    }

    [Test]
    public async Task Check_Flags_Unregistered_Variant_Of_Known_Family()
    {
        var report = PadLibrary().Check("pad-sm");
        await Assert.That(report.Findings).Count().IsEqualTo(1);
        await Assert.That(report.Findings[0].ClassName).IsEqualTo("pad-sm");
        await Assert.That(report.Findings[0].Reason).Contains("pad");
        await Assert.That(report.Findings[0].Reason).Contains("sm");
    }

    [Test]
    public async Task Check_Flags_Classes_The_Current_Config_Unknows_But_Defaults_Know()
    {
        var replaced = Tailor.Extend(config =>
        {
            config.ClassGroups["p"] = [new ClassObject { ["pad"] = ["md"] }];
            return config;
        });
        var report = replaced.Check("p-4", "px-2");
        await Assert.That(report.Findings).Count().IsEqualTo(1);
        await Assert.That(report.Findings[0].ClassName).IsEqualTo("p-4");
        await Assert.That(report.Findings[0].Reason).Contains("p");
    }

    [Test]
    public async Task Check_Abstains_Where_It_Cannot_Be_Sure()
    {
        // validator/theme-driven variant lists cannot be enumerated as literals - no opinion.
        await Assert.That(Tailor.Default.Check("text-anything").IsClean).IsTrue();
        await Assert.That(PadLibrary().Check("pad-md", "px-2", "hover:p-4").IsClean).IsTrue();
    }
}
