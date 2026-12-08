using dvmig.Core.Providers;

namespace dvmig.Tests;

public class CertificateConnectionHelperTests
{
    [Fact]
    public void BuildConnectionString_NormalizesUrlAndTrimsIds()
    {
        var result = CertificateConnectionHelper.BuildConnectionString(
           "contoso.crm.dynamics.com",
           " 11111111-1111-1111-1111-111111111111 ",
           " ABC123 "
        );

        Assert.Equal(
           "AuthType=Certificate;" +
           "Url=https://contoso.crm.dynamics.com;" +
           "ClientId=11111111-1111-1111-1111-111111111111;" +
           "Thumbprint=ABC123;",
           result
        );
    }

    [Theory]
    [InlineData(
       "AuthType=Certificate;Url=https://x.crm.dynamics.com;" +
       "ClientId=g;Thumbprint=t;CertificatePath=/secret.pfx;",
       "AuthType=Certificate;Url=https://x.crm.dynamics.com;" +
       "ClientId=g;Thumbprint=t"
    )]
    [InlineData(
       "AuthType=Certificate;CertificatePath=/a.pfx;Url=https://x;",
       "AuthType=Certificate;Url=https://x"
    )]
    public void StripCustomKeys_RemovesCertificatePath(
       string input,
       string expected
    )
    {
        var result = CertificateConnectionHelper.StripCustomKeys(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void TryGetCertificatePath_ReadsFromConnectionString()
    {
        var path = CertificateConnectionHelper.TryGetCertificatePath(
           "AuthType=Certificate;CertificatePath=/tmp/test.pfx;Url=https://x;"
        );

        Assert.Equal("/tmp/test.pfx", path);
    }

    [Fact]
    public void ApplyCertificatePathFromEnvironment_AppendsWhenMissing()
    {
        var previous = Environment.GetEnvironmentVariable(
           CertificateConnectionHelper.CertificatePathEnvironmentVariable
        );

        try
        {
            Environment.SetEnvironmentVariable(
               CertificateConnectionHelper.CertificatePathEnvironmentVariable,
               "/from/env.pfx"
            );

            var result =
               CertificateConnectionHelper.ApplyCertificatePathFromEnvironment(
                  "AuthType=Certificate;Url=https://x.crm.dynamics.com;" +
                  "ClientId=g;Thumbprint=t;"
               );

            Assert.Contains(
               "CertificatePath=/from/env.pfx",
               result,
               StringComparison.Ordinal
            );
        }
        finally
        {
            Environment.SetEnvironmentVariable(
               CertificateConnectionHelper.CertificatePathEnvironmentVariable,
               previous
            );
        }
    }

    [Fact]
    public void ApplyCertificatePathFromEnvironment_IgnoresNonCertificateAuth()
    {
        var previous = Environment.GetEnvironmentVariable(
           CertificateConnectionHelper.CertificatePathEnvironmentVariable
        );

        try
        {
            Environment.SetEnvironmentVariable(
               CertificateConnectionHelper.CertificatePathEnvironmentVariable,
               "/from/env.pfx"
            );

            const string oauth =
               "AuthType=OAuth;Url=https://x.crm.dynamics.com;" +
               "RedirectUri=http://localhost/;LoginPrompt=Auto;";

            var applied =
               CertificateConnectionHelper.ApplyCertificatePathFromEnvironment(
                  oauth
               );

            Assert.Equal(oauth, applied);
            Assert.Null(CertificateConnectionHelper.TryGetCertificatePath(oauth));
        }
        finally
        {
            Environment.SetEnvironmentVariable(
               CertificateConnectionHelper.CertificatePathEnvironmentVariable,
               previous
            );
        }
    }

    [Fact]
    public void TryGetCertificatePath_IgnoresEnvironmentForClientSecret()
    {
        var previous = Environment.GetEnvironmentVariable(
           CertificateConnectionHelper.CertificatePathEnvironmentVariable
        );

        try
        {
            Environment.SetEnvironmentVariable(
               CertificateConnectionHelper.CertificatePathEnvironmentVariable,
               "/from/env.pfx"
            );

            const string clientSecret =
               "AuthType=ClientSecret;Url=https://x.crm.dynamics.com;" +
               "ClientId=11111111-1111-1111-1111-111111111111;" +
               "ClientSecret=secret;";

            Assert.Null(
               CertificateConnectionHelper.TryGetCertificatePath(clientSecret)
            );
        }
        finally
        {
            Environment.SetEnvironmentVariable(
               CertificateConnectionHelper.CertificatePathEnvironmentVariable,
               previous
            );
        }
    }
}
