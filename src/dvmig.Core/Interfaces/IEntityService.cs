using System.Collections.Concurrent;
using dvmig.Core.Synchronization;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace dvmig.Core.Interfaces;

/// <summary>
/// Defines the contract for a service that prepares entities
/// for synchronization to the target environment, handles metadata,
/// and record associations.
/// </summary>
public interface IEntityService
{
    #region Preparation & Mapping

    /// <summary>
    /// Prepares a source entity for creation or update in the target
    /// environment. Attributes not defined on the target metadata are omitted.
    /// </summary>
    Task<Entity> PrepareEntityForTargetAsync(
       Entity sourceEntity,
       EntityMetadata metadata,
       SyncOptions options,
       IUserService userResolver,
       ConcurrentDictionary<string, Guid> idMappingCache,
       CancellationToken ct = default
    );

    /// <summary>
    /// Attempts to find a matching record on the target environment.
    /// </summary>
    Task<Guid?> FindExistingOnTargetAsync(
       Entity entity,
       IDataverseProvider target,
       CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves all record IDs for a specific entity from a provider.
    /// </summary>
    Task<HashSet<Guid>> GetAllIdsAsync(
       IDataverseProvider provider,
       string logicalName,
       CancellationToken ct = default
    );

    #endregion

    #region Metadata & Querying

    /// <summary>
    /// Retrieves target environment metadata for a specific entity type,
    /// using a cache if possible.
    /// </summary>
    Task<EntityMetadata?> GetMetadataAsync(
       string entityLogicalName,
       CancellationToken ct = default
    );

    /// <summary>
    /// Generates a ColumnSet of attributes to retrieve from the source
    /// environment during synchronization. Attributes not on the target
    /// schema are omitted.
    /// </summary>
    Task<ColumnSet> GetValidColumnsAsync(
       string logicalName,
       CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves source environment metadata for a specific entity type,
    /// using a cache if possible.
    /// </summary>
    Task<EntityMetadata?> GetSourceMetadataAsync(
       string entityLogicalName,
       CancellationToken ct = default
    );

    /// <summary>
    /// Builds a sync query with source columns and programme open-record
    /// filters applied.
    /// </summary>
    Task<QueryExpression> BuildEntitySyncQueryAsync(
       string logicalName,
       SyncOptions options,
       QueryExpression? baseQuery = null,
       CancellationToken ct = default
    );

    /// <summary>
    /// Builds an id-only query with the same open-record filters used for sync.
    /// </summary>
    Task<QueryExpression> BuildPreflightQueryAsync(
       string logicalName,
       SyncOptions options,
       CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a list of all entities that are suitable for migration.
    /// </summary>
    Task<List<EntityMetadata>> GetMigrationEntitiesAsync(
       IDataverseProvider provider,
       bool includeHidden = true,
       CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves a list of personal and system views for a specific entity.
    /// </summary>
    Task<List<Entity>> GetViewsAsync(
       IDataverseProvider provider,
       string entityLogicalName,
       CancellationToken ct = default
    );

    /// <summary>
    /// Clears the internal metadata cache.
    /// </summary>
    void ClearMetadataCache();

    #endregion

    #region Relationships (N:N)

    /// <summary>
    /// Associates an N:N intersect record in the target environment.
    /// </summary>
    Task AssociateAsync(
       IDataverseProvider target,
       Entity entity,
       CancellationToken ct = default,
       Guid? callerId = null
    );

    #endregion
}
