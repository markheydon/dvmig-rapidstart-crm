using System.Text.RegularExpressions;
using dvmig.Core.Interfaces;
using dvmig.Core.Providers;
using dvmig.Core.Shared;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;
using CT = System.Threading.CancellationToken;

namespace dvmig.Core.Synchronization;

/// <summary>
/// Core orchestrator responsible for synchronizing data records between
/// source and target Dataverse environments, managing both high-level
/// pagination and record-level resilience.
/// </summary>
public class SyncEngine : ISyncEngine
{
    private readonly IDataverseProvider _source;
    private readonly IDataverseProvider _target;
    private readonly IUserService _userService;
    private readonly ILogger _logger;
    private readonly IEntityService _entityService;
    private readonly ISyncStateService _syncStateService;

    private const int MaxRecursionDepth = 5;

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncEngine"/> class.
    /// </summary>
    public SyncEngine(
       IDataverseProvider source,
       IDataverseProvider target,
       IUserService userService,
       ILogger logger,
       IEntityService entityService,
       ISyncStateService syncStateService
    )
    {
        _source = source ??
           throw new ArgumentNullException(nameof(source));
        _target = target ??
           throw new ArgumentNullException(nameof(target));
        _userService = userService ??
           throw new ArgumentNullException(nameof(userService));
        _logger = logger ??
           throw new ArgumentNullException(nameof(logger));
        _entityService = entityService ??
           throw new ArgumentNullException(nameof(entityService));
        _syncStateService = syncStateService ??
           throw new ArgumentNullException(nameof(syncStateService));
    }

    /// <inheritdoc />
    public async Task InitializeSyncAsync(CT ct = default)
    {
        await _userService.MapAllSourceUsersAsync(ct);
    }

    /// <inheritdoc />
    public async Task InitializeEntitySyncAsync(
       string logicalName,
       CT ct = default
    )
    {
        var ids = await _entityService.GetAllIdsAsync(
           _target,
           logicalName,
           ct
        );

        _syncStateService.SeedExistingTargetIds(logicalName, ids);
    }

    /// <inheritdoc />
    public async Task SyncAsync(
       string logicalName,
       SyncOptions options,
       QueryExpression? query = null,
       IProgress<bool>? recordProgress = null,
       CT ct = default
    )
    {
        await InitializeEntitySyncAsync(logicalName, ct);

        var syncQuery = await _entityService.BuildEntitySyncQueryAsync(
           logicalName,
           options,
           query,
           ct
        );

        syncQuery.PageInfo = new PagingInfo
        {
            Count = 500,
            PageNumber = 1
        };

        var totalSynced = 0;

        while (true)
        {
            var response = await _source.RetrieveMultipleAsync(
               syncQuery,
               ct
            );

            if (response.Entities.Count == 0)
                break;

            var count = response.Entities.Count;
            var recordCountSoFar = totalSynced + count;

            _logger.Information(
               $"Syncing {logicalName} page " +
               $"{syncQuery.PageInfo.PageNumber} " +
               $"({recordCountSoFar} records " +
               $"found so far)..."
            );

            await ProcessBatchAsync(
               response.Entities,
               options,
               recordProgress,
               ct
            );

            totalSynced += response.Entities.Count;

            if (!response.MoreRecords)
                break;

            syncQuery.PageInfo.PageNumber++;
            syncQuery.PageInfo.PagingCookie = response.PagingCookie;
        }

        _logger.Information(
           "SyncEntity {Entity} finished. Total records: {Count}",
           logicalName,
           totalSynced
        );

        _syncStateService.ClearState();
    }

    /// <inheritdoc />
    public async Task SyncRecordAndReportAsync(
       Entity entity,
       SyncOptions options,
       IProgress<bool>? recordProgress,
       CT ct = default
    )
    {
        try
        {
            var (success, failureMessage) = await SyncRecordAsync(
               entity,
               options,
               ct
            );

            if (!success)
                await LogFailureToTargetAsync(
                   entity,
                   failureMessage ?? "Sync failed.",
                   ct
                );

            recordProgress?.Report(success);
        }
        catch (Exception ex)
        {
            _logger.Error(
               ex,
               "Error syncing {Entity}:{Id}",
               entity.LogicalName,
               entity.Id
            );

            await LogFailureToTargetAsync(
               entity,
               FormatFailureMessage("SyncAsync", ex),
               ct
            );

            recordProgress?.Report(false);
        }
    }

