using dvmig.Core.Interfaces;
using dvmig.Core.Provisioning;
using Microsoft.Xrm.Sdk.Metadata;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class MigrationFailureLogTests
{
    [Fact]
    public async Task IsInitializedAsync_ReturnsTrue_WhenMetadataSchemaIsReady()
    {
        var target = Substitute.For<IDataverseProvider>();

        target.GetEntityMetadataAsync(
           MigrationFailure.EntityLogicalName,
           Arg.Any<CancellationToken>()
        ).Returns(CreateFailureLogMetadata());

        var result = await MigrationFailureLog.IsInitializedAsync(
           target,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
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
}
