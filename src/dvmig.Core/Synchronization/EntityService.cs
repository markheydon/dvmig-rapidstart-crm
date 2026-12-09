using System.Collections.Concurrent;
using dvmig.Core.Interfaces;
using dvmig.Core.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Core.Synchronization;

/// <summary>
/// Implementation of <see cref="IEntityService"/> that handles 
/// entity preparation, metadata management, and record associations.
/// </summary>
public class EntityService : IEntityService
{
    private readonly ILogger _logger;
    private readonly IDataverseProvider? _target;
    private readonly IDataverseProvider? _source;

    private readonly ConcurrentDictionary<string, EntityMetadata> _targetMetaCache =
       new ConcurrentDictionary<string, EntityMetadata>();

    private readonly ConcurrentDictionary<string, EntityMetadata> _sourceMetaCache =
       new ConcurrentDictionary<string, EntityMetadata>();

    /// <summary>
    /// Initializes a new instance of the <see cref="EntityService"/> class.
    /// </summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="target">
    /// Optional target provider for metadata used when preparing writes.
    /// </param>
    /// <param name="source">
    /// Optional source provider for metadata used when building retrieve columns.
    /// </param>
    public EntityService(
       ILogger logger,
       IDataverseProvider? target = null,
       IDataverseProvider? source = null
    )
    {
        _logger = logger;
        _target = target;
        _source = source;
    }

    #region IEntityService Implementation (Preparation)
    /// <inheritdoc />
    public async Task<Entity> PrepareEntityForTargetAsync(
       Entity sourceEntity,
       EntityMetadata metadata,
       SyncOptions options,
       IUserService userResolver,
       ConcurrentDictionary<string, Guid> idMappingCache,
       CancellationToken ct = default
    )
    {
        var targetEntity = new Entity(
           sourceEntity.LogicalName,
           sourceEntity.Id
        );

        foreach (var attribute in sourceEntity.Attributes)
        {
            if (ForbiddenAttributes.Contains(attribute.Key))
                continue;

            var targetAttributes = metadata.Attributes;

            if (targetAttributes is { Length: > 0 })
            {
                var attrMetadata = targetAttributes.FirstOrDefault(
                   a => a.LogicalName == attribute.Key
                );

                if (attrMetadata == null)
                {
                    _logger.Debug(
                       "Skipping attribute {Attr} for {Entity}:{Id}; not " +
                       "on target schema.",
                       attribute.Key,
                       sourceEntity.LogicalName,
                       sourceEntity.Id
                    );

                    continue;
                }

                if (attrMetadata.IsValidForCreate == false &&
                    attrMetadata.IsValidForUpdate == false)
                    continue;
            }
            else
            {
                var attrMetadata = targetAttributes?
                   .FirstOrDefault(a => a.LogicalName == attribute.Key);

                if (attrMetadata != null &&
                    attrMetadata.IsValidForCreate == false &&
                    attrMetadata.IsValidForUpdate == false)
                    continue;
            }

            var value = attribute.Value;

            if (value is EntityReference er)
            {
                if (UserAttributes.Contains(attribute.Key))
                {
                    value = await userResolver.MapUserAsync(er, ct);

                    if (value == null)
                    {
                        _logger.Warning(
                           "Skipping unmapped user field {Attr} for " +
                           "{Entity}:{Id}; source user {UserId} was " +
                           "not found or could not be resolved.",
                           attribute.Key,
                           sourceEntity.LogicalName,
                           sourceEntity.Id,
                           er.Id
                        );

                        continue;
                    }
                }
                else if (idMappingCache.TryGetValue(
                   EntityHelper.GetRecordKey(er),
                   out var mappedId))
                    value = new EntityReference(er.LogicalName, mappedId);
            }
            else if (value is EntityCollection collection &&
                     collection.Entities.Count > 0 &&
                     collection.Entities[0].LogicalName ==
                        DataverseEntities.ActivityParty.Name)
            {
                value = await PrepareActivityPartyCollectionAsync(
                   collection,
                   sourceEntity,
                   userResolver,
                   idMappingCache,
                   ct
                );
            }

            value = ProgrammeOptionSetRemaps.Apply(
               sourceEntity.LogicalName,
               attribute.Key,
               value
            );

            targetEntity[attribute.Key] = value!;
        }

        targetEntity[DataverseAttributes
           .ImportSequenceNumber] = 1;

        return targetEntity;
    }

