using dvmig.Core.Providers;

namespace dvmig.Tests;

public class ProviderFactoryTests
{
    [Theory]
    [InlineData(
       "AuthType=OAuth;Url=https://contoso.crm.dynamics.com;" +
       "RedirectUri=http://localhost/;LoginPrompt=Auto;"
    )]
    [InlineData(
       "AuthType=ClientSecret;Url=https://contoso.crm.dynamics.com;" +
       "ClientId=guid;ClientSecret=secret"
    )]
    [InlineData("Url=https://contoso.crm4.dynamics.com")]
    public void IsClearlyModern_ReturnsTrue_ForCloudConnectionStrings(
       string connectionString
    )
    {
        Assert.True(ProviderFactory.IsClearlyModern(connectionString));
    }

    [Theory]
    [InlineData("AuthType=AD;Url=https://crm.contoso.local/org")]
    [InlineData(
       "AuthType=IFD;ServiceUri=https://crm.contoso.com/org"
    )]
    [InlineData("Url=https://crm.contoso.local/ORG")]
    public void IsClearlyModern_ReturnsFalse_ForOnPremStyleStrings(
       string connectionString
    )
    {
        Assert.False(ProviderFactory.IsClearlyModern(connectionString));
    }
}
