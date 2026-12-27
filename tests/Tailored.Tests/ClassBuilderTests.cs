namespace Tailored.Tests;

public class ClassBuilderTests
{
    private static readonly Tailor Tw = Tailor.Extend(e => e.Prefix = "tw");

    [Test]
    public async Task Empty_build_is_null()
    {
        await Assert.That(new ClassBuilder().Build()).IsNull();
        await Assert
            .That(new ClassBuilder("  ").AddClass(null).AddClass("").AddOverride(" ").Build())
            .IsNull();
        await Assert.That(new ClassBuilder().ToString()).IsEqualTo("");
    }

    [Test]
    public async Task Base_classes_are_joined_verbatim()
    {
        var classes = new ClassBuilder(Tw, "tw:relative")
            .AddClass(" tw:bg-[var(--ds-foo)] ")
            .AddClass("tw:p-1 tw:p-2")
            .Build();
        await Assert.That(classes).IsEqualTo("tw:relative tw:bg-[var(--ds-foo)] tw:p-1 tw:p-2");
    }

    [Test]
    public async Task Conditions()
    {
        var calls = 0;
        var classes = new ClassBuilder("a")
            .AddClass("b", true)
            .AddClass("c", false)
            .AddClass("d", () =>
            {
                calls++;
                return true;
            })
            .AddClass("e", () => false)
            .AddOverride("f", false)
            .AddOverride("g", () => false)
            .AddOverride("h", () => true)
            .Build();

        await Assert.That(classes).IsEqualTo("a b d h");
        await Assert.That(calls).IsEqualTo(1);
    }

    [Test]
    public async Task Override_beats_conflicting_base_class()
    {
        var classes = new ClassBuilder(Tw, "tw:rounded tw:px-4 tw:py-2 tw:bg-blue-600")
            .AddOverride("tw:px-0 tw:bg-red-600")
            .Build();

        await Assert.That(classes).IsEqualTo("tw:rounded tw:py-2 tw:px-0 tw:bg-red-600");
    }

    [Test]
    public async Task Later_override_beats_earlier_override()
    {
        var classes = new ClassBuilder(Tw, "tw:px-4")
            .AddOverride("tw:px-1")
            .AddOverride("tw:px-2")
            .Build();
        await Assert.That(classes).IsEqualTo("tw:px-2");
    }

    [Test]
    public async Task Overrides_alone()
    {
        await Assert.That(new ClassBuilder().AddOverride("p-1 p-2").Build()).IsEqualTo("p-2");
    }

    [Test]
    public async Task Unprefixed_classes_are_never_merged_by_a_prefixed_merger()
    {
        var classes = new ClassBuilder(Tw, "tw:px-4 my-own-class")
            .AddOverride("tw:px-0 px-2")
            .Build();
        await Assert.That(classes).IsEqualTo("my-own-class tw:px-0 px-2");
    }

    [Test]
    public async Task Default_merger_is_used_without_one()
    {
        await Assert.That(new ClassBuilder("px-4").AddOverride("px-0").Build()).IsEqualTo("px-0");
    }

    [Test]
    public async Task Null_merger_throws()
    {
        await Assert.That(() => new ClassBuilder(null!, "p-1")).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task Exact_duplicates_collapse_keeping_the_first()
    {
        // The override layer re-adds "card"; the builder drops the second copy.
        await Assert
            .That(new ClassBuilder("card p-4").AddOverride("card p-0 mx-2").Build())
            .IsEqualTo("card p-0 mx-2");
        await Assert.That(new ClassBuilder("a b a c").Build()).IsEqualTo("a b c");
    }

    [Test]
    public async Task Merge_base_classes_opt_in()
    {
        await Assert.That(new ClassBuilder("p-1 p-2").Build()).IsEqualTo("p-1 p-2");
        await Assert.That(new ClassBuilder("p-1 p-2").MergeBaseClasses().Build()).IsEqualTo("p-2");
        await Assert
            .That(new ClassBuilder("p-1").MergeBaseClasses().AddOverride("px-3 p-2").Build())
            .IsEqualTo("p-2");
    }
}
