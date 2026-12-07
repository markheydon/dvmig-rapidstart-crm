using dvmig.Core.Interfaces;
using dvmig.Core.Provisioning;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;


namespace dvmig.Tests;

public class ProvisioningTests
{
    private readonly ILogger _logger;
    private readonly IUserService _userService;
    private readonly IDataverseProvider _target;
    private readonly SeedingService _seedingService;

    public ProvisioningTests()
    {
        _logger = Substitute.For<ILogger>();
        _userService = Substitute.For<IUserService>();
        _target = Substitute.For<IDataverseProvider>();

        _userService.GetRealActiveUsersAsync(
           Arg.Any<IDataverseProvider>(),
           Arg.Any<CancellationToken>()
        ).Returns(new List<Guid>());

        _seedingService = new SeedingService(
           _logger,
           _userService
        );
    }

    [Fact]
    public async Task InstallComponentsAsync_OrchestratesSetup()
    {
        var service = new EnvironmentService(_logger);
        var entityMetadata = new EntityMetadata();
        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           entityMetadata,
           Array.Empty<AttributeMetadata>()
        );

        _target.GetEntityMetadataAsync(
           Arg.Any<string>(),
           Arg.Any<CancellationToken>()
        ).Returns((EntityMetadata?)null, entityMetadata);

        _target.ExecuteAsync(
           Arg.Any<OrganizationRequest>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(new OrganizationResponse());

        await service.InstallComponentsAsync(
           _target,
           TestContext.Current.CancellationToken
        );

        await _target.Received().ExecuteAsync(
           Arg.Is<PublishAllXmlRequest>(r => r != null),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SeedSampleDataAsync_CreatesRecords()
    {
        var provider = Substitute.For<IDataverseProvider>();

        provider.CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(Guid.NewGuid());

        provider.UpdateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(Task.CompletedTask);

        await _seedingService.SeedSampleDataAsync(
           provider,
           1,
           TestContext.Current.CancellationToken
        );

        await provider.Received().CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    DataverseEntities.Account.Name
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }
}