    private async Task<EntityCollection> PrepareActivityPartyCollectionAsync(
       EntityCollection collection,
       Entity sourceEntity,
       IUserService userResolver,
       ConcurrentDictionary<string, Guid> idMappingCache,
       CancellationToken ct
    )
    {
        var newCollection = new EntityCollection
        {
            EntityName = collection.EntityName
        };

        foreach (var party in collection.Entities)
        {
            var targetParty = new Entity(
               DataverseEntities.ActivityParty.Name
            );
            bool skipParty = false;

            foreach (var partyAttr in party.Attributes)
            {
                bool isPartyId = partyAttr.Key ==
                   DataverseAttributes.PartyId;
                bool isTypeMask = partyAttr.Key ==
                   DataverseAttributes
                      .ParticipationTypeMask;
                bool isAddress = partyAttr.Key ==
                   DataverseAttributes.AddressUsed;

                if (!isPartyId && !isTypeMask && !isAddress)
                    continue;

                var partyValue = partyAttr.Value;

                if (partyAttr.Key ==
                       DataverseAttributes.PartyId &&
                    partyValue is EntityReference pr)
                {
                    if (pr.LogicalName ==
                           DataverseEntities.SystemUser.Name)
                    {
                        partyValue = await userResolver.MapUserAsync(pr, ct);

                        if (partyValue == null)
                        {
                            _logger.Warning(
                               "Skipping unmapped user partyid for " +
                               "{Entity}:{Id}; source user {UserId} was " +
                               "not found or could not be resolved.",
                               sourceEntity.LogicalName,
                               sourceEntity.Id,
                               pr.Id
                            );

                            skipParty = true;
                            break;
                        }
                    }
                    else if (idMappingCache.TryGetValue(
                       EntityHelper.GetRecordKey(pr),
                       out var mappedId))
                    {
                        partyValue = new EntityReference(
                           pr.LogicalName,
                           mappedId
                        );
                    }
                }

                targetParty[partyAttr.Key] = partyValue;
            }

            if (!skipParty)
                newCollection.Entities.Add(targetParty);
        }

        return newCollection;
    }

    /// <inheritdoc />
    public async Task<Guid?> FindExistingOnTargetAsync(
       Entity entity,
       IDataverseProvider target,
       CancellationToken ct = default
    )
    {
        var metadata = await GetMetadataAsync(entity.LogicalName, ct);

        if (metadata == null)
            return null;

        var primaryNameAttr = metadata.PrimaryNameAttribute;

        if (string.IsNullOrEmpty(primaryNameAttr) ||
            !entity.Contains(primaryNameAttr))
            return null;

        var query = new QueryByAttribute(entity.LogicalName)
        {
            ColumnSet = new ColumnSet(metadata.PrimaryIdAttribute)
        };

        query.AddAttributeValue(primaryNameAttr, entity[primaryNameAttr]);

        var results = await target.RetrieveMultipleAsync(query, ct);

        return results.Entities.FirstOrDefault()?.Id;
    }

    /// <inheritdoc />
    public async Task<HashSet<Guid>> GetAllIdsAsync(
       IDataverseProvider provider,
       string logicalName,
       CancellationToken ct = default
    )
    {
        var query = new QueryExpression(logicalName)
        {
            ColumnSet = new ColumnSet(false)
        };

        var results = await provider.RetrieveMultipleAsync(query, ct);

        return new HashSet<Guid>(results.Entities.Select(e => e.Id));
    }
    #endregion

    #region IEntityService Implementation (Metadata)
    /// <inheritdoc />
    public async Task<EntityMetadata?> GetMetadataAsync(
       string entityLogicalName,
       CancellationToken ct = default
    )
    {
        if (_targetMetaCache.TryGetValue(entityLogicalName, out var meta))
            return meta;

        if (_target == null)
            throw new InvalidOperationException(
               "Target provider is required for cached metadata retrieval."
            );

        try
        {
            var newMeta = await _target
               .GetEntityMetadataAsync(entityLogicalName, ct);

            if (newMeta != null)
                _targetMetaCache[entityLogicalName] = newMeta;

            return newMeta;
        }
        catch (Exception ex)
        {
            _logger.Warning(
               "Could not fetch metadata for {Entity}: {Msg}",
               entityLogicalName,
               ex.Message
            );

            return null;
        }
    }

