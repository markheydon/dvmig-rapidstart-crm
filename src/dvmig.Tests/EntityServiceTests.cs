using System.Collections.Concurrent;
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
    public async Task GetValidColumnsAsync_UsesSourceSchema_NotTargetOnlyAttributes()
    {
        const string salesOnlyAttribute = "defaultpricelevelid";

        var source = Substitute.For<IDataverseProvider>();
        source.GetEntityMetadataAsync(
           "account",
           Arg.Any<CancellationToken>()
        ).Returns(CreateAccountMetadata(includeSalesOnlyAttribute: false));

        var target = Substitute.For<IDataverseProvider>();
        target.GetEntityMetadataAsync(
           "account",
           Arg.Any<CancellationToken>()
        ).Returns(CreateAccountMetadata(includeSalesOnlyAttribute: true));

        var service = new EntityService(
           Substitute.For<ILogger>(),
           target,
           source
        );

        var columnSet = await service.GetValidColumnsAsync(
           "account",
           TestContext.Current.CancellationToken
        );

        Assert.NotNull(columnSet.Columns);
        Assert.Contains("name", columnSet.Columns);
        Assert.DoesNotContain(salesOnlyAttribute, columnSet.Columns);
    }

    [Fact]
    public async Task GetValidColumnsAsync_ExcludesSourceOnlyAttributes_NotOnTarget()
    {
        const string sourceOnlyAttribute = "fw_oppviewmode";

        var source = Substitute.For<IDataverseProvider>();
        source.GetEntityMetadataAsync(
           "contact",
           Arg.Any<CancellationToken>()
        ).Returns(CreateContactMetadata(includeSourceOnlyAttribute: true));

        var target = Substitute.For<IDataverseProvider>();
        target.GetEntityMetadataAsync(
           "contact",
           Arg.Any<CancellationToken>()
        ).Returns(CreateContactMetadata(includeSourceOnlyAttribute: false));

        var service = new EntityService(
           Substitute.For<ILogger>(),
           target,
           source
        );

        var columnSet = await service.GetValidColumnsAsync(
           "contact",
           TestContext.Current.CancellationToken
        );

        Assert.NotNull(columnSet.Columns);
        Assert.Contains("fullname", columnSet.Columns);
        Assert.DoesNotContain(sourceOnlyAttribute, columnSet.Columns);
    }

    [Fact]
    public async Task PrepareEntityForTargetAsync_OmitsAttributesMissingOnTarget()
    {
        const string sourceOnlyAttribute = "fw_oppviewmode";

        var targetMetadata = CreateContactMetadata(includeSourceOnlyAttribute: false);
        var service = new EntityService(Substitute.For<ILogger>());

        var sourceEntity = new Entity("contact", Guid.NewGuid())
        {
            ["fullname"] = "Example Contact",
            [sourceOnlyAttribute] = 0
        };

        var prepared = await service.PrepareEntityForTargetAsync(
           sourceEntity,
           targetMetadata,
           new SyncOptions(),
           Substitute.For<IUserService>(),
           new ConcurrentDictionary<string, Guid>(),
           TestContext.Current.CancellationToken
        );

        Assert.Equal("Example Contact", prepared.GetAttributeValue<string>("fullname"));
        Assert.False(prepared.Contains(sourceOnlyAttribute));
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

    private static EntityMetadata CreateAccountMetadata(bool includeSalesOnlyAttribute)
    {
        var attributes = new List<AttributeMetadata>
        {
            CreateSyncableAttribute("accountid"),
            CreateSyncableAttribute("name")
        };

        if (includeSalesOnlyAttribute)
            attributes.Add(CreateSyncableAttribute("defaultpricelevelid"));

        var metadata = new EntityMetadata
        {
            LogicalName = "account"
        };

        SetMetadataProperty(metadata, nameof(EntityMetadata.PrimaryIdAttribute), "accountid");
        SetMetadataProperty(metadata, nameof(EntityMetadata.PrimaryNameAttribute), "name");
        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           metadata,
           attributes.ToArray()
        );

        return metadata;
    }

    private static EntityMetadata CreateContactMetadata(bool includeSourceOnlyAttribute)
    {
        var attributes = new List<AttributeMetadata>
        {
            CreateSyncableAttribute("contactid"),
            CreateSyncableAttribute("fullname")
        };

        if (includeSourceOnlyAttribute)
            attributes.Add(CreateSyncableAttribute("fw_oppviewmode"));

        var metadata = new EntityMetadata
        {
            LogicalName = "contact"
        };

        SetMetadataProperty(metadata, nameof(EntityMetadata.PrimaryIdAttribute), "contactid");
        SetMetadataProperty(metadata, nameof(EntityMetadata.PrimaryNameAttribute), "fullname");
        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           metadata,
           attributes.ToArray()
        );

        return metadata;
    }

    private static StringAttributeMetadata CreateSyncableAttribute(string logicalName)
    {
        var attribute = new StringAttributeMetadata
        {
            LogicalName = logicalName
        };

        SetMetadataProperty(attribute, nameof(AttributeMetadata.IsLogical), false);
        SetMetadataProperty(attribute, nameof(AttributeMetadata.IsValidForRead), true);
        SetMetadataProperty(attribute, nameof(AttributeMetadata.IsValidForCreate), true);
        SetMetadataProperty(attribute, nameof(AttributeMetadata.IsValidForUpdate), true);

        return attribute;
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
       object metadata,
       string propertyName,
       bool value
    )
    {
        metadata.GetType().GetProperty(propertyName)?.SetValue(
           metadata,
           value
        );
    }

    private static void SetMetadataProperty(
       object metadata,
       string propertyName,
       string value
    )
    {
        metadata.GetType().GetProperty(propertyName)?.SetValue(
           metadata,
           value
        );
    }
}
