using dvmig.Core.Interfaces;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class CircularDependencyTests
{
    private readonly IDataverseProvider _source;
    private readonly IDataverseProvider _target;
    private readonly IUserService _userResolver;
    private readonly ILogger _logger;
    private readonly SyncEngine _engine;
    private readonly SyncStateService _syncStateService;

    public CircularDependencyTests()
    {
        _source = Substitute.For<IDataverseProvider>();
        _target = Substitute.For<IDataverseProvider>();
        _userResolver = Substitute.For<IUserService>();
        _logger = Substitute.For<ILogger>();

        _target.GetEntityMetadataAsync(
           Arg.Any<string>(),
           Arg.Any<CancellationToken>()
        ).Returns(callInfo =>
        {
            var logicalName = callInfo.ArgAt<string>(0);
            return Task.FromResult<EntityMetadata?>(
               new EntityMetadata { LogicalName = logicalName }
            );
        });

        var entityService = new EntityService(
           _logger,
           _target,
           _source
        );
        _syncStateService = new SyncStateService();

        _engine = new SyncEngine(
           _source,
           _target,
           _userResolver,
           _logger,
           entityService,
           _syncStateService
        );

        _userResolver.MapUserAsync(
           Arg.Any<EntityReference>(),
           Arg.Any<CancellationToken>()
        ).Returns(callInfo => callInfo.ArgAt<EntityReference>(0));
    }

    [Fact]
    public async Task
       SyncRecordAsync_ShouldHandleCircularDependency_AndPopulateAllFields()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var contactId = Guid.NewGuid();

        var account = new Entity("account", accountId);
        account["name"] = "Account A";
        account["primarycontactid"] = new EntityReference("contact", contactId);

        var contact = new Entity("contact", contactId);
        contact["lastname"] = "Contact C";
        contact["parentcustomerid"] = new EntityReference("account", accountId);

        _source.RetrieveAsync(
           "contact",
           contactId,
           null,
           Arg.Any<CancellationToken>()
        ).Returns(contact);
        _source.RetrieveAsync(
           "account",
           accountId,
           null,
           Arg.Any<CancellationToken>()
        ).Returns(account);

        bool accountCreated = false;
        bool contactCreated = false;
        bool accountUpdatedWithContact = false;

        _target.CreateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(callInfo =>
        {
            var e = callInfo.ArgAt<Entity>(0);
            if (e.LogicalName == "account")
            {
                if (e.Contains("primarycontactid") && !contactCreated)
                {
                    throw new InvalidOperationException(
                       $"Entity contact With Id = {contactId} " +
                       $"{ErrorKeywords.DoesNotExist}"
                    );
                }
                accountCreated = true;
                return Task.FromResult(accountId);
            }
            if (e.LogicalName == "contact")
            {
                if (e.Contains("parentcustomerid") && !accountCreated)
                {
                    throw new InvalidOperationException(
                       $"Entity account With Id = {accountId} " +
                       $"{ErrorKeywords.DoesNotExist}"
                    );
                }
                contactCreated = true;
                return Task.FromResult(contactId);
            }
            return Task.FromResult(Guid.NewGuid());
        });

        _target.UpdateAsync(
           Arg.Any<Entity>(),
           Arg.Any<CancellationToken>(),
           Arg.Any<Guid?>()
        ).Returns(callInfo =>
        {
            var e = callInfo.ArgAt<Entity>(0);
            if (e.LogicalName == "account" && e.Contains("primarycontactid"))
            {
                accountUpdatedWithContact = true;
            }
            return Task.CompletedTask;
        });

        var options = new SyncOptions { StripMissingDependencies = true };

        // Act
        await _engine.SyncRecordAsync(
           account,
           options,
           TestContext.Current.CancellationToken
        );

        // Assert
        Assert.True(accountCreated, "Account should be created");
        Assert.True(contactCreated, "Contact should be created");
        Assert.True(
           accountUpdatedWithContact,
           "Account should be updated with Primary Contact"
        );
    }
}
