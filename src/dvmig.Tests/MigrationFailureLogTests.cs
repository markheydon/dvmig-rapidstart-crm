using dvmig.Core.Interfaces;
using dvmig.Core.Provisioning;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class MigrationFailureLogTests
{
    [Fact]
    public async Task
       IsInitializedAsync_ReturnsTrue_WhenMetadataDeniedButProbeSucceeds()
    {
        var target = Substitute.For<IDataverseProvider>();

        target.GetEntityMetadataAsync(
           MigrationFailure.EntityLogicalName,
           Arg.Any<CancellationToken>()
        ).Returns<Task<EntityMetadata?>>(
           _ => Task.FromException<EntityMetadata?>(
              new InvalidOperationException(
                 "SecLib::CheckPrivilege failed. PrivilegeName: prvReadEntity"
              )
           )
        );

        target.RetrieveMultipleAsync(
           Arg.Any<QueryBase>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        var result = await MigrationFailureLog.IsInitializedAsync(
           target,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
    }

    [Fact]
    public async Task IsInitializedAsync_ReturnsTrue_WhenProbeQuerySucceeds()
    {
        var target = Substitute.For<IDataverseProvider>();
        var entityMetadata = new EntityMetadata();
        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           entityMetadata,
           Array.Empty<AttributeMetadata>()
        );

        target.GetEntityMetadataAsync(
           MigrationFailure.EntityLogicalName,
           Arg.Any<CancellationToken>()
        ).Returns(entityMetadata);

        target.RetrieveMultipleAsync(
           Arg.Any<QueryBase>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        var result = await MigrationFailureLog.IsInitializedAsync(
           target,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
    }
}