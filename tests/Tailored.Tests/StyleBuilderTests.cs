namespace Tailored.Tests;

public class StyleBuilderTests
{
    [Test]
    public async Task Empty_build_is_null()
    {
        await Assert.That(new StyleBuilder().Build()).IsNull();
        await Assert
            .That(
                new StyleBuilder(" ").AddStyle("width", (string?)null).AddStyle(" ", "1px").Build()
            )
            .IsNull();
        await Assert.That(new StyleBuilder().ToString()).IsEqualTo("");
    }

    [Test]
    public async Task Raw_declarations_get_a_trailing_semicolon()
    {
        var style = new StyleBuilder("color: red")
            .AddStyle(" margin: 0; ")
            .AddStyle("a: 1; b: 2")
            .Build();
        await Assert.That(style).IsEqualTo("color: red; margin: 0; a: 1; b: 2;");
    }

    [Test]
    public async Task Property_value_pairs()
    {
        var style = new StyleBuilder()
            .AddStyle("--gap", " 4px ")
            .AddStyle(" width ", "100%")
            .Build();
        await Assert.That(style).IsEqualTo("--gap: 4px; width: 100%;");
    }

    [Test]
    public async Task Conditions_and_lazy_values()
    {
        var computed = 0;
        string Compute()
        {
            computed++;
            return "2px";
        }

        var style = new StyleBuilder()
            .AddStyle("a", "1", true)
            .AddStyle("b", "1", false)
            .AddStyle("c", "1", () => true)
            .AddStyle("d", "1", () => false)
            .AddComputedStyle("e", Compute)
            .AddComputedStyle("f", Compute, false)
            .AddComputedStyle("g", Compute, () => false)
            .AddComputedStyle("h", Compute, () => true)
            .AddStyle("i: 1", true)
            .AddStyle("j: 1", false)
            .AddStyle("k: 1", () => true)
            .AddStyle("l: 1", () => false)
            .Build();

        await Assert.That(style).IsEqualTo("a: 1; c: 1; e: 2px; h: 2px; i: 1; k: 1;");
        await Assert.That(computed).IsEqualTo(2);
    }

    [Test]
    public async Task AppendOutput_GoldenCorpus()
    {
        await Assert.That(new StyleBuilder().Build()).IsNull();
        await Assert.That(new StyleBuilder().ToString()).IsEqualTo("");
        await Assert
            .That(
                new StyleBuilder("color: red")
                    .AddStyle(" margin: 0; ")
                    .AddStyle("a: 1; b: 2")
                    .Build()
            )
            .IsEqualTo("color: red; margin: 0; a: 1; b: 2;");
        await Assert
            .That(new StyleBuilder().AddStyle("width", " 10px ").Build())
            .IsEqualTo("width: 10px;");
        await Assert
            .That(new StyleBuilder().AddStyle("a: 1").AddStyle("b: 2").Build())
            .IsEqualTo("a: 1; b: 2;");
        await Assert
            .That(new StyleBuilder().AddStyle("background: url(\"a;b.png\")").Build())
            .IsEqualTo("background: url(\"a;b.png\");");
        await Assert.That(new StyleBuilder("color: red;").Build()).IsEqualTo("color: red;");
        await Assert
            .That(new StyleBuilder().AddStyle("x: 1;  y: 2").Build())
            .IsEqualTo("x: 1;  y: 2;");
    }

    [Test]
    public async Task Dedup_ShorthandLonghand_KeepsOrder()
    {
        var style = new StyleBuilder()
            .AddStyle("margin", "0")
            .AddStyle("margin-left", "5px")
            .AddStyle("margin", "10px")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("margin-left: 5px; margin: 10px;");
    }

    [Test]
    public async Task Dedup_ExactKeyLastWins_InPlace()
    {
        var style = new StyleBuilder()
            .AddStyle("a: 1; padding: 1px")
            .AddStyle("a", "2")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("padding: 1px; a: 2;");
    }

