using dvmig.Core.Interfaces;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class SyncEngineTests
{
    private readonly IDataverseProvider _source;
    private readonly IDataverseProvider _target;
    private readonly IUserService _userResolver;
    private readonly ILogger _logger;
    private readonly SyncEngine _engine;

    public SyncEngineTests()
    {
        _source = Substitute.For<IDataverseProvider>();
        _target = Substitute.For<IDataverseProvider>();
        _userResolver = Substitute.For<IUserService>();
        _logger = Substitute.For<ILogger>();

        _target.RetrieveMultipleAsync(
           Arg.Any<QueryExpression>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        var defaultMetadata = new EntityMetadata();

        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           defaultMetadata,
           Array.Empty<AttributeMetadata>()
        );

        _target.GetEntityMetadataAsync(
           Arg.Any<string>(),
           Arg.Any<CancellationToken>()
        ).Returns(defaultMetadata);

        _source.GetEntityMetadataAsync(
           Arg.Any<string>(),
           Arg.Any<CancellationToken>()
        ).Returns(defaultMetadata);

        var entityService = new EntityService(
           _logger,
           _target,
           _source
        );
        var syncStateService = new SyncStateService();

        _engine = new SyncEngine(
           _source,
           _target,
           _userResolver,
           _logger,
           entityService,
           syncStateService
        );

        _userResolver.MapUserAsync(
           Arg.Any<EntityReference>(),
           Arg.Any<CancellationToken>()
        ).Returns(callInfo => callInfo.ArgAt<EntityReference>(0));
    }

    [Fact]
    public async Task SyncRecordAsync_StripReadOnly_OnForbidden()
    {
        var accountId = Guid.NewGuid();

        var account = new Entity(
           DataverseEntities.Account.Name,
           accountId
        );

        account[DataverseAttributes.Name] = "Test Account";
        account["readonlyfield"] = "Value";

        int callCount = 0;

        _target.CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    DataverseEntities.Account.Name
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(callInfo =>
        {
            callCount++;

            var e = callInfo.ArgAt<Entity>(0);
            if (e.Attributes.Contains("readonlyfield"))
            {
                throw new InvalidOperationException(
                   "The property 'readonlyfield' cannot be modified."
                );
            }

            return Task.FromResult(accountId);
        });

        var options = new SyncOptions();

        var (result, _) = await _engine.SyncRecordAsync(
           account,
           options,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task SyncRecordAsync_StripsAttributeMissingOnTargetEntity()
    {
        var contactId = Guid.NewGuid();

        var contact = new Entity(DataverseEntities.Contact.Name, contactId)
        {
            [DataverseAttributes.FullName] = "Test Contact",
            ["fw_oppviewmode"] = 0
        };

        var targetMetadata = CreateContactMetadataForSync(
           includeFwOppViewMode: false
        );

        _target.GetEntityMetadataAsync(
           DataverseEntities.Contact.Name,
           Arg.Any<CancellationToken>()
        ).Returns(targetMetadata);

        int callCount = 0;

        _target.CreateAsync(
           Arg.Is<Entity>(e => e.LogicalName == DataverseEntities.Contact.Name),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(callInfo =>
        {
            callCount++;

            var entity = callInfo.ArgAt<Entity>(0);

            if (entity.Attributes.Contains("fw_oppviewmode"))
            {
                throw new InvalidOperationException(
                   "'contact' entity doesn't contain attribute with " +
                   "Name = 'fw_oppviewmode' and NameMapping = 'Logical' " +
                   "(look up attribute by name is case-sensitive)."
                );
            }

            return Task.FromResult(contactId);
        });

        var (result, failureMessage) = await _engine.SyncRecordAsync(
           contact,
           new SyncOptions(),
           TestContext.Current.CancellationToken
        );

        Assert.True(result, failureMessage);
        Assert.Equal(1, callCount);
        await _target.Received(1).CreateAsync(
           Arg.Is<Entity>(e => !e.Attributes.Contains("fw_oppviewmode")),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncRecordAsync_SyncDependency_WhenMissing()
    {
        var accountId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        var contact = new Entity(
           DataverseEntities.Contact.Name,
           contactId
        );

        contact[DataverseAttributes.ParentCustomerId] =
           new EntityReference(
              DataverseEntities.Account.Name,
              accountId
           );

        var account = new Entity(
           DataverseEntities.Account.Name,
           accountId
        );

        account[DataverseAttributes.Name] = "Test Account";

        int contactCreateCalls = 0;

        _target.CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    DataverseEntities.Contact.Name
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(callInfo =>
        {
            contactCreateCalls++;

            if (contactCreateCalls == 1)
            {
                throw new InvalidOperationException(
                   "account with Id=" + accountId + " does not exist"
                );
            }

            return Task.FromResult(contactId);
        });

        _source.RetrieveAsync(
           DataverseEntities.Account.Name,
           accountId,
           Arg.Any<string[]>(),
           Arg.Any<CancellationToken>()
        ).Returns(account);

        _target.CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    DataverseEntities.Account.Name
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(accountId);

        var options = new SyncOptions();

        var (result, _) = await _engine.SyncRecordAsync(
           contact,
           options,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
        Assert.Equal(2, contactCreateCalls);

        await _target.Received().CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    DataverseEntities.Account.Name
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncRecordAsync_CallAssociate_WhenEntityIsIntersect()
    {
        var relName = "new_account_contact";
        var accountId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        var intersectEntity = new Entity(relName, Guid.NewGuid());

        intersectEntity["accountid"] = new EntityReference(
           DataverseEntities.Account.Name,
           accountId
        );

        intersectEntity["contactid"] = new EntityReference(
           DataverseEntities.Contact.Name,
           contactId
        );

        var metadata = new Microsoft.Xrm.Sdk.Metadata.EntityMetadata
        {
            LogicalName = relName
        };

        typeof(Microsoft.Xrm.Sdk.Metadata.EntityMetadata)
           .GetProperty(nameof(metadata.IsIntersect))
           ?.SetValue(metadata, true);

        _target.GetEntityMetadataAsync(
           relName,
           Arg.Any<CancellationToken>()
        ).Returns(metadata);

        _target.ExecuteAsync(
           Arg.Any<AssociateRequest>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(new AssociateResponse());

        var options = new SyncOptions();

        var (result, _) = await _engine.SyncRecordAsync(
           intersectEntity,
           options,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);

        await _target.Received().ExecuteAsync(
           Arg.Any<AssociateRequest>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncRecordAsync_MapUser_WhenAttributeIsUserField()
    {
        var sourceUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        var sourceUserRef = new EntityReference(
           DataverseEntities.SystemUser.Name,
           sourceUserId
        );

        var targetUserRef = new EntityReference(
           DataverseEntities.SystemUser.Name,
           targetUserId
        );

        var account = new Entity(
           DataverseEntities.Account.Name,
           Guid.NewGuid()
        );

        account[DataverseAttributes.OwnerId] = sourceUserRef;

        _userResolver.MapUserAsync(
           sourceUserRef,
           Arg.Any<CancellationToken>()
        ).Returns(targetUserRef);

        _target.CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(account.Id);

        var options = new SyncOptions();

        await _engine.SyncRecordAsync(
           account,
           options,
           TestContext.Current.CancellationToken
        );

        await _target.Received().CreateAsync(
           Arg.Is<Entity>(
              e =>
                 ((EntityReference)
                    e[DataverseAttributes.OwnerId]).Id ==
                    targetUserId
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncRecordAsync_UpdatesExisting_OnDuplicate()
    {
        var accountId = Guid.NewGuid();

        var account = new Entity(
           DataverseEntities.Account.Name,
           accountId
        )
        {
            [DataverseAttributes.Name] = "Existing Account",
            [DataverseAttributes.Telephone1] = "12345"
        };

        int createCalls = 0;

        _target.CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(callInfo =>
        {
            createCalls++;

            return Task.FromException<Guid>(
               new InvalidOperationException(
                  $"A record with this ID " +
                  $"{ErrorKeywords.AlreadyExists}."
               )
            );
        });

        _target.UpdateAsync(
           Arg.Is<Entity>(e => e.Id == accountId),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(Task.CompletedTask);

        var options = new SyncOptions();

        var (result, _) = await _engine.SyncRecordAsync(
           account,
           options,
           TestContext.Current.CancellationToken
        );

        Assert.True(result);
        Assert.Equal(1, createCalls);

        await _target.Received().UpdateAsync(
           Arg.Is<Entity>(
              e =>
                 (string)
                    e[DataverseAttributes.Telephone1] ==
                       "12345"
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncRecordAsync_StripsRegarding_OnMissingPrivilege()
    {
        var taskId = Guid.NewGuid();
        var caseId = Guid.NewGuid();

        var task = new Entity(DataverseEntities.Task.Name, taskId)
        {
            [DataverseAttributes.Subject] = "Regarding case",
            [DataverseAttributes.RegardingObjectId] =
               new EntityReference("fw_case", caseId)
        };

        var metadata = new EntityMetadata
        {
            LogicalName = DataverseEntities.Task.Name
        };

        _target.GetEntityMetadataAsync(
           DataverseEntities.Task.Name,
           Arg.Any<CancellationToken>()
        ).Returns(metadata);

        var createCalls = 0;

        _target.CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(_ =>
        {
            createCalls++;

            if (createCalls == 1)
            {
                return Task.FromException<Guid>(
                   new InvalidOperationException(
                      "Principal user is missing prvReadfw_case privilege"
                   )
                );
            }

            return Task.FromResult(taskId);
        });

        var options = new SyncOptions
        {
            StripMissingDependencies = true
        };

        var (success, _) = await _engine.SyncRecordAsync(
           task,
           options,
           TestContext.Current.CancellationToken
        );

        Assert.True(success);
        Assert.Equal(2, createCalls);

        await _target.Received(2).CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncRecordAsync_UpdatesExistingTargetRow_WhenSameIdAlreadyPresent()
    {
        var accountId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        var contact = new Entity(DataverseEntities.Contact.Name, contactId)
        {
            [DataverseAttributes.FirstName] = "Simon",
            [DataverseAttributes.ParentCustomerId] =
               new EntityReference(
                  DataverseEntities.Account.Name,
                  accountId
               )
        };

        var metadata = new EntityMetadata
        {
            LogicalName = DataverseEntities.Contact.Name
        };

        _target.GetEntityMetadataAsync(
           DataverseEntities.Contact.Name,
           Arg.Any<CancellationToken>()
        ).Returns(metadata);

        _target.CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(
           Task.FromException<Guid>(
              new InvalidOperationException(
                 $"Record {ErrorKeywords.AlreadyExists}."
              )
           )
        );

        _target.UpdateAsync(
           Arg.Is<Entity>(e =>
              e.Id == contactId &&
              e.Contains(DataverseAttributes.ParentCustomerId)),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(Task.CompletedTask);

        var syncState = new SyncStateService();
        syncState.SeedExistingTargetIds(
           DataverseEntities.Contact.Name,
           [contactId]
        );

        var entityService = new EntityService(_logger, _target, _source);

        var engine = new SyncEngine(
           _source,
           _target,
           _userResolver,
           _logger,
           entityService,
           syncState
        );

        var (success, _) = await engine.SyncRecordAsync(
           contact,
           new SyncOptions(),
           TestContext.Current.CancellationToken
        );

        Assert.True(success);

        await _target.Received().UpdateAsync(
           Arg.Is<Entity>(e =>
              e.Id == contactId &&
              e.Contains(DataverseAttributes.ParentCustomerId)),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    [Fact]
    public async Task SyncAsync_RegistersFailureRecord_WhenCreateFails()
    {
        var accountId = Guid.NewGuid();

        var account = new Entity(
           DataverseEntities.Account.Name,
           accountId
        )
        {
            [DataverseAttributes.Name] = "Failure Account"
        };

        var metadata = new Microsoft.Xrm.Sdk.Metadata.EntityMetadata
        {
            LogicalName = DataverseEntities.Account.Name
        };

        _target.GetEntityMetadataAsync(
           DataverseEntities.Account.Name,
           Arg.Any<CancellationToken>()
        ).Returns(metadata);

        _target.CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    DataverseEntities.Account.Name
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns<Task<Guid>>(_ =>
           Task.FromException<Guid>(
              new InvalidOperationException("Create failed")
           )
        );

        _target.CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    MigrationFailure.EntityLogicalName
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(Guid.NewGuid());

        var options = new SyncOptions();

        await _engine.SyncRecordAndReportAsync(
           account,
           options,
           null,
           TestContext.Current.CancellationToken
        );

        await _target.Received().CreateAsync(
           Arg.Is<Entity>(
              e =>
                 e.LogicalName ==
                    MigrationFailure.EntityLogicalName
           ),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        );
    }

    private static EntityMetadata CreateContactMetadataForSync(
       bool includeFwOppViewMode
    )
    {
        var attributes = new List<AttributeMetadata>
        {
            CreateStringAttribute("contactid"),
            CreateStringAttribute("fullname")
        };

        if (includeFwOppViewMode)
            attributes.Add(CreateStringAttribute("fw_oppviewmode"));

        var metadata = new EntityMetadata
        {
            LogicalName = DataverseEntities.Contact.Name
        };

        typeof(EntityMetadata).GetProperty(nameof(EntityMetadata.PrimaryIdAttribute))
           ?.SetValue(metadata, "contactid");

        typeof(EntityMetadata).GetProperty(nameof(EntityMetadata.PrimaryNameAttribute))
           ?.SetValue(metadata, "fullname");

        typeof(EntityMetadata).GetProperty(nameof(EntityMetadata.Attributes))
           ?.SetValue(metadata, attributes.ToArray());

        return metadata;
    }

    private static StringAttributeMetadata CreateStringAttribute(string logicalName)
    {
        var attribute = new StringAttributeMetadata
        {
            LogicalName = logicalName
        };

        typeof(AttributeMetadata).GetProperty(nameof(AttributeMetadata.IsLogical))
           ?.SetValue(attribute, false);

        typeof(AttributeMetadata).GetProperty(nameof(AttributeMetadata.IsValidForRead))
           ?.SetValue(attribute, true);

        typeof(AttributeMetadata).GetProperty(nameof(AttributeMetadata.IsValidForCreate))
           ?.SetValue(attribute, true);

        typeof(AttributeMetadata).GetProperty(nameof(AttributeMetadata.IsValidForUpdate))
           ?.SetValue(attribute, true);

        return attribute;
    }
}
