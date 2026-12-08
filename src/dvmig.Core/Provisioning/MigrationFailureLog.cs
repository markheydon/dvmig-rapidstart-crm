using dvmig.Core.Interfaces;
using dvmig.Core.Providers;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Core.Provisioning;

/// <summary>
/// Target-only operations against the <c>dm_migrationfailure</c> table.
/// </summary>
public static class MigrationFailureLog
{
    public static async Task<bool> IsInitializedAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    )
    {
        try
        {
            var meta = await target.GetEntityMetadataAsync(
               MigrationFailure.EntityLogicalName,
               ct
            );

            if (MigrationFailureSchema.IsReady(meta))
                return true;
        }
        catch (Exception ex) when (ex.IsNotFoundException())
        {
            return false;
        }
        catch
        {
            // Metadata unavailable (for example prvReadEntity): probe data access.
        }

        return await ProbeSchemaAsync(target, ct);
    }

    private static async Task<bool> ProbeSchemaAsync(
       IDataverseProvider target,
       CancellationToken ct
    )
    {
        try
        {
            var query = new QueryExpression(
               MigrationFailure.EntityLogicalName
            )
            {
                ColumnSet = new ColumnSet(
                  MigrationFailure.Name,
                  MigrationFailure.SourceId,
                  MigrationFailure.EntityLogicalNameAttr,
                  MigrationFailure.ErrorMessage,
                  MigrationFailure.Timestamp
               ),
                TopCount = 1
            };

            await target.RetrieveMultipleAsync(query, ct);

            return true;
        }
        catch (Exception ex) when (
           ex.IsNotFoundException() ||
           ex.Message.Contains(
              ErrorKeywords.DoesNotExist,
              StringComparison.OrdinalIgnoreCase
           )
        )
        {
            return false;
        }
    }

    public static async Task<List<MigrationFailureRecord>> GetFailuresAsync(
       IDataverseProvider target,
       string? entityLogicalName = null,
       CancellationToken ct = default
    )
    {
        var query = new QueryExpression(
           MigrationFailure.EntityLogicalName
        )
        {
            ColumnSet = new ColumnSet(
              MigrationFailure.SourceId,
              MigrationFailure.EntityLogicalNameAttr,
              MigrationFailure.ErrorMessage,
              MigrationFailure.Timestamp
           )
        };

        if (!string.IsNullOrEmpty(entityLogicalName))
            query.Criteria.AddCondition(
               MigrationFailure.EntityLogicalNameAttr,
               ConditionOperator.Equal,
               entityLogicalName
            );

        query.AddOrder(
           MigrationFailure.Timestamp,
           OrderType.Ascending
        );

        var result = await target.RetrieveMultipleAsync(query, ct);

        return result.Entities
           .Select(e => new MigrationFailureRecord
           {
               Id = e.Id,
               EntityLogicalName = e.GetAttributeValue<string>(
                 MigrationFailure.EntityLogicalNameAttr
              ) ?? MigrationFailure.NotAvailable,
               SourceId = e.GetAttributeValue<string>(
                 MigrationFailure.SourceId
              ) ?? MigrationFailure.NotAvailable,
               ErrorMessage = e.GetAttributeValue<string>(
                 MigrationFailure.ErrorMessage
              ) ?? MigrationFailure.NotAvailable,
               TimestampUtc = e.GetAttributeValue<DateTime>(
                 MigrationFailure.Timestamp
              )
           })
           .ToList();
    }

    public static async Task ClearAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    )
    {
        var query = new QueryExpression(
           MigrationFailure.EntityLogicalName
        )
        {
            ColumnSet = new ColumnSet(false)
        };

        var result = await target.RetrieveMultipleAsync(query, ct);

        foreach (var entity in result.Entities)
        {
            ct.ThrowIfCancellationRequested();
            await target.DeleteAsync(
               MigrationFailure.EntityLogicalName,
               entity.Id,
               ct
            );
        }
    }
}