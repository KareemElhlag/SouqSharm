using System.Diagnostics.CodeAnalysis;

namespace SouqSharm.SharedServices.Contracts.Providers;

/// <summary>
/// All registered providers of one contract, plus the configured default.
/// Acts as the factory: inject this (not the provider contract) and call <see cref="Default"/> or <see cref="Get"/>.
/// </summary>
public interface IProviderRegistry<TProvider>
    where TProvider : class, IProvider
{
    TProvider Default { get; }

    IReadOnlyCollection<TProvider> All { get; }

    /// <summary>Returns the provider by name; throws if it is not registered (a configuration error).</summary>
    TProvider Get(string name);

    bool TryGet(string name, [NotNullWhen(true)] out TProvider? provider);
}
