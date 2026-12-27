using static Tailored.Validators;

namespace Tailored.Tests;

/// <summary>Spot checks of the validators, focused on where .NET and JavaScript semantics differ.</summary>
public class ValidatorTests
{
    [Test]
    [Arguments("1", true)]
    [Arguments("1.5", true)]
    [Arguments(".5", true)]
    [Arguments("5.", true)]
    [Arguments("-1", true)]
    [Arguments("1e3", true)]
    [Arguments("0x10", true)]
    [Arguments("Infinity", true)]
    [Arguments("", false)]
    [Arguments("NaN", false)]
    [Arguments("1_000", false)]
    [Arguments("one", false)]
    [Arguments("1px", false)]
    [Arguments("١", false)] // Arabic-Indic digit one: not a number in JavaScript
    public async Task IsNumber_follows_javascript(string value, bool expected)
    {
        await Assert.That(IsNumber(value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1", true)]
    [Arguments("-12", true)]
    [Arguments("1.0", true)]
    [Arguments("1.5", false)]
    [Arguments("Infinity", false)]
    [Arguments("", false)]
    public async Task IsInteger_follows_javascript(string value, bool expected)
    {
        await Assert.That(IsInteger(value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("[length:var(--x)]", true)]
    [Arguments("[10px]", true)]
    [Arguments("[calc(100%-1rem)]", true)]
    [Arguments("[hsl(0_0%_0%)]", false)]
    [Arguments("[red]", false)]
    [Arguments("[١px]", false)]
    public async Task Arbitrary_length(string value, bool expected)
    {
        await Assert.That(IsArbitraryLength(value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("@container/main", true)]
    [Arguments("@container-size/main", true)]
    [Arguments("@container-normal/main", true)]
    [Arguments("@container", false)]
    [Arguments("@container/", false)]
    [Arguments("@container-size/", false)]
    public async Task Named_container_query(string value, bool expected)
    {
        await Assert.That(IsNamedContainerQuery(value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("xs", true)]
    [Arguments("2xl", true)]
    [Arguments("2.5xl", true)]
    [Arguments("xxl", false)]
    public async Task Tshirt_size(string value, bool expected)
    {
        await Assert.That(IsTshirtSize(value)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1", true)]
    [Arguments("4.5", true)]
    [Arguments("1e3", true)]
    [Arguments(" 4 ", true)]
    [Arguments("0x10", false)]
    [Arguments("Infinity", false)]
    [Arguments("NaN", false)]
    [Arguments("", false)]
    [Arguments("١", false)]
    public async Task IsStrictNumber_follows_dotnet(string value, bool expected)
    {
        await Assert.That(IsStrictNumber(value)).IsEqualTo(expected);
    }
}
