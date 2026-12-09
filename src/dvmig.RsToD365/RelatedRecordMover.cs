using dvmig.Core.Interfaces;
using dvmig.Core.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.RsToD365;

/// <summary>
/// Re-points activities and notes from a RapidStart record to Dynamics 365.
/// </summary>
public sealed class RelatedRecordMover(IDataverseProvider provider)
{
    /// <summary>
    /// Activity tables that support <c>regardingobjectid</c> updates (not
    /// <c>activitypointer</c>, which is read-only for Update).
    /// </summary>
    private static readonly string[] ActivityEntityLogicalNames =
    [
        "appointment",
        "email",
        "fax",
        "letter",
        "phonecall",
        "task",
        "serviceappointment",
        "socialactivity",
    ];

    /// <summary>
    /// Updates all child activities and annotations to regard the target record.
    /// </summary>
    public async Task MoveAsync(
       EntityReference sourceRegarding,
       EntityReference targetRegarding,
       CancellationToken ct = default
    )
    {
        await MoveActivitiesAsync(sourceRegarding, targetRegarding, ct);
        await MoveAnnotationsAsync(sourceRegarding, targetRegarding, ct);
    }

    private async Task MoveActivitiesAsync(
       EntityReference sourceRegarding,
       EntityReference targetRegarding,
       CancellationToken ct
    )
    {
        foreach (var logicalName in ActivityEntityLogicalNames)
        {
            await MoveActivitiesOfTypeAsync(
               logicalName,
               sourceRegarding,
               targetRegarding,
               ct
            );
        }
    }

    private async Task MoveActivitiesOfTypeAsync(
       string activityLogicalName,
       EntityReference sourceRegarding,
       EntityReference targetRegarding,
       CancellationToken ct
    )
    {
        var query = new QueryExpression(activityLogicalName)
        {
            ColumnSet = new ColumnSet("activityid"),
            Criteria = new FilterExpression
            {
                Conditions =
                {
                    new ConditionExpression(
                       "regardingobjectid",
                       ConditionOperator.Equal,
                       sourceRegarding.Id
                    ),
                    new ConditionExpression(
                       DataverseAttributes.StateCode,
                       ConditionOperator.Equal,
                       0
                    ),
                },
            },
        };

        var page = 1;
        string? pagingCookie = null;

        while (true)
        {
            query.PageInfo = new PagingInfo
            {
                PageNumber = page,
                Count = SystemConstants.AppConstants.RecordFetchLimit,
                PagingCookie = pagingCookie,
            };

            var result = await provider.RetrieveMultipleAsync(query, ct);

            foreach (var activity in result.Entities)
            {
                var update = new Entity(activityLogicalName, activity.Id)
                {
                    ["regardingobjectid"] = targetRegarding,
                };

                try
                {
                    await provider.UpdateAsync(update, ct);
                }
                catch (Exception ex) when (IsClosedOrCancelledActivityError(ex))
                {
                    Console.WriteLine(
                       $"SKIP activity {activityLogicalName} {activity.Id}: " +
                       "closed or cancelled (left regarding RapidStart record)."
                    );
                }
            }

            if (!result.MoreRecords)
                break;

            pagingCookie = result.PagingCookie;
            page++;
        }
    }

    private static bool IsClosedOrCancelledActivityError(Exception ex)
    {
        return ex.GetBaseException().Message.Contains(
           "Cannot update Closed or Cancelled Activity",
           StringComparison.OrdinalIgnoreCase
        );
    }

    private async Task MoveAnnotationsAsync(
       EntityReference sourceRegarding,
       EntityReference targetRegarding,
       CancellationToken ct
    )
    {
        var query = new QueryExpression(MigrationConstants.Annotation)
        {
            ColumnSet = new ColumnSet("annotationid"),
            Criteria = new FilterExpression
            {
                Conditions =
                {
                    new ConditionExpression(
                       "objectid",
                       ConditionOperator.Equal,
                       sourceRegarding.Id
                    ),
                },
            },
        };

        var page = 1;
        string? pagingCookie = null;

        while (true)
        {
            query.PageInfo = new PagingInfo
            {
                PageNumber = page,
                Count = SystemConstants.AppConstants.RecordFetchLimit,
                PagingCookie = pagingCookie,
            };

            var result = await provider.RetrieveMultipleAsync(query, ct);

            foreach (var note in result.Entities)
            {
                var update = new Entity(MigrationConstants.Annotation, note.Id)
                {
                    ["objectid"] = targetRegarding,
                };

                await provider.UpdateAsync(update, ct);
            }

            if (!result.MoreRecords)
                break;

            pagingCookie = result.PagingCookie;
            page++;
        }
    }

}