    [Test]
    public async Task Dedup_CustomProperties_CaseSensitive()
    {
        var style = new StyleBuilder()
            .AddStyle("--Gap", "1")
            .AddStyle("--gap", "2")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("--Gap: 1; --gap: 2;");
    }

    [Test]
    public async Task Dedup_PropertyNames_CaseInsensitive()
    {
        var style = new StyleBuilder()
            .AddStyle("WIDTH", "1")
            .AddStyle("width", "2")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("width: 2;");
    }

    [Test]
    public async Task Dedup_ParenthesizedValues_NotSplit()
    {
        var style = new StyleBuilder()
            .AddStyle("background: url(\"a;b\")")
            .AddStyle("color", "red")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("background: url(\"a;b\"); color: red;");
    }

    [Test]
    public async Task Dedup_OpaqueFragments_KeptAndNeverMerged()
    {
        var style = new StyleBuilder()
            .AddStyle("a: 1;opaque")
            .AddStyle("a", "2")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("opaque; a: 2;");
    }

    [Test]
    public async Task Dedup_Empty_StillNullAndEmptyString()
    {
        var style = new StyleBuilder().DedupByProperty();
        await Assert.That(style.Build()).IsNull();
        await Assert.That(style.ToString()).IsEqualTo("");
    }

    [Test]
    public async Task Dedup_ToStringMatchesBuild()
    {
        var style = new StyleBuilder().AddStyle("a", "1").AddStyle("a", "2").DedupByProperty();
        await Assert.That(style.ToString()).IsEqualTo(style.Build());
        await Assert.That(style.ToString()).IsEqualTo("a: 2;");
    }

    [Test]
    public async Task Dedup_FlagPositionIndependent()
    {
        var first = new StyleBuilder()
            .DedupByProperty()
            .AddStyle("a", "1")
            .AddStyle("a", "2")
            .Build();
        var last = new StyleBuilder()
            .AddStyle("a", "1")
            .AddStyle("a", "2")
            .DedupByProperty()
            .Build();
        await Assert.That(first).IsEqualTo(last);
        await Assert.That(first).IsEqualTo("a: 2;");
    }

    [Test]
    public async Task Dedup_MalformedTail_KeepsEverything()
    {
        var style = new StyleBuilder()
            .AddStyle("url(unclosed; color: red")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("url(unclosed; color: red;");
        var quoted = new StyleBuilder().AddStyle("content: \"unclosed").DedupByProperty().Build();
        await Assert.That(quoted).IsEqualTo("content: \"unclosed;");
    }

    [Test]
    public async Task Dedup_EscapedQuote_StringSemicolonNotSplit()
    {
        var style = new StyleBuilder()
            .AddStyle("content", "\"a\\\";b\\\"c\"")
            .AddStyle("color", "red")
            .AddStyle("content", "\"z\"")
            .DedupByProperty()
            .Build();
        await Assert.That(style).IsEqualTo("color: red; content: \"z\";");
    }

    [Test]
    public async Task Dedup_GarbageOnly_IsNullAndEmpty()
    {
        var style = new StyleBuilder().AddStyle(";").DedupByProperty();
        await Assert.That(style.Build()).IsNull();
        await Assert.That(style.ToString()).IsEqualTo("");
    }

    [Test]
    public async Task Dedup_RepeatedIdenticalOpaqueFragments_BothKept()
    {
        var style = new StyleBuilder().AddStyle("opaque;opaque").DedupByProperty().Build();
        await Assert.That(style).IsEqualTo("opaque; opaque;");
    }

    [Test]
    public async Task Dimensions_ComposeWithAdds()
    {
        var style = new StyleBuilder()
            .AddStyle("width", "10rem")
            .AddStyle("min-width", "2rem")
            .AddStyle("max-height", "50vh")
            .Build();
        await Assert.That(style).IsEqualTo("width: 10rem; min-width: 2rem; max-height: 50vh;");
    }
}
