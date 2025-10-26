using Sqlmig.Core.Abstractions;
using Sqlmig.Providers.SqlServer;

namespace Sqlmig.Providers;

/// <summary>
/// Factory for resolving database providers by name.
/// </summary>
public static class ProviderFactory
{
    private static readonly Dictionary<string, Func<IDatabaseProvider>> Providers = new(StringComparer.OrdinalIgnoreCase)
    {
        { "mssql", () => new SqlServerProvider() },
        { "sqlserver", () => new SqlServerProvider() }
    };

    /// <summary>
    /// Gets a provider by name.
    /// </summary>
    public static IDatabaseProvider GetProvider(string providerName)
    {
        if (!Providers.TryGetValue(providerName, out var factory))
        {
            throw new ArgumentException($"Unknown provider: {providerName}. Available providers: {string.Join(", ", GetAvailableProviders())}");
        }

        return factory();
    }

    /// <summary>
    /// Gets all available provider names.
    /// </summary>
    public static IEnumerable<string> GetAvailableProviders()
    {
        return Providers.Keys.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks if a provider is available.
    /// </summary>
    public static bool IsProviderAvailable(string providerName)
    {
        return Providers.ContainsKey(providerName);
    }
}

