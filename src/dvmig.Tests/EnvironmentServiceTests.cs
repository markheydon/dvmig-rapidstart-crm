using dvmig.Core.Interfaces;
using dvmig.Core.Provisioning;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class EnvironmentServiceTests
{
    private readonly ILogger _logger;
    private readonly IDataverseProvider _target;
    private readonly EnvironmentService _service;

    public EnvironmentServiceTests()
    {
        _logger = Substitute.For<ILogger>();
        _target = Substitute.For<IDataverseProvider>();
        _service = new EnvironmentService(_logger);
    }

    [Fact]
    public async Task
       ValidateTargetEnvironmentAsync_ReturnsFalse_WhenFailureSchemaMissing()
    {
        _target.GetEntityMetadataAsync(
           MigrationFailure.EntityLogicalName,
           Arg.Any<CancellationToken>()
        ).Returns((EntityMetadata?)null);

        _target
           .RetrieveMultipleAsync(
              Arg.Any<QueryBase>(),
              Arg.Any<CancellationToken>()
           )
           .Returns<Task<EntityCollection>>(
              _ => Task.FromException<EntityCollection>(
                 new InvalidOperationException(
                    "Entity 'dm_migrationfailure' does not exist."
                 )
              )
           );

        var result = await _service.ValidateTargetEnvironmentAsync(
           _target,
           TestContext.Current.CancellationToken
        );

        Assert.False(result);
    }

    [Fact]
    public async Task
       ValidateTargetEnvironmentAsync_ReturnsTrue_WhenFailureEntityExists()
    {
        _target.GetEntityMetadataAsync(
           MigrationFailure.EntityLogicalName,
           Arg.Any<CancellationToken>()
        ).Returns(CreateFailureLogMetadata());

        _target.RetrieveMultipleAsync(
           Arg.Any<QueryBase>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        var result = await _service.ValidateTargetEnvironmentAsync(
           _target,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
    }

    [Fact]
    public async Task
       ValidateTargetEnvironmentAsync_ReturnsFalse_WhenRequiredAttributesMissing()
    {
        var entityMetadata = new EntityMetadata();
        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           entityMetadata,
           Array.Empty<AttributeMetadata>()
        );

        _target.GetEntityMetadataAsync(
           MigrationFailure.EntityLogicalName,
           Arg.Any<CancellationToken>()
        ).Returns(entityMetadata);

        _target
           .RetrieveMultipleAsync(
              Arg.Any<QueryBase>(),
              Arg.Any<CancellationToken>()
           )
           .Returns<Task<EntityCollection>>(
              _ => Task.FromException<EntityCollection>(
                 new InvalidOperationException(
                    "Attribute 'dm_sourceid' does not exist."
                 )
              )
           );

        var result = await _service.ValidateTargetEnvironmentAsync(
           _target,
           TestContext.Current.CancellationToken
        );

        Assert.False(result);
    }

    private static EntityMetadata CreateFailureLogMetadata()
    {
        var entityMetadata = new EntityMetadata();
        AttributeMetadata[] attributes =
        [
            new StringAttributeMetadata
            {
                LogicalName = MigrationFailure.Name
            },
            new StringAttributeMetadata
            {
                LogicalName = MigrationFailure.SourceId
            },
            new StringAttributeMetadata
            {
                LogicalName = MigrationFailure.EntityLogicalNameAttr
            },
            new MemoAttributeMetadata
            {
                LogicalName = MigrationFailure.ErrorMessage
            },
            new DateTimeAttributeMetadata
            {
                LogicalName = MigrationFailure.Timestamp
            },
        ];

        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           entityMetadata,
           attributes
        );

        return entityMetadata;
    }

    [Fact]
    public async Task InstallComponentsAsync_CreatesFailureLogEntity()
    {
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

        await _service.InstallComponentsAsync(
           _target,
           TestContext.Current.CancellationToken
        );

        await _target.Received().ExecuteAsync(
           Arg.Is<CreateEntityRequest>(
              r => r.Entity.LogicalName ==
                 MigrationFailure.EntityLogicalName
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }
}
