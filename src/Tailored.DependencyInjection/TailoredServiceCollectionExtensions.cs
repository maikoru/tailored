using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Tailored.DependencyInjection;

/// <summary>
/// Registers <see cref="Tailor"/> mergers on an <see cref="IServiceCollection"/> so Blazor
/// components can inject one instead of referencing <see cref="Tailor.Default"/> statically.
/// Mergers are thread-safe, so a single singleton serves every circuit and render.
/// </summary>
/// <remarks>
/// The core <c>Tailored</c> package has no dependencies; take this one only if you configure
/// through DI. The merger is built lazily on first use, as with
/// <see cref="M:Tailored.Tailor.Extend(Tailored.ConfigExtension)"/>.
/// </remarks>
public static class TailoredServiceCollectionExtensions
{
    /// <summary>Adds the merger for the default configuration, as <see cref="Tailor.Default"/>.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddTailored(this IServiceCollection services)
    {
        services.TryAddSingleton(Tailor.Default);
        return services;
    }

    /// <summary>Adds a merger whose config is the default one extended in place.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Fills in the extension, e.g. sets <c>Prefix</c> or custom class groups.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddTailored(
        this IServiceCollection services,
        Action<ConfigExtension> configure
    )
    {
        ArgumentNullException.ThrowIfNull(configure);
        services.TryAddSingleton(Tailor.Extend(configure));
        return services;
    }

    /// <summary>Adds a merger built from a factory, resolved once and cached like any singleton.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="createMerger">Creates the merger.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddTailored(
        this IServiceCollection services,
        Func<IServiceProvider, Tailor> createMerger
    )
    {
        ArgumentNullException.ThrowIfNull(createMerger);
        services.TryAddSingleton(createMerger);
        return services;
    }
}
