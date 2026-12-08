using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.PowerPlatform.Dataverse.Client;

namespace dvmig.Core.Providers;

/// <summary>
/// Builds and opens Dataverse <see cref="ServiceClient"/> connections using
/// certificate authentication, including optional PFX file loading on Linux.
/// </summary>
public static class CertificateConnectionHelper
{
    /// <summary>
    /// Connection-string key for a PFX path; stripped before passing to the SDK.
    /// </summary>
    public const string CertificatePathKey = "CertificatePath";

    /// <summary>
    /// Environment variable for a default PFX path when not in the connection string.
    /// </summary>
    public const string CertificatePathEnvironmentVariable =
       "DVMIG_CERTIFICATE_PATH";

    /// <summary>
    /// Environment variable for an optional PFX password (never stored in settings).
    /// </summary>
    public const string CertificatePasswordEnvironmentVariable =
       "DVMIG_CERTIFICATE_PASSWORD";

    private static readonly char[] Separators = [';'];
    private static readonly char[] KeyValueSeparators = ['='];

    /// <summary>
    /// Builds a thumbprint-based certificate connection string for persistence.
    /// </summary>
    public static string BuildConnectionString(
       string environmentUrl,
       string clientId,
       string thumbprint
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientId);
        ArgumentException.ThrowIfNullOrWhiteSpace(thumbprint);

        return "AuthType=Certificate;" +
               $"Url={NormalizeEnvironmentUrl(environmentUrl)};" +
               $"ClientId={clientId.Trim()};" +
               $"Thumbprint={thumbprint.Trim()};";
    }

    /// <summary>
    /// Creates a <see cref="ServiceClient"/> from a connection string, loading a
    /// PFX when <see cref="CertificatePathKey"/> or
    /// <see cref="CertificatePathEnvironmentVariable"/> is set.
    /// </summary>
    public static ServiceClient CreateServiceClient(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        var effective = ApplyCertificatePathFromEnvironment(connectionString);
        var certificatePath = TryGetCertificatePath(effective);

        if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            var certificate = LoadCertificateFromFile(certificatePath);
            var instanceUrl = GetRequiredConnectionValue(
               effective,
               "Url",
               "ServiceUri"
            );
            var clientId = GetRequiredConnectionValue(
               effective,
               "ClientId",
               "AppId"
            );
            var thumbprintFromString = GetConnectionValue(
               effective,
               "Thumbprint",
               "CertThumbprint"
            );

            if (!string.IsNullOrWhiteSpace(thumbprintFromString) &&
                !thumbprintFromString.Equals(
                   certificate.Thumbprint,
                   StringComparison.OrdinalIgnoreCase
                ))
            {
                throw new ArgumentException(
                   "Connection string Thumbprint does not match the loaded " +
                   "certificate."
                );
            }

            return new ServiceClient(
               certificate,
               StoreName.My,
               certificate.Thumbprint,
               new Uri(NormalizeEnvironmentUrl(instanceUrl)),
               useUniqueInstance: false,
               orgDetail: null,
               clientId: clientId.Trim(),
               redirectUri: new Uri("http://localhost")
            );
        }

        var sdkString = StripCustomKeys(effective);

        return new ServiceClient(sdkString);
    }

    /// <summary>
    /// Removes custom keys that the SDK does not understand.
    /// </summary>
    public static string StripCustomKeys(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return string.Empty;

        var parts = connectionString.Split(
           Separators,
           StringSplitOptions.RemoveEmptyEntries
        );
        var kept = new List<string>();

        foreach (var part in parts)
        {
            var key = GetKey(part);

            if (key.Equals(CertificatePathKey, StringComparison.OrdinalIgnoreCase))
                continue;

            kept.Add(part.Trim());
        }

        return string.Join(';', kept);
    }

    /// <summary>
    /// Returns the certificate file path from the connection string, if any.
    /// </summary>
    public static string? TryGetCertificatePath(string connectionString)
    {
        if (!IsCertificateAuthentication(connectionString))
            return null;

        var fromString = GetConnectionValue(connectionString, CertificatePathKey);

        if (!string.IsNullOrWhiteSpace(fromString))
            return fromString.Trim();

        var fromEnv = Environment.GetEnvironmentVariable(
           CertificatePathEnvironmentVariable
        );

        return string.IsNullOrWhiteSpace(fromEnv) ? null : fromEnv.Trim();
    }

    /// <summary>
    /// Whether the connection string selects certificate authentication.
    /// </summary>
    internal static bool IsCertificateAuthentication(string connectionString)
    {
        var authType = GetConnectionValue(connectionString, "AuthType");

        return string.Equals(
           authType,
           "Certificate",
           StringComparison.OrdinalIgnoreCase
        );
    }

    /// <summary>
    /// Whether certificate guided setup should be the default CLI prompt.
    /// </summary>
    public static bool DefaultToGuidedCertificateSetup(string? connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return true;

        return IsCertificateAuthentication(connectionString);
    }

    /// <summary>
    /// Applies the environment certificate path to a thumbprint-only connection string.
    /// </summary>
    internal static string ApplyCertificatePathFromEnvironment(
       string connectionString
    )
    {
        if (!IsCertificateAuthentication(connectionString))
            return connectionString;

        if (GetConnectionValue(connectionString, CertificatePathKey) != null)
            return connectionString;

        var envPath = Environment.GetEnvironmentVariable(
           CertificatePathEnvironmentVariable
        );

        if (string.IsNullOrWhiteSpace(envPath))
            return connectionString;

        var trimmed = connectionString.TrimEnd(';');

        return string.Concat(
           trimmed,
           ";",
           CertificatePathKey,
           "=",
           envPath.Trim(),
           ";"
        );
    }

    private static X509Certificate2 LoadCertificateFromFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
               $"Certificate file not found: {path}",
               path
            );
        }

        var password = Environment.GetEnvironmentVariable(
           CertificatePasswordEnvironmentVariable
        );

        return string.IsNullOrEmpty(password)
           ? X509CertificateLoader.LoadPkcs12FromFile(
              path,
              ReadOnlySpan<char>.Empty,
              X509KeyStorageFlags.EphemeralKeySet
           )
           : X509CertificateLoader.LoadPkcs12FromFile(
              path,
              password.AsSpan(),
              X509KeyStorageFlags.EphemeralKeySet
           );
    }

    private static string NormalizeEnvironmentUrl(string url)
    {
        var trimmed = url.Trim().TrimEnd('/');

        if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        return "https://" + trimmed;
    }

    private static string GetRequiredConnectionValue(
       string connectionString,
       params string[] keys
    )
    {
        var value = GetConnectionValue(connectionString, keys);

        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(
               $"Connection string must include {string.Join(" or ", keys)}."
            );
        }

        return value;
    }

    private static string? GetConnectionValue(
       string connectionString,
       params string[] keys
    )
    {
        var parts = connectionString.Split(
           Separators,
           StringSplitOptions.RemoveEmptyEntries
        );

        foreach (var part in parts)
        {
            var kv = part.Split(KeyValueSeparators, 2);

            if (kv.Length != 2)
                continue;

            var key = kv[0].Trim();

            if (keys.Any(k => key.Equals(k, StringComparison.OrdinalIgnoreCase)))
                return kv[1].Trim();
        }

        return null;
    }

    private static string GetKey(string part)
    {
        var kv = part.Split(KeyValueSeparators, 2);

        return kv.Length == 2 ? kv[0].Trim() : part.Trim();
    }
}
