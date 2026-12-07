using dvmig.Core.Interfaces;
using Microsoft.Crm.Sdk.Messages;

namespace dvmig.Core.Providers;

/// <summary>
/// Factory for creating the appropriate <see cref="IDataverseProvider"/>
/// based on the connection string and environment type.
/// </summary>
public static class ProviderFactory
{
    /// <summary>
    /// Creates a provider, automatically detecting whether to use the 
    /// modern or legacy implementation.
    /// </summary>
    /// <param name="connectionString">The connection string.</param>
    /// <returns>A connected provider.</returns>
    public static async Task<IDataverseProvider> CreateAsync(
       string connectionString
    )
    {
        // 1. Check for obvious legacy markers in the string
        if (IsObviousLegacy(connectionString))
            return new LegacyCrmProvider(connectionString);

        // 2. Try the modern provider first.
        try
        {
            var modern = new DataverseProvider(connectionString);

            // ServiceClient initialization is lazy, so we must execute a request.
            await modern.ExecuteAsync(new WhoAmIRequest(), default);

            return modern;
        }
        catch (Exception) when (ShouldAttemptLegacyFallback(connectionString))
        {
            // 3. Fallback to legacy only when the string looks on-premises.
            var legacy = new LegacyCrmProvider(connectionString);
            await legacy.ExecuteAsync(new WhoAmIRequest(), default);

            return legacy;
        }
    }

    /// <summary>
    /// Creates a provider using a forced legacy flag.
    /// </summary>
    public static async Task<IDataverseProvider> CreateAsync(
       string connectionString,
       bool isLegacy
    )
    {
        IDataverseProvider provider = isLegacy
           ? new LegacyCrmProvider(connectionString)
           : new DataverseProvider(connectionString);

        await provider.ExecuteAsync(new WhoAmIRequest(), default);

        return provider;
    }

    /// <summary>
    /// Returns true when a failed modern connection should not trigger a 
    /// legacy retry (cloud OAuth, client secret, etc.).
    /// </summary>
    internal static bool IsClearlyModern(string connectionString)
    {
        var modernAuthMarkers = new[]
        {
        "AuthType=OAuth",
        "AuthType=ClientSecret",
        "AuthType=Certificate",
        "AuthType=ManagedIdentity"
     };

        if (modernAuthMarkers.Any(m =>
           connectionString.Contains(m, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var cloudDomains = new[]
        {
        ".dynamics.com",
        ".powerapps.com",
        ".microsoftcrmportals.com"
     };

        return cloudDomains.Any(d =>
           connectionString.Contains(d, StringComparison.OrdinalIgnoreCase));
    }

    private static bool ShouldAttemptLegacyFallback(string connectionString)
       => !IsClearlyModern(connectionString);

    private static bool IsObviousLegacy(string connectionString)
    {
        // 1. Check Auth Markers
        var legacyMarkers = new[]
        {
        "AuthType=AD",
        "AuthType=IFD",
        "AuthType=Claims"
     };

        if (legacyMarkers.Any(m =>
           connectionString.Contains(m, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        // 2. Check URL Pattern
        // If it contains a cloud domain, it's likely NOT legacy
        var cloudDomains = new[]
        {
        ".dynamics.com",
        ".powerapps.com",
        ".microsoftcrmportals.com"
     };

        var hasCloudDomain = cloudDomains.Any(d =>
           connectionString.Contains(d, StringComparison.OrdinalIgnoreCase));

        // If it has NO cloud domain but has a URL/ServiceUri,
        // it's likely OnPrem
        if (!hasCloudDomain &&
            (connectionString.Contains(
               "Url=",
               StringComparison.OrdinalIgnoreCase) ||
             connectionString.Contains(
               "ServiceUri=",
               StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }
}
