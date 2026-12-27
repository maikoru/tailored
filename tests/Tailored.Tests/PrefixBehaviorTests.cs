namespace Tailored.Tests;

/// <summary>
/// The two supported worlds, end to end: Tailwind with no prefix (the default) and Tailwind
/// configured with a prefix. With a prefix, only prefixed classes compete; everything else is
/// external CSS — kept as written, never merged, never a conflict.
/// </summary>
public class PrefixBehaviorTests
{
    private static readonly Tailor Plain = Tailor.Default;
    private static readonly Tailor Prefixed = Tailor.Extend(e => e.Prefix = "tw");

    [Test]
    public async Task No_prefix_world()
    {
        await Assert.That(Plain.Merge("p-3 p-2")).IsEqualTo("p-2");

        // Unconfigured "tw:p-1" is not external — it reads as an unknown variant of p-1,
        // so prefixed-looking classes still compete with each other, just not with bare ones.
        await Assert.That(Plain.Merge("tw:p-3 tw:p-2")).IsEqualTo("tw:p-2");
        await Assert.That(Plain.Merge("tw:p-1 p-2")).IsEqualTo("tw:p-1 p-2");
    }

    [Test]
    public async Task Prefix_world_splits_Tailwind_from_own_CSS()
    {
        await Assert.That(Prefixed.Merge("tw:p-3 tw:p-2")).IsEqualTo("tw:p-2");

        // Without the prefix, even conflicting classes live in separate worlds.
        await Assert.That(Prefixed.Merge("p-3 p-2")).IsEqualTo("p-3 p-2");
        await Assert.That(Prefixed.Merge("tw:p-3 p-2")).IsEqualTo("tw:p-3 p-2");

        // Unknown after the prefix: kept as written.
        await Assert.That(Prefixed.Merge("tw:card")).IsEqualTo("tw:card");

        // Near-miss prefixes stay external.
        await Assert.That(Prefixed.Merge("tw:p-3 twx:p-2")).IsEqualTo("tw:p-3 twx:p-2");
    }

    [Test]
    public async Task Everything_the_engine_does_works_under_the_prefix()
    {
        // Variants and their order.
        await Assert.That(Prefixed.Merge("tw:hover:p-1 tw:hover:p-2")).IsEqualTo("tw:hover:p-2");
        await Assert
            .That(Prefixed.Merge("tw:hover:p-1 tw:focus:p-1"))
            .IsEqualTo("tw:hover:p-1 tw:focus:p-1");

        // Important classes only conflict with the same important state...
        await Assert.That(Prefixed.Merge("tw:p-1! tw:p-2!")).IsEqualTo("tw:p-2!");
        await Assert.That(Prefixed.Merge("tw:p-1! tw:p-2")).IsEqualTo("tw:p-1! tw:p-2");

        // ...and legacy v3 syntax (after the prefix) is the same conflict key as v4 syntax.
        await Assert.That(Prefixed.Merge("tw:!p-1 tw:p-2!")).IsEqualTo("tw:p-2!");

        // Wrong-side important does NOT count as Tailwind: the prefix must come first.
        await Assert.That(Prefixed.Merge("tw:p-1 !tw:p-2")).IsEqualTo("tw:p-1 !tw:p-2");

        // Arbitrary values, postfix modifiers, shorthand conflicts.
        await Assert.That(Prefixed.Merge("tw:p-[3px] tw:p-4")).IsEqualTo("tw:p-4");
        await Assert
            .That(Prefixed.Merge("tw:bg-black/50 tw:bg-black/75"))
            .IsEqualTo("tw:bg-black/75");
        await Assert.That(Prefixed.Merge("tw:p-3 tw:px-0")).IsEqualTo("tw:p-3 tw:px-0");
        await Assert.That(Prefixed.Merge("tw:px-4 tw:p-0")).IsEqualTo("tw:p-0");
    }

    [Test]
    public async Task Builder_in_a_prefix_world()
    {
        var classes = new ClassBuilder(Prefixed, "tw:rounded tw:px-4 tw:bg-blue-600")
            .AddOverride("tw:px-0 tw:bg-red-600")
            .Build();
        await Assert.That(classes).IsEqualTo("tw:rounded tw:px-0 tw:bg-red-600");

        // The gotcha: an unprefixed consumer override cannot reach prefixed bases — it is
        // external CSS, both classes survive, and the stylesheet decides. Consumers must use
        // the prefix to override.
        var noPrefixOverride = new ClassBuilder(Prefixed, "tw:rounded tw:px-4")
            .AddOverride("px-0")
            .Build();
        await Assert.That(noPrefixOverride).IsEqualTo("tw:rounded tw:px-4 px-0");

        // Builder-level dedup and the prefix are orthogonal; external classes still collapse.
        var deduped = new ClassBuilder(Prefixed, "card tw:rounded")
            .AddOverride("card tw:px-0")
            .Build();
        await Assert.That(deduped).IsEqualTo("card tw:rounded tw:px-0");
    }

    [Test]
    public async Task Empty_prefix_behaves_as_none()
    {
        var merger = Tailor.Extend(e => e.Prefix = "");
        await Assert.That(merger.Merge("p-3 p-2")).IsEqualTo("p-2");
    }
}
