using dvmig.Core.Shared;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Tests;

public class SyncQueryBuilderTests
{
    [Fact]
    public void ApplyOpenRecordsFilter_AddsStateCodeZero_WhenMetadataHasState()
    {
        var query = new QueryExpression("account");
        var meta = CreateMetadataWithStateCode();
        var options = new SyncOptions { MigrateOpenRecordsOnly = true };

        SyncQueryBuilder.ApplyOpenRecordsFilter(query, meta, options);

        Assert.True(ContainsStateCodeEqualsZero(query.Criteria));
    }

    [Fact]
    public void ApplyOpenRecordsFilter_NoOp_ForKnownActivityEntity()
    {
        var query = new QueryExpression("email");
        var meta = CreateMetadataWithStateCode("email");
        var options = new SyncOptions { MigrateOpenRecordsOnly = true };

        SyncQueryBuilder.ApplyOpenRecordsFilter(query, meta, options);

        Assert.False(ContainsStateCodeEqualsZero(query.Criteria));
    }

    [Fact]
    public void ApplyOpenRecordsFilter_NoOp_WhenOptionDisabled()
    {
        var query = new QueryExpression("account");
        var meta = CreateMetadataWithStateCode();
        var options = new SyncOptions { MigrateOpenRecordsOnly = false };

        SyncQueryBuilder.ApplyOpenRecordsFilter(query, meta, options);

        Assert.False(ContainsStateCodeEqualsZero(query.Criteria));
    }

    [Fact]
    public void ApplyOpenRecordsFilter_NoOp_WhenEntityHasNoStateCode()
    {
        var query = new QueryExpression("custom_entity");
        var meta = new EntityMetadata { LogicalName = "custom_entity" };

        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           meta,
           Array.Empty<AttributeMetadata>()
        );

        var options = new SyncOptions { MigrateOpenRecordsOnly = true };

        SyncQueryBuilder.ApplyOpenRecordsFilter(query, meta, options);

        Assert.False(ContainsStateCodeEqualsZero(query.Criteria));
    }

    [Fact]
    public void ApplyOpenRecordsFilter_PreservesExistingCriteria_WithAnd()
    {
        var query = new QueryExpression("account")
        {
            Criteria = new FilterExpression
            {
                Conditions =
            {
               new ConditionExpression(
                  DataverseAttributes.Name,
                  ConditionOperator.NotNull
               )
            }
            }
        };

        var meta = CreateMetadataWithStateCode();
        var options = new SyncOptions { MigrateOpenRecordsOnly = true };

        SyncQueryBuilder.ApplyOpenRecordsFilter(query, meta, options);

        Assert.Equal(LogicalOperator.And, query.Criteria.FilterOperator);
        Assert.Equal(2, query.Criteria.Filters.Count);
        Assert.True(ContainsStateCodeEqualsZero(query.Criteria));
    }

    private static bool ContainsStateCodeEqualsZero(FilterExpression? criteria)
    {
        if (criteria == null)
            return false;

        foreach (var condition in criteria.Conditions)
        {
            if (condition.AttributeName == DataverseAttributes.StateCode &&
                condition.Operator == ConditionOperator.Equal &&
                condition.Values.Count > 0 &&
                condition.Values[0] is int value &&
                value == SyncQueryBuilder.OpenStateCodeValue)
            {
                return true;
            }
        }

        foreach (var filter in criteria.Filters)
        {
            if (ContainsStateCodeEqualsZero(filter))
                return true;
        }

        return false;
    }

    [Fact]
    public void IsActivityEntity_UsesMetadataWhenNotInCatalog()
    {
        var meta = new EntityMetadata { LogicalName = "custom_activity" };

        typeof(EntityMetadata).GetProperty(nameof(EntityMetadata.IsActivity))?
           .SetValue(meta, true);

        Assert.True(
           SyncQueryBuilder.IsActivityEntity("custom_activity", meta)
        );
    }

    [Fact]
    public void DataverseEntities_TryGetByLogicalName_ResolvesAccount()
    {
        Assert.True(
           DataverseEntities.TryGetByLogicalName("account", out var entity)
        );

        Assert.False(entity.IsActivityEntity);
    }

    private static EntityMetadata CreateMetadataWithStateCode(
       string logicalName = "account"
    )
    {
        var state = new StateAttributeMetadata
        {
            LogicalName = DataverseAttributes.StateCode
        };

        typeof(AttributeMetadata).GetProperty(nameof(AttributeMetadata.IsValidForRead))?
           .SetValue(state, true);

        var metadata = new EntityMetadata { LogicalName = logicalName };

        typeof(EntityMetadata).GetProperty("Attributes")?.SetValue(
           metadata,
           new AttributeMetadata[] { state }
        );

        return metadata;
    }
}
