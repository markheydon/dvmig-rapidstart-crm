using dvmig.Core.Shared;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Core.Synchronization;

/// <summary>
/// Builds and augments <see cref="QueryExpression"/> instances for sync.
/// </summary>
public static class SyncQueryBuilder
{
    /// <summary>
    /// Programme default for "open" records on entities that use state.
    /// </summary>
    public const int OpenStateCodeValue = 0;

    /// <summary>
    /// Adds a source <c>statecode = 0</c> constraint when the option is
    /// enabled and metadata includes a readable state attribute.
    /// </summary>
    public static void ApplyOpenRecordsFilter(
       QueryExpression query,
       EntityMetadata? sourceMeta,
       SyncOptions options
    )
    {
        if (!options.MigrateOpenRecordsOnly)
            return;

        if (!EntityHasReadableStateCode(sourceMeta))
            return;

        var stateCondition = new ConditionExpression(
           DataverseAttributes.StateCode,
           ConditionOperator.Equal,
           OpenStateCodeValue
        );

        var openFilter = new FilterExpression
        {
            Conditions = { stateCondition }
        };

        if (query.Criteria == null ||
            query.Criteria.Conditions.Count == 0 &&
            query.Criteria.Filters.Count == 0)
        {
            query.Criteria = openFilter;

            return;
        }

        query.Criteria = new FilterExpression(LogicalOperator.And)
        {
            Filters =
        {
           query.Criteria,
           openFilter
        }
        };
    }

    /// <summary>
    /// Creates a minimal id-only query with paging for preflight id collection.
    /// </summary>
    public static QueryExpression CreateIdOnlyQuery(string logicalName)
    {
        return new QueryExpression(logicalName)
        {
            ColumnSet = new ColumnSet(false)
        };
    }

    private static bool EntityHasReadableStateCode(EntityMetadata? sourceMeta)
    {
        if (sourceMeta?.Attributes == null)
            return false;

        return sourceMeta.Attributes.Any(a =>
           string.Equals(
              a.LogicalName,
              DataverseAttributes.StateCode,
              StringComparison.OrdinalIgnoreCase
           ) &&
           a.IsValidForRead == true);
    }
}