    /// <inheritdoc />
    public async Task<ColumnSet> GetValidColumnsAsync(
       string logicalName,
       CancellationToken ct = default
    )
    {
        var meta = await GetSourceMetadataAsync(logicalName, ct);

        if (meta == null || meta.Attributes == null)
            return new ColumnSet(true);

        var whitelist = new HashSet<string>(
           StringComparer.OrdinalIgnoreCase
        )
     {
        meta.PrimaryIdAttribute,
        meta.PrimaryNameAttribute ?? string.Empty,
        DataverseAttributes.OwnerId,
        DataverseAttributes.StateCode,
        DataverseAttributes.StatusCode,
        DataverseAttributes.CreatedOn,
        DataverseAttributes.ModifiedOn,
        DataverseAttributes.TransactionCurrencyId,
        DataverseAttributes.ExchangeRate,
        DataverseAttributes.CreatedBy,
        DataverseAttributes.ModifiedBy
     };

        var attributes = meta.Attributes
           .Where(a =>
              whitelist.Contains(a.LogicalName) ||
              a.AttributeType == AttributeTypeCode.PartyList ||
              (a.IsLogical == false &&
               a.IsValidForRead == true &&
               (a.IsValidForCreate == true ||
                a.IsValidForUpdate == true)))
           .Select(a => a.LogicalName)
           .Where(name => !string.IsNullOrEmpty(name))
           .Distinct(StringComparer.OrdinalIgnoreCase)
           .ToList();

        if (_target != null)
        {
            var targetMeta = await GetMetadataAsync(logicalName, ct);

            if (targetMeta?.Attributes != null)
            {
                var targetNames = new HashSet<string>(
                   targetMeta.Attributes
                      .Select(a => a.LogicalName)
                      .Where(n => !string.IsNullOrEmpty(n)),
                   StringComparer.OrdinalIgnoreCase
                );

                var before = attributes.Count;
                attributes = attributes
                   .Where(targetNames.Contains)
                   .ToList();

                var omitted = before - attributes.Count;

                if (omitted > 0)
                {
                    _logger.Debug(
                       "ColumnSet for {Entity} omits {Count} source " +
                       "attribute(s) not on target schema.",
                       logicalName,
                       omitted
                    );
                }
            }
        }

        if (attributes.Count == 0)
            return new ColumnSet(true);

        _logger.Debug(
           "Configured ColumnSet for {Entity} with {Count} attributes.",
           logicalName,
           attributes.Count
        );

        return new ColumnSet(attributes.ToArray());
    }

    /// <inheritdoc />
    public async Task<QueryExpression> BuildEntitySyncQueryAsync(
       string logicalName,
       SyncOptions options,
       QueryExpression? baseQuery = null,
       CancellationToken ct = default
    )
    {
        var columns = await GetValidColumnsAsync(logicalName, ct);
        var sourceMeta = await GetSourceMetadataAsync(logicalName, ct);

        var query = baseQuery ?? new QueryExpression(logicalName);

        if (!string.Equals(
               query.EntityName,
               logicalName,
               StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
               $"Query entity name {query.EntityName} does not match {logicalName}.",
               nameof(baseQuery)
            );
        }

        query.ColumnSet = columns;
        SyncQueryBuilder.ApplyOpenRecordsFilter(query, sourceMeta, options);

        return query;
    }

    /// <inheritdoc />
    public async Task<QueryExpression> BuildPreflightQueryAsync(
       string logicalName,
       SyncOptions options,
       CancellationToken ct = default
    )
    {
        var sourceMeta = await GetSourceMetadataAsync(logicalName, ct);
        var query = SyncQueryBuilder.CreateIdOnlyQuery(logicalName);
        SyncQueryBuilder.ApplyOpenRecordsFilter(query, sourceMeta, options);

        return query;
    }

