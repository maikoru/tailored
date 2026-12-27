using Microsoft.Extensions.DependencyInjection;
using Tailored.DependencyInjection;

namespace Tailored.Tests;

/// <summary>Tests for the Tailored.DependencyInjection package.</summary>
public class DependencyInjectionTests
{
    [Test]
    public async Task AddTailored_registers_the_default_merger_as_singleton()
    {
        var provider = new ServiceCollection().AddTailored().BuildServiceProvider();

        var first = provider.GetRequiredService<Tailor>();
        var second = provider.GetRequiredService<Tailor>();

        await Assert.That(ReferenceEquals(first, second)).IsTrue();
        await Assert.That(ReferenceEquals(first, global::Tailored.Tailor.Default)).IsTrue();
    }

    [Test]
    public async Task AddTailored_with_extension_configures_prefix()
    {
        var provider = new ServiceCollection()
            .AddTailored(e => e.Prefix = "tw")
            .BuildServiceProvider();

        var merger = provider.GetRequiredService<Tailor>();

        await Assert.That(merger.Merge("tw:p-3 tw:p-2")).IsEqualTo("tw:p-2");
        await Assert.That(merger.Merge("p-3 p-2")).IsEqualTo("p-3 p-2");
    }

    [Test]
    public async Task AddTailored_with_factory_is_lazy_and_first_registration_wins()
    {
        var services = new ServiceCollection();
        services.AddTailored(e => e.Prefix = "one");
        services.AddTailored(_ => global::Tailored.Tailor.Default);

        var merger = services.BuildServiceProvider().GetRequiredService<Tailor>();

        await Assert.That(merger.Merge("one:p-1 one:p-2")).IsEqualTo("one:p-2");
    }

    [Test]
    public async Task Null_arguments_throw()
    {
        var services = new ServiceCollection();
        await Assert
            .That(() => services.AddTailored((Action<ConfigExtension>)null!))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => services.AddTailored((Func<IServiceProvider, Tailor>)null!))
            .Throws<ArgumentNullException>();
    }
}
