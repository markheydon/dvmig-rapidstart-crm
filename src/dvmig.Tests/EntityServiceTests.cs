using dvmig.Core.Interfaces;
using dvmig.Core.Shared;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using NSubstitute;

namespace dvmig.Tests;

public class EntityServiceTests
{
    [Fact]
    public async Task GetMigrationEntitiesAsync_CanReturnCuratedEntities()
    {
        var provider = CreateProvider(
           CreateMetadata("account", isImportable: false),
           CreateMetadata("opportunity", isValidForAdvancedFind: false),
           CreateMetadata("queue"),
           CreateMetadata("msdyn_project", isLogicalEntity: true),
           CreateMetadata(
              "contoso_managedproject",
              isCustomEntity: true,
              isManaged: true
           ),
           CreateMetadata("custom_project", isCustomEntity: true)
        );

        var service = new EntityService(Substitute.For<ILogger>());

        var entities = await service.GetMigrationEntitiesAsync(
           provider,
           includeHidden: false,
           TestContext.Current.CancellationToken
        );

        Assert.Equal(
           ["account", "opportunity"],
           entities.Select(e => e.LogicalName)
        );
    }

    [Fact]
    public async Task GetMigrationEntitiesAsync_CuratedEntitiesExcludeDvmigInternalEntities()
    {
        var provider = CreateProvider(
           CreateMetadata(
              SystemConstants.MigrationFailure.EntityLogicalName,
              isCustomEntity: true
           )
        );

        var service = new EntityService(Substitute.For<ILogger>());

        var entities = await service.GetMigrationEntitiesAsync(
           provider,
           includeHidden: false,
           TestContext.Current.CancellationToken
        );

        Assert.Empty(entities);
    }

    [Fact]
    public async Task GetMigrationEntitiesAsync_CanReturnAllEntities()
    {
        var provider = CreateProvider(
           CreateMetadata("account", isImportable: false),
           CreateMetadata("opportunity", isValidForAdvancedFind: false),
           CreateMetadata("msdyn_project", isLogicalEntity: true)
        );

        var service = new EntityService(Substitute.For<ILogger>());

        var entities = await service.GetMigrationEntitiesAsync(
           provider,
           includeHidden: true,
           TestContext.Current.CancellationToken
        );

        Assert.Equal(
           [
              "account",
           "msdyn_project",
           "opportunity"
           ],
           entities.Select(e => e.LogicalName)
        );
    }

    private static IDataverseProvider CreateProvider(
       params EntityMetadata[] metadata
    )
    {
        var response = new RetrieveAllEntitiesResponse();
        response.Results["EntityMetadata"] = metadata;

        var provider = Substitute.For<IDataverseProvider>();
        provider
           .ExecuteAsync(
              Arg.Any<OrganizationRequest>(),
              Arg.Any<CancellationToken>(),
              Arg.Any<Guid?>()
           )
           .Returns(response);

        return provider;
    }

    private static EntityMetadata CreateMetadata(
       string logicalName,
       bool isCustomEntity = false,
       bool isManaged = false,
       bool isIntersect = false,
       bool isValidForAdvancedFind = true,
       bool isImportable = true,
       bool isLogicalEntity = false
    )
    {
        var metadata = new EntityMetadata
        {
            LogicalName = logicalName
        };

        SetMetadataProperty(
           metadata,
           nameof(EntityMetadata.IsCustomEntity),
           isCustomEntity
        );
        SetMetadataProperty(
           metadata,
           nameof(EntityMetadata.IsIntersect),
           isIntersect
        );
        SetMetadataProperty(
           metadata,
           nameof(EntityMetadata.IsValidForAdvancedFind),
           isValidForAdvancedFind
        );
        SetMetadataProperty(
           metadata,
           nameof(EntityMetadata.IsImportable),
           isImportable
        );
        SetMetadataProperty(
           metadata,
           nameof(EntityMetadata.IsLogicalEntity),
           isLogicalEntity
        );
        SetMetadataProperty(
           metadata,
           nameof(EntityMetadata.IsManaged),
           isManaged
        );

        return metadata;
    }

    private static void SetMetadataProperty(
       EntityMetadata metadata,
       string propertyName,
       bool value
    )
    {
        typeof(EntityMetadata).GetProperty(propertyName)?.SetValue(
           metadata,
           value
        );
    }
}
