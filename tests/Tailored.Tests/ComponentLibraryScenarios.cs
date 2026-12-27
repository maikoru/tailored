namespace Tailored.Tests;

/// <summary>
/// Scenarios for docs/component-library.md: a component library registering its own
/// spacing families into the engine's padding group, and the eviction rules adopters
/// must be able to rely on. These assertions are the guide's worked examples.
/// </summary>
public class ComponentLibraryScenarios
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
    public async Task Later_padding_family_evicts_earlier_axis_classes()
    {
        await Assert.That(PadLibrary().Merge("px-2 pad-md")).IsEqualTo("pad-md");
    }

    [Test]
    public async Task Axis_class_does_not_evict_earlier_padding_family()
    {
        await Assert.That(PadLibrary().Merge("pad-md px-4")).IsEqualTo("pad-md px-4");
    }

    [Test]
    public async Task Same_family_last_value_wins()
    {
        await Assert.That(PadLibrary().Merge("pad-md pad-lg")).IsEqualTo("pad-lg");
    }

    [Test]
    public async Task Padding_family_evicts_only_axes_before_it()
    {
        await Assert.That(PadLibrary().Merge("pt-1 pad-md pb-2")).IsEqualTo("pad-md pb-2");
    }

    [Test]
    public async Task Axis_siblings_coexist()
    {
        await Assert.That(PadLibrary().Merge("px-4 py-2")).IsEqualTo("px-4 py-2");
    }

    [Test]
    public async Task Unregistered_scale_value_passes_through_unknown()
    {
        await Assert.That(PadLibrary().Merge("pad-sm")).IsEqualTo("pad-sm");
        await Assert.That(PadLibrary().Merge("pad-md pad-sm")).IsEqualTo("pad-md pad-sm");
    }

    [Test]
    public async Task Replacing_the_group_instead_of_extending_breaks_tailwind_classes()
    {
        var replaced = Tailor.Extend(config =>
        {
            config.ClassGroups["p"] = [new ClassObject { ["pad"] = ["md"] }];
            return config;
        });
        // p-4 is no longer in any group: it neither wins nor is evicted - pass-through.
        await Assert.That(replaced.Merge("p-4 pad-md")).IsEqualTo("p-4 pad-md");
    }
}
