using dvmig.Core.Providers;

namespace dvmig.Tests;

public class ProviderFactoryIntegrationTests
{
    [Fact]
    public async Task CreateAsync_DoesNotSurfaceSystemWebServices_ForCloudOAuth()
    {
        var conn =
           "AuthType=OAuth;Url=https://invalid-contoso.crm.dynamics.com;" +
           "RedirectUri=http://localhost/;LoginPrompt=Auto;";

        try
        {
            await ProviderFactory.CreateAsync(conn);
            Assert.Fail("Expected connection to fail.");
        }
        catch (Exception ex)
        {
            var message = ex.GetBaseException().Message;
            Assert.DoesNotContain("System.Web.Services", message);
        }
    }
}
