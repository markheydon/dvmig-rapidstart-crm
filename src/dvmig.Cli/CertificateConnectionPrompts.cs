using dvmig.Core.Providers;
using dvmig.Core.Shared;
using Spectre.Console;

using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Cli;

/// <summary>
/// Spectre.Console prompts for building certificate connection strings.
/// </summary>
internal static class CertificateConnectionPrompts
{
    private const string ClientIdVariable = "DVMIG_CLIENT_ID";
    private const string ThumbprintVariable = "DVMIG_CERT_THUMBPRINT";
    private const string SourceUrlVariable = "DVMIG_SOURCE_URL";
    private const string TargetUrlVariable = "DVMIG_TARGET_URL";

    /// <summary>
    /// Prompts for certificate fields and returns a connection string.
    /// </summary>
    public static string PromptForConnectionString(
       ConnectionDirection direction,
       bool allowSessionPfxPath = true
    )
    {
        var defaultUrl = direction == ConnectionDirection.Source
           ? Environment.GetEnvironmentVariable(SourceUrlVariable)
           : Environment.GetEnvironmentVariable(TargetUrlVariable);

        var url = AnsiConsole.Ask<string>(
           "Environment URL (e.g. https://org.crm.dynamics.com):".t(),
           defaultUrl ?? string.Empty
        );

        var clientId = AnsiConsole.Ask<string>(
           "Entra application (client) ID:".t(),
           Environment.GetEnvironmentVariable(ClientIdVariable) ?? string.Empty
        );

        var thumbprint = AnsiConsole.Ask<string>(
           "Certificate thumbprint:".t(),
           Environment.GetEnvironmentVariable(ThumbprintVariable) ??
              string.Empty
        );

        var conn = CertificateConnectionHelper.BuildConnectionString(
           url,
           clientId,
           thumbprint
        );

        var certPath = Environment.GetEnvironmentVariable(
           CertificateConnectionHelper.CertificatePathEnvironmentVariable
        );

        if (!string.IsNullOrWhiteSpace(certPath))
        {
            conn = conn.TrimEnd(';') +
                   $";{CertificateConnectionHelper.CertificatePathKey}=" +
                   certPath.Trim() +
                   ";";
        }
        else if (allowSessionPfxPath)
        {
            var optionalPath = AnsiConsole.Confirm(
               "Specify a PFX file path for this session?".t(),
               false
            );

            if (optionalPath)
            {
                var path = AnsiConsole.Ask<string>("PFX file path:".t());

                if (!string.IsNullOrWhiteSpace(path))
                {
                    conn = conn.TrimEnd(';') +
                           $";{CertificateConnectionHelper.CertificatePathKey}=" +
                           path.Trim() +
                           ";";
                }
            }
        }

        return conn;
    }

    /// <summary>
    /// Asks whether to use guided certificate entry or paste a connection string.
    /// </summary>
    public static string PromptEditConnection(
       string current,
       ConnectionDirection direction
    )
    {
        var useGuided = AnsiConsole.Confirm(
           "Use certificate guided setup?".t(),
           CertificateConnectionHelper.DefaultToGuidedCertificateSetup(current)
        );

        if (useGuided)
            return PromptForConnectionString(direction, allowSessionPfxPath: false);

        return AnsiConsole.Prompt(
           new TextPrompt<string>("Connection String:".t())
              .DefaultValue(current)
              .HideDefaultValue()
        );
    }
}
