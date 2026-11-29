using System.Diagnostics.CodeAnalysis;

namespace SouqSharm.SharedServices.Contracts.Providers;

/// <summary>
/// Default <see cref="IProviderRegistry{TProvider}"/>. Fails fast on duplicate names, no providers,
/// or an unknown/missing default when several providers are registered.
/// </summary>
public sealed class ProviderRegistry<TProvider> : IProviderRegistry<TProvider>
    where TProvider : class, IProvider
{
    private readonly Dictionary<string, TProvider> _providers = new(StringComparer.OrdinalIgnoreCase);

    public ProviderRegistry(IEnumerable<TProvider> providers, string? defaultProvider)
    {
        ArgumentNullException.ThrowIfNull(providers);

        foreach (var provider in providers)
        {
            if (!_providers.TryAdd(provider.Name, provider))
            {
                throw new InvalidOperationException($"Duplicate {typeof(TProvider).Name} provider '{provider.Name}'.");
            }
        }

        if (_providers.Count == 0)
        {
            throw new InvalidOperationException($"No {typeof(TProvider).Name} provider is registered.");
        }

        if (string.IsNullOrWhiteSpace(defaultProvider))
        {
            Default = _providers.Count == 1
                ? _providers.Values.Single()
                : throw new InvalidOperationException(
                    $"Several {typeof(TProvider).Name} providers are registered; configure which one is the default.");
        }
        else
        {
            Default = Get(defaultProvider);
        }
    }

    public TProvider Default { get; }

    public IReadOnlyCollection<TProvider> All => _providers.Values;

    public TProvider Get(string name) =>
        TryGet(name, out var provider)
            ? provider
            : throw new InvalidOperationException($"{typeof(TProvider).Name} provider '{name}' is not registered.");

    public bool TryGet(string name, [NotNullWhen(true)] out TProvider? provider) =>
        _providers.TryGetValue(name, out provider);
}
