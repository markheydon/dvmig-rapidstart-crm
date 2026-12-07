using dvmig.Core.Interfaces;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using NSubstitute;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class UserResolverTests
{
    private readonly IDataverseProvider _source;
    private readonly IDataverseProvider _target;
    private readonly ILogger _logger;
    private readonly UserService _resolver;

    public UserResolverTests()
    {
        _source = Substitute.For<IDataverseProvider>();
        _target = Substitute.For<IDataverseProvider>();
        _logger = Substitute.For<ILogger>();

        _resolver = new UserService(
           _logger,
           _source,
           _target
        );
    }

    [Fact]
    public async Task MapUserAsync_ReturnsNull_WhenSourceUserIsNull()
    {
        var result = await _resolver.MapUserAsync(
           null,
           TestContext.Current.CancellationToken
        );

        Assert.Null(result);
    }

    [Fact]
    public async Task MapUserAsync_ReturnsCachedMapping_WhenPreviouslyMapped()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        _resolver.AddManualMapping(sourceId, targetId);

        var sourceRef = new EntityReference(
           DataverseEntities.SystemUser.Name,
           sourceId
        );

        var result = await _resolver.MapUserAsync(
           sourceRef,
           TestContext.Current.CancellationToken
        );

        Assert.NotNull(result);
        Assert.Equal(targetId, result.Id);

        Assert.Equal(
           DataverseEntities.SystemUser.Name,
           result.LogicalName
        );
    }

    [Fact]
    public async Task MapUserAsync_ReturnsNull_WhenSourceUserNotFound()
    {
        var sourceId = Guid.NewGuid();

        var sourceRef = new EntityReference(
           DataverseEntities.SystemUser.Name,
           sourceId
        );

        _source.RetrieveAsync(
           DataverseEntities.SystemUser.Name,
           sourceId,
           Arg.Any<string[]>(),
           Arg.Any<CancellationToken>()
        ).Returns((Entity?)null);

        var result = await _resolver.MapUserAsync(
           sourceRef,
           TestContext.Current.CancellationToken
        );

        Assert.Null(result);
    }

    [Fact]
    public async Task MapUserAsync_MapsByInternalEmailAddress()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        var sourceRef = new EntityReference(
           DataverseEntities.SystemUser.Name,
           sourceId
        );

        var sourceEntity = new Entity(
           DataverseEntities.SystemUser.Name,
           sourceId
        );

        sourceEntity[
           DataverseAttributes.InternalEmailAddress
        ] = "test@example.com";

        var targetEntity = new Entity(
           DataverseEntities.SystemUser.Name,
           targetId
        );

        var targetCollection = new EntityCollection(new[] { targetEntity });

        _source.RetrieveAsync(
           DataverseEntities.SystemUser.Name,
           sourceId,
           Arg.Any<string[]>(),
           Arg.Any<CancellationToken>()
        ).Returns(sourceEntity);

        _target.RetrieveMultipleAsync(
           Arg.Is<QueryByAttribute>(
              q =>
                 q.Attributes.Contains(
                    DataverseAttributes.InternalEmailAddress
                 ) &&
                 q.Values.Contains("test@example.com")
           ),
           Arg.Any<CancellationToken>()
        ).Returns(targetCollection);

        var result = await _resolver.MapUserAsync(
           sourceRef,
           TestContext.Current.CancellationToken
        );

        Assert.NotNull(result);
        Assert.Equal(targetId, result.Id);
    }

    [Fact]
    public async Task MapUserAsync_MapsByDomainName_WhenEmailNotFound()
    {
        var sourceId = Guid.NewGuid();
        var targetId = Guid.NewGuid();

        var sourceRef = new EntityReference(
           DataverseEntities.SystemUser.Name,
           sourceId
        );

        var sourceEntity = new Entity(
           DataverseEntities.SystemUser.Name,
           sourceId
        );

        sourceEntity[DataverseAttributes.DomainName] =
           "domain\\user";

        var targetCollection = new EntityCollection(
           new[]
           {
           new Entity(
              DataverseEntities.SystemUser.Name,
              targetId
           )
           }
        );

        var emptyCollection = new EntityCollection();

        _source.RetrieveAsync(
           DataverseEntities.SystemUser.Name,
           sourceId,
           Arg.Any<string[]>(),
           Arg.Any<CancellationToken>()
        ).Returns(sourceEntity);

        _target.RetrieveMultipleAsync(
           Arg.Is<QueryByAttribute>(
              q =>
                 q.Attributes.Contains(
                    DataverseAttributes.InternalEmailAddress
                 )
           ),
           Arg.Any<CancellationToken>()
        ).Returns(emptyCollection);

        _target.RetrieveMultipleAsync(
           Arg.Is<QueryByAttribute>(
              q =>
                 q.Attributes.Contains(
                    DataverseAttributes.DomainName
                 ) &&
                 q.Values.Contains("domain\\user")
           ),
           Arg.Any<CancellationToken>()
        ).Returns(targetCollection);

        var result = await _resolver.MapUserAsync(
           sourceRef,
           TestContext.Current.CancellationToken
        );

        Assert.NotNull(result);
        Assert.Equal(targetId, result.Id);
    }

    [Fact]
    public async Task MapAllSourceUsersAsync_MapsActiveUsers()
    {
        var sourceUserId = Guid.NewGuid();
        var targetUserId = Guid.NewGuid();

        var sourceUser = new Entity(
           DataverseEntities.SystemUser.Name,
           sourceUserId
        );

        sourceUser[DataverseAttributes.FullName] =
           "Source User";

        sourceUser[DataverseAttributes.InternalEmailAddress] =
           "test@example.com";

        sourceUser[DataverseAttributes.AccessMode] =
           new OptionSetValue(0);

        var sourceCollection = new EntityCollection(new[] { sourceUser });

        _source.RetrieveMultipleAsync(
           Arg.Any<QueryExpression>(),
           Arg.Any<CancellationToken>()
        ).Returns(sourceCollection);

        var targetUser = new Entity(
           DataverseEntities.SystemUser.Name,
           targetUserId
        );

        targetUser[DataverseAttributes.FullName] =
           "Target User";

        var targetCollection = new EntityCollection(new[] { targetUser });

        _target.RetrieveMultipleAsync(
           Arg.Any<QueryByAttribute>(),
           Arg.Any<CancellationToken>()
        ).Returns(targetCollection);

        await _resolver.MapAllSourceUsersAsync(
           TestContext.Current.CancellationToken
        );

        var summaries = await _resolver.GetMappingSummaryAsync(
           TestContext.Current.CancellationToken
        );
        Assert.Single(summaries);
        Assert.Equal("Source User", summaries[0].SourceName);
        Assert.Equal("Target User", summaries[0].TargetName);
        Assert.Equal(UserMappingStatus.Mapped, summaries[0].Status);
        Assert.True(summaries[0].IsHuman);
    }

    [Fact]
    public async Task MapAllSourceUsersAsync_IdentifiesSystemUsers()
    {
        var sourceUserId = Guid.NewGuid();

        var sourceUser = new Entity(
           DataverseEntities.SystemUser.Name,
           sourceUserId
        );

        sourceUser[DataverseAttributes.FullName] =
           "# Agent 365";

        sourceUser[DataverseAttributes.InternalEmailAddress] =
           "agent@example.com";

        sourceUser[DataverseAttributes.AccessMode] =
           new OptionSetValue(3);

        var sourceCollection = new EntityCollection(new[] { sourceUser });

        _source.RetrieveMultipleAsync(
           Arg.Any<QueryExpression>(),
           Arg.Any<CancellationToken>()
        ).Returns(sourceCollection);

        _target.RetrieveMultipleAsync(
           Arg.Any<QueryByAttribute>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        await _resolver.MapAllSourceUsersAsync(
           TestContext.Current.CancellationToken
        );

        var summaries = await _resolver.GetMappingSummaryAsync(
           TestContext.Current.CancellationToken
        );
        Assert.Single(summaries);
        Assert.False(summaries[0].IsHuman);
    }

    [Fact]
    public async Task GetMappingSummary_ReturnsUnmapped_WhenResolutionFails()
    {
        var sourceUserId = Guid.NewGuid();

        var sourceUser = new Entity(
           DataverseEntities.SystemUser.Name,
           sourceUserId
        );

        sourceUser[DataverseAttributes.FullName] =
           "Lonely User";

        var sourceCollection = new EntityCollection(new[] { sourceUser });

        _source.RetrieveMultipleAsync(
           Arg.Any<QueryExpression>(),
           Arg.Any<CancellationToken>()
        ).Returns(sourceCollection);

        _target.RetrieveMultipleAsync(
           Arg.Any<QueryByAttribute>(),
           Arg.Any<CancellationToken>()
        ).Returns(new EntityCollection());

        await _resolver.MapAllSourceUsersAsync(
           TestContext.Current.CancellationToken
        );

        var summaries = await _resolver.GetMappingSummaryAsync(
           TestContext.Current.CancellationToken
        );
        Assert.Single(summaries);
        Assert.Equal("Lonely User", summaries[0].SourceName);
        Assert.Equal(UserMappingStatus.Unmapped, summaries[0].Status);
        Assert.Equal(Guid.Empty, summaries[0].TargetId);
    }
}