    /// <inheritdoc />
    public async Task<EntityMetadata?> GetSourceMetadataAsync(
       string entityLogicalName,
       CancellationToken ct = default
    )
    {
        if (_sourceMetaCache.TryGetValue(entityLogicalName, out var meta))
            return meta;

        if (_source == null)
            throw new InvalidOperationException(
               "Source provider is required to build retrieve columns for sync."
            );

        try
        {
            var newMeta = await _source
               .GetEntityMetadataAsync(entityLogicalName, ct);

            if (newMeta != null)
                _sourceMetaCache[entityLogicalName] = newMeta;

            return newMeta;
        }
        catch (Exception ex)
        {
            _logger.Warning(
               "Could not fetch source metadata for {Entity}: {Msg}",
               entityLogicalName,
               ex.Message
            );

            return null;
        }
    }

    /// <inheritdoc />
    public async Task<List<EntityMetadata>> GetMigrationEntitiesAsync(
       IDataverseProvider provider,
       bool includeHidden = true,
       CancellationToken ct = default
    )
    {
        var request = new RetrieveAllEntitiesRequest
        {
            EntityFilters = EntityFilters.Entity,
            RetrieveAsIfPublished = true
        };

        var response = (RetrieveAllEntitiesResponse)await
           provider.ExecuteAsync(request, ct);

        var entities = response.EntityMetadata
           .Where(e => includeHidden || IsCuratedEntity(e))
           .OrderBy(e =>
              e.DisplayName?.UserLocalizedLabel?.Label ??
              e.LogicalName)
           .ToList();

        return entities;
    }

    private static bool IsCuratedEntity(EntityMetadata entity)
    {
        return SyncSettings.DefaultVisibleEntities.Contains(
           entity.LogicalName,
           StringComparer.OrdinalIgnoreCase
        );
    }

    /// <inheritdoc />
    public async Task<List<Entity>> GetViewsAsync(
       IDataverseProvider provider,
       string entityLogicalName,
       CancellationToken ct = default
    )
    {
        var personalQuery = new QueryExpression("userquery")
        {
            ColumnSet = new ColumnSet("name", "fetchxml"),
            Criteria = new FilterExpression
            {
                Conditions =
           {
              new ConditionExpression(
                 "returnedtypecode",
                 ConditionOperator.Equal,
                 entityLogicalName
              ),
              new ConditionExpression(
                 "statecode",
                 ConditionOperator.Equal,
                 0
              )
           }
            }
        };

        var systemQuery = new QueryExpression("savedquery")
        {
            ColumnSet = new ColumnSet("name", "fetchxml"),
            Criteria = new FilterExpression
            {
                Conditions =
           {
              new ConditionExpression(
                 "returnedtypecode",
                 ConditionOperator.Equal,
                 entityLogicalName
              ),
              new ConditionExpression(
                 "statecode",
                 ConditionOperator.Equal,
                 0
              ),
              new ConditionExpression(
                 "querytype",
                 ConditionOperator.Equal,
                 0 // Main application views
              )
           }
            }
        };

        var personalTask = provider.RetrieveMultipleAsync(personalQuery, ct);
        var systemTask = provider.RetrieveMultipleAsync(systemQuery, ct);

        await Task.WhenAll(personalTask, systemTask);

        var allViews = new List<Entity>();

        foreach (var view in systemTask.Result.Entities)
        {
            view["viewtype"] = "System".t();
            allViews.Add(view);
        }

        foreach (var view in personalTask.Result.Entities)
        {
            view["viewtype"] = "Personal".t();
            allViews.Add(view);
        }

        return allViews.OrderBy(v => v.GetAttributeValue<string>("name")).ToList();
    }

    /// <inheritdoc />
    public void ClearMetadataCache()
    {
        _targetMetaCache.Clear();
        _sourceMetaCache.Clear();
    }

    #endregion

    #region IEntityService Implementation (Relationships)
    /// <inheritdoc />
    public async Task AssociateAsync(
       IDataverseProvider target,
       Entity entity,
       CancellationToken ct = default,
       Guid? callerId = null
    )
    {
        var references = entity.Attributes
           .Values.OfType<EntityReference>().ToList();

        if (references.Count < 2)
        {
            _logger.Warning(
               "Intersect entity {Key} does not have " +
               "two EntityReferences.",
               entity.LogicalName
            );

            throw new InvalidOperationException(
               "Invalid N:N relationship record."
            );
        }

        var request = new AssociateRequest
        {
            Target = references[0],
            Relationship = new Relationship(entity.LogicalName),
            RelatedEntities = new EntityReferenceCollection
        {
           references[1]
        }
        };

        await target.ExecuteAsync(request, ct, callerId);
    }
    #endregion
}