    /// <inheritdoc />
    public async Task<(bool Success, string? FailureMessage)>
       SyncRecordAsync(
          Entity entity,
          SyncOptions options,
          CT ct = default
       )
    {
        if (!options.ForceResync && _syncStateService.IsSynced(entity.Id))
            return (true, string.Empty);

        var recordKey = EntityHelper.GetRecordKey(entity);

        if (!_syncStateService.TryEnterRecordScope(
           recordKey,
           MaxRecursionDepth
        ))
            return (false, "Max recursion depth reached.");

        try
        {
            return await SyncRecordCoreAsync(entity, options, ct);
        }
        finally
        {
            _syncStateService.LeaveRecordScope(recordKey);
        }
    }

    /// <inheritdoc />
    public async Task LogFailureToTargetAsync(
       Entity entity,
       string errorMessage,
       CT ct = default
    )
    {
        try
        {
            var failure = new Entity(
               MigrationFailure.EntityLogicalName
            );

            var failureName = EntityHelper.GetRecordKey(entity);

            failure[MigrationFailure.Name] =
               failureName.Length <= 100
                  ? failureName
                  : failureName.Substring(0, 100);

            failure[MigrationFailure.SourceId] =
               entity.Id.ToString();

            failure[MigrationFailure.EntityLogicalNameAttr] =
               entity.LogicalName;

            failure[MigrationFailure.ErrorMessage] =
               errorMessage;

            failure[MigrationFailure.Timestamp] =
               DateTime.UtcNow;

            await _target.CreateAsync(failure, ct);
        }
        catch (Exception ex)
        {
            _logger.Error(
               ex,
               "Failed to log migration failure for {Entity}:{Id}",
               entity.LogicalName,
               entity.Id
            );
        }
    }

    /// <inheritdoc />
    public Task<List<MigrationFailureRecord>> GetFailuresAsync(
       IDataverseProvider target,
       string? entityLogicalName = null,
       CT ct = default
    ) =>
        Provisioning.MigrationFailureLog.GetFailuresAsync(
           target,
           entityLogicalName,
           ct
        );

    /// <inheritdoc />
    public Task ClearFailuresAsync(
       IDataverseProvider target,
       CT ct = default
    ) =>
        Provisioning.MigrationFailureLog.ClearAsync(target, ct);

    /// <inheritdoc />
    public Task<bool> IsFailureLoggingInitializedAsync(
       IDataverseProvider target,
       CT ct = default
    ) =>
        Provisioning.MigrationFailureLog.IsInitializedAsync(target, ct);

    /// <inheritdoc />
    public async Task<Guid?> FindExistingOnTargetAsync(
       Entity entity,
       CT ct
    )
    {
        return await _entityService.FindExistingOnTargetAsync(
           entity,
           _target,
           ct
        );
    }

    public async Task<(bool Success, string FailureMessage)>
       HandleSyncExceptionAsync(
          Exception ex,
          Entity entity,
          Entity sourceEntity,
          SyncOptions options,
          Guid? creatorId = null,
          Guid? modifiedById = null,
          CT ct = default
       )
    {
        var msg = ex.Message.ToLowerInvariant();

        var isDuplicate =
           msg.Contains(ErrorKeywords.AlreadyExists) ||
           msg.Contains(ErrorKeywords.DuplicateCurrency) ||
           msg.Contains(ErrorKeywords.DuplicateKey);

        if (isDuplicate)
            return await HandleDuplicateAsync(entity, modifiedById, ct);

        if (msg.Contains(ErrorKeywords.InvalidStatusCode))
        {
            var success = await HandleStatusTransitionAsync(
               entity,
               sourceEntity,
               options,
               ct,
               modifiedById
            );

            if (success)
                return (true, string.Empty);

            return (
               false,
               FormatFailureMessage("Status transition failed", ex)
            );
        }

        if (msg.Contains(ErrorKeywords.DoesNotExist) ||
            msg.Contains(ErrorKeywords.ForeignKeyConflict))
        {
            var success = await ResolveDependencyAsync(
               ex,
               entity,
               sourceEntity,
               options,
               creatorId,
               modifiedById,
               ct
            );

            if (success)
                return (true, string.Empty);

            return (
               false,
               FormatFailureMessage("Dependency resolution failed", ex)
            );
        }

        if (msg.Contains(ErrorKeywords.CannotBeModified) ||
            msg.Contains(ErrorKeywords.CannotBeSetOnCreation) ||
            msg.Contains(ErrorKeywords.OutsideValidRange) ||
            msg.Contains(ErrorKeywords.AttributeNotOnEntity))
        {
            var success = await StripAttributeAndRetryAsync(
               ex,
               entity,
               sourceEntity,
               options,
               creatorId,
               modifiedById,
               ct
            );

            if (success)
                return (true, string.Empty);

            return (
               false,
               FormatFailureMessage("Attribute stripping failed", ex)
            );
        }

        if (options.StripMissingDependencies &&
            (msg.Contains(ErrorKeywords.MissingPrivilege) ||
             msg.Contains(ErrorKeywords.Privilege, StringComparison.Ordinal)))
        {
            var success = await StripRegardingObjectAndRetryAsync(
               entity,
               sourceEntity,
               options,
               ct
            );

            if (success)
                return (true, string.Empty);
        }

        _logger.Error(
           ex,
           "Unresolved error for {Key}:{Id}",
           entity.LogicalName,
           entity.Id
        );

        return (false, FormatFailureMessage("Unresolved error", ex));
    }

