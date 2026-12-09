using dvmig.Core.Interfaces;
using dvmig.Core.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.RsToD365;

/// <summary>
/// Runs the one-off RapidStart case and opportunity copy in the target org.
/// </summary>
public sealed class RsToD365Runner(
    IDataverseProvider provider,
    MigrationProgressStore progressStore,
    bool applyChanges
)
{
    private readonly RelatedRecordMover _mover = new(provider);

    private int _failed;
    private int _skipped;
    private int _processed;

    /// <summary>
    /// Gets whether any record failed during the run.
    /// </summary>
    public bool HadFailures => _failed > 0;

    /// <summary>
    /// Executes migration for cases then opportunities.
    /// </summary>
    public async Task RunAsync(
       EntityFieldMap caseMap,
       EntityFieldMap opportunityMap,
       CancellationToken ct = default
    )
    {
        await ProcessEntityAsync(caseMap, BuildTargetEntity, ct);
        await ProcessEntityAsync(opportunityMap, BuildTargetEntity, ct);

        Console.WriteLine();
        Console.WriteLine(
           $"Summary: processed={_processed}, skipped={_skipped}, failed={_failed}, " +
           $"mode={(applyChanges ? "apply" : "dry-run")}"
        );
    }

    private async Task ProcessEntityAsync(
       EntityFieldMap map,
       Func<Entity, EntityFieldMap, Entity> buildTarget,
       CancellationToken ct
    )
    {
        var query = BuildOpenRecordsQuery(map);
        var page = 1;
        string? pagingCookie = null;

        Console.WriteLine();
        Console.WriteLine($"=== {map.SourceEntityLogicalName} ===");

        while (true)
        {
            query.PageInfo = new PagingInfo
            {
                PageNumber = page,
                Count = SystemConstants.AppConstants.RecordFetchLimit,
                PagingCookie = pagingCookie,
            };

            var result = await provider.RetrieveMultipleAsync(query, ct);

            foreach (var source in result.Entities)
                await ProcessSingleAsync(map, source, buildTarget, ct);

            if (!result.MoreRecords)
                break;

            pagingCookie = result.PagingCookie;
            page++;
        }
    }

    private async Task ProcessSingleAsync(
       EntityFieldMap map,
       Entity source,
       Func<Entity, EntityFieldMap, Entity> buildTarget,
       CancellationToken ct
    )
    {
        var primaryName = source.GetAttributeValue<string>(
           map.SourcePrimaryNameAttribute
        );

        var hasProgress = progressStore.TryGetTargetId(
           map.SourceEntityLogicalName,
           source.Id,
           out var progressTargetId
        );

        var action = MigrationPlanner.DecideAction(primaryName, hasProgress);

        if (action == MigrationAction.SkipMigrated)
        {
            _skipped++;
            Console.WriteLine($"SKIP {source.Id} (already migrated): {primaryName}");

            return;
        }

        _processed++;

        if (!applyChanges)
        {
            var mode = action == MigrationAction.ResumeMove ? "resume" : "create";
            Console.WriteLine(
               $"DRY-RUN {mode} {map.SourceEntityLogicalName} {source.Id}: {primaryName}"
            );

            return;
        }

        try
        {
            var sourceRef = source.ToEntityReference();
            Guid targetId;
            string targetLogicalName;

            if (action == MigrationAction.ResumeMove)
            {
                targetId = progressTargetId;
                targetLogicalName = map.TargetEntityLogicalName;
                Console.WriteLine(
                   $"RESUME {source.Id} -> {targetId}: {primaryName}"
                );
            }
            else
            {
                var targetEntity = buildTarget(source, map);
                targetLogicalName = targetEntity.LogicalName;
                targetId = await provider.CreateAsync(targetEntity, ct);
                await progressStore.SaveTargetIdAsync(
                   map.SourceEntityLogicalName,
                   source.Id,
                   targetId,
                   ct
                );

                Console.WriteLine(
                   $"CREATE {source.Id} -> {targetId}: {primaryName}"
                );
            }

            var targetRef = new EntityReference(targetLogicalName, targetId);
            await _mover.MoveAsync(sourceRef, targetRef, ct);

            var stampedName = MigrationPlanner.StampPrimaryName(primaryName ?? string.Empty);
            var stamp = new Entity(map.SourceEntityLogicalName, source.Id)
            {
                [map.SourcePrimaryNameAttribute] = stampedName,
            };

            await provider.UpdateAsync(stamp, ct);
            Console.WriteLine($"STAMPED {source.Id}: {stampedName}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine(
               $"FAILED {map.SourceEntityLogicalName} {source.Id}: " +
               $"{ex.GetBaseException().Message}"
            );
        }
    }

    private static Entity BuildTargetEntity(Entity source, EntityFieldMap map)
    {
        return map.TargetEntityLogicalName == MigrationConstants.Incident
           ? TargetRecordBuilder.BuildIncident(source, map)
           : TargetRecordBuilder.BuildOpportunity(source, map);
    }

    private static QueryExpression BuildOpenRecordsQuery(EntityFieldMap map)
    {
        var columns = map.SourceRetrieveColumns;

        var query = new QueryExpression(map.SourceEntityLogicalName)
        {
            ColumnSet = new ColumnSet(columns.ToArray()),
            Criteria = new FilterExpression
            {
                Conditions =
                {
                    new ConditionExpression(
                       DataverseAttributes.StateCode,
                       ConditionOperator.Equal,
                       0
                    ),
                },
            },
            Orders =
            {
                new OrderExpression(
                   map.SourcePrimaryNameAttribute,
                   OrderType.Ascending
                ),
            },
        };

        return query;
    }
}