    #region Private Methods

    private async Task ProcessBatchAsync(
       IEnumerable<Entity> entities,
       SyncOptions options,
       IProgress<bool>? recordProgress = null,
       CT ct = default
    )
    {
        var entitiesToSync = options.ForceResync
           ? entities.ToList()
           : entities
              .Where(e => !_syncStateService.IsSynced(e.Id))
              .ToList();

        if (entitiesToSync.Count == 0)
            return;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = options.MaxDegreeOfParallelism,
            CancellationToken = ct
        };

        using (
           var semaphore = new SemaphoreSlim(
              parallelOptions.MaxDegreeOfParallelism
           )
        )
        {
            var tasks = entitiesToSync.Select(async entity =>
            {
                await semaphore.WaitAsync(ct);

                try
                {
                    await SyncRecordAndReportAsync(
                   entity,
                   options,
                   recordProgress,
                   ct
                );
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);
        }
    }

    private async Task<(bool Success, string? FailureMessage)>
       SyncRecordCoreAsync(
          Entity entity,
          SyncOptions options,
          CT ct
       )
    {
        var metadata = await _entityService.GetMetadataAsync(
           entity.LogicalName,
           ct
        );

        if (metadata == null)
            return (false, $"Metadata missing for {entity.LogicalName}");

        if (metadata.IsIntersect == true)
            return await SyncIntersectEntityAsync(entity, options, ct);

        var prepared = await _entityService.PrepareEntityForTargetAsync(
           entity,
           metadata,
           options,
           _userService,
           _syncStateService.IdMappingCache,
           ct
        );

        Guid? creatorId = null;
        Guid? modifiedById = null;

        if (options.PreserveAuditData)
        {
            var sourceCreator = entity.GetAttributeValue<EntityReference>(
               DataverseAttributes.CreatedBy
            );

            if (sourceCreator != null)
            {
                var user = await _userService.MapUserAsync(sourceCreator, ct);
                creatorId = user?.Id;
            }

            var sourceModifier = entity.GetAttributeValue<EntityReference>(
               DataverseAttributes.ModifiedBy
            );

            if (sourceModifier != null)
                modifiedById = (await _userService.MapUserAsync(
                   sourceModifier,
                   ct
                ))?.Id;

            creatorId ??= modifiedById;
            modifiedById ??= creatorId;
        }

        var (success, failureMessage) = await CreateWithFixStrategyAsync(
           prepared,
           entity,
           options,
           creatorId,
           modifiedById,
           ct
        );

        if (!success)
        {
            return (
               false,
               failureMessage ??
                  $"Failed to sync {EntityHelper.GetRecordKey(entity)}."
            );
        }

        await CompleteSuccessfulSyncAsync(
           sourceEntity: entity,
           targetEntity: prepared,
           options,
           ct
        );

        return (true, string.Empty);
    }

    private async Task CompleteSuccessfulSyncAsync(
       Entity sourceEntity,
       Entity targetEntity,
       SyncOptions options,
       CT ct
    )
    {
        var recordKey = EntityHelper.GetRecordKey(sourceEntity);

        var newlySynced = _syncStateService.MarkAsSynced(sourceEntity.Id);
        _syncStateService.IdMappingCache[recordKey] = targetEntity.Id;

        if (newlySynced)
            _logger.Information(
               "Synced {Key}:{Id}",
               sourceEntity.LogicalName,
               sourceEntity.Id
            );

    }

    private async Task<(bool Success, string FailureMessage)>
       HandleDuplicateAsync(
          Entity entity,
          Guid? modifiedById,
          CT ct
       )
    {
        _logger.Information(
           "{Key}:{Id} already exists. Attempting update.",
           entity.LogicalName,
           entity.Id
        );

        try
        {
            var targetId = await FindExistingOnTargetAsync(entity, ct);

            if (targetId.HasValue && targetId.Value != entity.Id)
            {
                entity.Id = targetId.Value;

                var pk = await _target.GetPrimaryIdAttributeAsync(
                   entity.LogicalName,
                   ct
                ) ?? $"{entity.LogicalName}id";

                if (entity.Attributes.Contains(pk))
                    entity[pk] = targetId.Value;
            }

            await _target.UpdateAsync(entity, ct, modifiedById);

            return (true, string.Empty);
        }
        catch (Exception updateEx)
        {
            _logger.Warning(
               "Update failed for existing record {Key}:{Id}: {Msg}.",
               entity.LogicalName,
               entity.Id,
               updateEx.Message
            );

            return (true, string.Empty);
        }
    }

    private async Task<bool> HandleStatusTransitionAsync(
       Entity entity,
       Entity sourceEntity,
       SyncOptions options,
       CT ct,
       Guid? callerId = null
    )
    {
        var stateValue = entity.Contains(
           DataverseAttributes.StateCode
        )
           ? entity[DataverseAttributes.StateCode]
           : null;

        var statusValue = entity.Contains(
           DataverseAttributes.StatusCode
        )
           ? entity[DataverseAttributes.StatusCode]
           : null;

        entity.Attributes.Remove(DataverseAttributes.StateCode);
        entity.Attributes.Remove(DataverseAttributes.StatusCode);

        var sourceRetry = EntityHelper.Clone(sourceEntity);

        sourceRetry.Attributes.Remove(DataverseAttributes.StateCode);
        sourceRetry.Attributes.Remove(DataverseAttributes.StatusCode);

        var (success, _) = await SyncRecordAsync(
           sourceRetry,
           options.CloneWithForceResync(),
           ct
        );

        if (success && (stateValue != null || statusValue != null))
        {
            try
            {
                var stateOsv = ToOptionSetValue(stateValue);
                var statusOsv = ToOptionSetValue(statusValue);

                if (stateOsv != null)
                {
                    var request = new SetStateRequest
                    {
                        EntityMoniker = entity.ToEntityReference(),
                        State = stateOsv,
                        Status = statusOsv ?? new OptionSetValue(-1)
                    };

                    await _target.ExecuteAsync(request, ct, callerId);
                }
            }
            catch (Exception ex)
            {
                _logger.Warning(
                   "SetState failed for {Key}:{Id}: {Msg}. " +
                   "Trying fallback Update.",
                   entity.LogicalName,
                   entity.Id,
                   ex.Message
                );

                try
                {
                    var fallback = new Entity(entity.LogicalName, entity.Id);

                    if (stateValue != null)
                        fallback[DataverseAttributes.StateCode] =
                           stateValue;

                    if (statusValue != null)
                        fallback[DataverseAttributes.StatusCode] =
                           statusValue;

                    await _target.UpdateAsync(fallback, ct, callerId);
                }
                catch
                {
                    // Final failure ignored
                }
            }
        }

        return success;
    }

    private async Task<bool> ResolveDependencyAsync(
       Exception ex,
       Entity entity,
       Entity sourceEntity,
       SyncOptions options,
       Guid? creatorId = null,
       Guid? modifiedById = null,
       CT ct = default
    )
    {
        if (ex.Message.Contains(ErrorKeywords.ForeignKeyConflict))
        {
            var match = Regex.Match(ex.Message, @"column '(\w+)'");

            if (match.Success)
            {
                var columnName = match.Groups[1].Value;
                var attr = entity.Attributes
                   .FirstOrDefault(a =>
                      string.Equals(
                         a.Key,
                         columnName,
                         StringComparison.OrdinalIgnoreCase
                      )
                   );

                if (attr.Value is EntityReference er)
                    return await ResolveDependencyInternalAsync(
                       er.LogicalName,
                       er.Id,
                       entity,
                       sourceEntity,
                       options,
                       creatorId,
                       modifiedById,
                       ct
                    );
            }

            return false;
        }

        var pattern = @"(?:Entity )?'?(\w+)'? [Ww]ith " +
           @"Id\s*=\s*([a-fA-F0-9-]+)";
        var m = Regex.Match(ex.Message, pattern, RegexOptions.IgnoreCase);

        if (!m.Success)
            return false;

        var type = m.Groups[1].Value.ToLowerInvariant();
        var id = Guid.Parse(m.Groups[2].Value);

        return await ResolveDependencyInternalAsync(
           type,
           id,
           entity,
           sourceEntity,
           options,
           creatorId,
           modifiedById,
           ct
        );
    }

    private async Task<bool> ResolveDependencyInternalAsync(
       string type,
       Guid id,
       Entity parent,
       Entity sourceParent,
       SyncOptions options,
       Guid? creatorId,
       Guid? modifiedById,
       CT ct
    )
    {
        var parentKey = EntityHelper.GetRecordKey(parent);
        var depKey = EntityHelper.GetRecordKey(type, id);

        var tried = _syncStateService.TriedDependencies.GetOrAdd(
           parentKey,
           _ => new HashSet<string>()
        );

        if (tried.Contains(depKey))
        {
            if (options.StripMissingDependencies)
                return await StripSpecificAttributeAsync(
                   type,
                   id,
                   parent,
                   sourceParent,
                   options,
                   ct
                );

            return false;
        }

        if (!options.AutoCreateRelatedRecords)
        {
            if (options.StripMissingDependencies)
                return await StripSpecificAttributeAsync(
                   type,
                   id,
                   parent,
                   sourceParent,
                   options,
                   ct
                );

            return false;
        }

        tried.Add(depKey);

        _logger.Information("Resolving missing dependency: {0}", depKey);

        Entity? record = null;

        try
        {
            record = await _source.RetrieveAsync(type, id, null, ct);
        }
        catch (Exception retrieveEx)
        {
            _logger.Warning(
               "Could not retrieve dependency {Key} from source: {Msg}",
               depKey,
               retrieveEx.GetBaseException().Message
            );
        }

        if (record != null)
        {
            var (success, _) = await SyncRecordAsync(record, options, ct);

            if (success)
            {
                var res = await SyncRecordAsync(
                   sourceParent,
                   options.CloneWithForceResync(),
                   ct
                );

                return res.Success;
            }
        }

        if (options.StripMissingDependencies)
            return await StripSpecificAttributeAsync(
               type,
               id,
               parent,
               sourceParent,
               options,
               ct
            );

        return false;
    }

    private async Task<bool> StripSpecificAttributeAsync(
       string type,
       Guid id,
       Entity parent,
       Entity sourceParent,
       SyncOptions options,
       CT ct
    )
    {
        var attr = parent.Attributes
           .FirstOrDefault(a =>
              a.Value is EntityReference er &&
              er.LogicalName == type &&
              er.Id == id
           ).Key;

        if (string.IsNullOrEmpty(attr))
            return false;

        _logger.Information(
           "Stripping missing dependency '{0}' from {1}",
           attr,
           parent.LogicalName
        );

        parent.Attributes.Remove(attr);

        var sourceRetry = EntityHelper.Clone(sourceParent);
        sourceRetry.Attributes.Remove(attr);

        return (await SyncRecordAsync(
           sourceRetry,
           options.CloneWithForceResync(),
           ct
        )).Success;
    }

    private async Task<bool> StripRegardingObjectAndRetryAsync(
       Entity entity,
       Entity sourceEntity,
       SyncOptions options,
       CT ct
    )
    {
        if (!entity.Attributes.ContainsKey(DataverseAttributes.RegardingObjectId))
            return false;

        _logger.Warning(
           "Stripping activity regardingobjectid for {Key}:{Id} after " +
           "privilege or regarding validation failure.",
           entity.LogicalName,
           entity.Id
        );

        entity.Attributes.Remove(DataverseAttributes.RegardingObjectId);

        var sourceRetry = EntityHelper.Clone(sourceEntity);
        sourceRetry.Attributes.Remove(DataverseAttributes.RegardingObjectId);

        return (await SyncRecordAsync(
           sourceRetry,
           options.CloneWithForceResync(),
           ct
        )).Success;
    }

    private async Task<bool> StripAttributeAndRetryAsync(
       Exception ex,
       Entity entity,
       Entity sourceEntity,
       SyncOptions options,
       Guid? creatorId,
       Guid? modifiedById,
       CT ct
    )
    {
        var attr = TryExtractAttributeNameFromException(ex.Message);

        if (string.IsNullOrEmpty(attr))
        {
            foreach (Match match in Regex.Matches(ex.Message, @"'([^']+)'"))
            {
                var candidate = match.Groups[1].Value;

                if (entity.Attributes.Contains(candidate))
                {
                    attr = candidate;
                    break;
                }
            }
        }

        if (string.IsNullOrEmpty(attr) || !entity.Attributes.Contains(attr))
            return false;

        _logger.Warning("Stripping problematic attribute '{0}'", attr);

        entity.Attributes.Remove(attr);

        var sourceRetry = EntityHelper.Clone(sourceEntity);
        sourceRetry.Attributes.Remove(attr);

        var res = await SyncRecordAsync(
           sourceRetry,
           options.CloneWithForceResync(),
           ct
        );

        return res.Success;
    }

    private static string? TryExtractAttributeNameFromException(string message)
    {
        var nameMatch = Regex.Match(
           message,
           @"attribute with Name = '([^']+)'",
           RegexOptions.IgnoreCase
        );

        if (nameMatch.Success)
            return nameMatch.Groups[1].Value;

        return null;
    }

    private static OptionSetValue? ToOptionSetValue(object? value)
    {
        if (value == null)
            return null;

        return value is OptionSetValue osv
           ? osv
           : new OptionSetValue((int)value);
    }

    private async Task<(bool success, string failureMessage)>
       SyncIntersectEntityAsync(
          Entity entity,
          SyncOptions options,
          CT ct
       )
    {
        Guid? callerId = null;

        if (options.PreserveAuditData)
        {
            var sourceCreator = entity.GetAttributeValue<EntityReference>(
               DataverseAttributes.CreatedBy
            );

            if (sourceCreator != null)
            {
                var user = await _userService.MapUserAsync(sourceCreator, ct);

                callerId = user?.Id;
            }
        }

        try
        {
            await _entityService.AssociateAsync(_target, entity, ct, callerId);

            _logger.Information("Associated N:N {Key}", entity.LogicalName);

            return (true, string.Empty);
        }
        catch (Exception ex)
        {
            if (ex.Message.Contains(ErrorKeywords.AlreadyExists))
                return (true, string.Empty);

            return (false, FormatFailureMessage("AssociateAsync", ex));
        }
    }

    private async Task<(bool Success, string FailureMessage)>
       CreateWithFixStrategyAsync(
          Entity preparedEntity,
          Entity sourceEntity,
          SyncOptions options,
          Guid? creatorId,
          Guid? modifiedById,
          CT ct
       )
    {
        try
        {
            if (_syncStateService.IsSynced(preparedEntity.Id))
            {
                await _target.UpdateAsync(preparedEntity, ct, modifiedById);

                _logger.Debug(
                   "Updated (Sync-Completion) {Key}:{Id}",
                   preparedEntity.LogicalName,
                   preparedEntity.Id
                );
            }
            else
            {
                await _target.CreateAsync(preparedEntity, ct, creatorId);

                _logger.Debug(
                   "Created {Key}:{Id}",
                   preparedEntity.LogicalName,
                   preparedEntity.Id
                );

                if (modifiedById.HasValue && modifiedById != creatorId)
                {
                    var updateEntity = new Entity(
                       preparedEntity.LogicalName,
                       preparedEntity.Id
                    );

                    await _target.UpdateAsync(updateEntity, ct, modifiedById);
                }
            }

            return (true, string.Empty);
        }
        catch (Exception ex)
        {
            return await HandleSyncExceptionAsync(
               ex,
               preparedEntity,
               sourceEntity,
               options,
               creatorId,
               modifiedById,
               ct
            );
        }
    }

    private static string FormatFailureMessage(string context, Exception ex)
    {
        var baseEx = ex.GetBaseException();

        return $"[{context}] {baseEx.Message}";
    }

    #endregion
}
