using System.ServiceModel;
using dvmig.Core.Interfaces;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.Core.Provisioning;

/// <summary>
/// Implementation of <see cref="IEnvironmentService"/> that manages 
/// the environment lifecycle and readiness.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EnvironmentService"/> 
/// class.
/// </remarks>
/// <param name="logger">The logger instance.</param>
public class EnvironmentService(ILogger logger)
   : Interfaces.IEnvironmentService
{
    private readonly ILogger _logger = logger;

    private enum AttributeType
    {
        String,
        Memo,
        DateTime,
        Lookup
    }

    /// <inheritdoc />
    public async Task<bool> ValidateTargetEnvironmentAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    )
    {
        try
        {
            var failureMeta = await target.GetEntityMetadataAsync(
               MigrationFailure.EntityLogicalName,
               ct
            );

            return HasFailureLogSchema(failureMeta);
        }
        catch
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task InstallComponentsAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    )
    {
        _logger.Information("Starting component installation...");

        await EnsureFailureLogEntityAsync(target, ct);

        _logger.Information("Publishing schema changes...");
        await target.ExecuteAsync(new PublishAllXmlRequest(), ct);

        _logger.Information("Component installation completed.");
    }

    /// <inheritdoc />
    public async Task UninstallComponentsAsync(
       IDataverseProvider target,
       CancellationToken ct = default
    )
    {
        _logger.Information("Starting component uninstallation...");

        await DropEntityIfPresentAsync(
           target,
           MigrationFailure.EntityLogicalName,
           ct
        );

        _logger.Information("Publishing changes...");
        await target.ExecuteAsync(new PublishAllXmlRequest(), ct);

        _logger.Information("Component uninstallation completed.");
    }

    private static bool HasFailureLogSchema(EntityMetadata? failureMeta)
    {
        if (failureMeta?.Attributes == null ||
            failureMeta.Attributes.Length == 0)
        {
            return false;
        }

        ReadOnlySpan<string> requiredAttributes =
        [
            MigrationFailure.Name,
            MigrationFailure.SourceId,
            MigrationFailure.EntityLogicalNameAttr,
            MigrationFailure.ErrorMessage,
            MigrationFailure.Timestamp,
        ];

        foreach (var attributeName in requiredAttributes)
        {
            if (!failureMeta.Attributes.Any(
                   a => a.LogicalName == attributeName))
            {
                return false;
            }
        }

        return true;
    }

    #region Schema Logic

    private async Task EnsureFailureLogEntityAsync(
       IDataverseProvider target,
       CancellationToken ct
    )
    {
        var entityName = MigrationFailure.EntityLogicalName;
        var existingMeta = await target.GetEntityMetadataAsync(
           entityName,
           ct
        );

        if (existingMeta == null)
        {
            _logger.Information(
               "Creating '{Entity}' entity...",
               entityName
            );

            var entityReq = new CreateEntityRequest
            {
                Entity = new EntityMetadata
                {
                    SchemaName = entityName,
                    LogicalName = entityName,
                    DisplayName = new Label(
                     "DVMig Failure",
                     AppConstants.LanguageCode
                  ),
                    DisplayCollectionName = new Label(
                     "DVMig Failures",
                     AppConstants.LanguageCode
                  ),
                    OwnershipType = OwnershipTypes.UserOwned,
                    IsActivity = false
                },
                PrimaryAttribute = new StringAttributeMetadata
                {
                    SchemaName = MigrationFailure.Name,
                    LogicalName = MigrationFailure.Name,
                    DisplayName = new Label("Name", AppConstants.LanguageCode),
                    MaxLength = 100
                }
            };

            await target.ExecuteAsync(entityReq, ct);
            await Task.Delay(
               100,
               ct
            );

            existingMeta = await target.GetEntityMetadataAsync(
               entityName,
               ct
            );
        }

        await CreateAttributeIfMissingAsync(
           target,
           entityName,
           existingMeta!,
           MigrationFailure.SourceId,
           "Source Record ID",
           ct
        );

        await CreateAttributeIfMissingAsync(
           target,
           entityName,
           existingMeta!,
           MigrationFailure.EntityLogicalNameAttr,
           "Entity Logical Name",
           ct
        );

        await CreateAttributeIfMissingAsync(
           target,
           entityName,
           existingMeta!,
           MigrationFailure.ErrorMessage,
           "Error Message",
           ct,
           AttributeType.Memo
        );

        await CreateAttributeIfMissingAsync(
           target,
           entityName,
           existingMeta!,
           MigrationFailure.Timestamp,
           "Failure Timestamp",
           ct,
           AttributeType.DateTime
        );
    }

    private async Task CreateAttributeIfMissingAsync(
       IDataverseProvider target,
       string entityLogicalName,
       EntityMetadata entityMeta,
       string schemaName,
       string displayName,
       CancellationToken ct,
       AttributeType type = AttributeType.String,
       string? lookupTarget = null
    )
    {
        if (entityMeta.Attributes != null &&
            entityMeta.Attributes.Any(a => a.LogicalName == schemaName))
            return;

        _logger.Information(
           "Creating attribute {Attr} on {Entity}...",
           schemaName,
           entityLogicalName
        );

        AttributeMetadata attr = type switch
        {
            AttributeType.Memo => new MemoAttributeMetadata
            {
                SchemaName = schemaName,
                LogicalName = schemaName.ToLowerInvariant(),
                DisplayName = new Label(displayName, AppConstants.LanguageCode),
                MaxLength = AppConstants
                                .MaxMemoFieldLength
            },
            AttributeType.DateTime => new DateTimeAttributeMetadata
            {
                SchemaName = schemaName,
                LogicalName = schemaName.ToLowerInvariant(),
                DisplayName = new Label(displayName, AppConstants.LanguageCode),
                Format = DateTimeFormat.DateAndTime
            },
            AttributeType.Lookup => new LookupAttributeMetadata
            {
                SchemaName = schemaName,
                LogicalName = schemaName.ToLowerInvariant(),
                DisplayName = new Label(displayName, AppConstants.LanguageCode),
                Targets = new[] { lookupTarget! }
            },
            _ => new StringAttributeMetadata
            {
                SchemaName = schemaName,
                LogicalName = schemaName.ToLowerInvariant(),
                DisplayName = new Label(displayName, AppConstants.LanguageCode),
                MaxLength = 200
            }
        };

        var req = new CreateAttributeRequest
        {
            EntityName = entityLogicalName,
            Attribute = attr
        };

        await target.ExecuteAsync(req, ct);
        await Task.Delay(10, ct); // Gap for consistency
    }

    private async Task DropEntityIfPresentAsync(
       IDataverseProvider target,
       string logicalName,
       CancellationToken ct
    )
    {
        _logger.Information(
           "Checking for '{Entity}' entity...",
           logicalName
        );

        var existingMeta = await target.GetEntityMetadataAsync(
           logicalName,
           ct
        );

        if (existingMeta != null)
        {
            _logger.Information(
               "Deleting '{Entity}' entity...",
               logicalName
            );

            try
            {
                var request = new DeleteEntityRequest
                {
                    LogicalName = logicalName
                };

                await target.ExecuteAsync(request, ct);
            }
            catch (FaultException ex) when (
               ex.Message.Contains("referenced by")
            )
            {
                _logger.Warning(
                   "Deletion of {Entity} failed due to dependencies.",
                   logicalName
                );

                var depReq = new RetrieveDependenciesForDeleteRequest
                {
                    ComponentType = 1, // Entity
                    ObjectId = existingMeta.MetadataId ?? Guid.Empty
                };

                var depRes = await target.ExecuteAsync(depReq, ct)
                   as RetrieveDependenciesForDeleteResponse;

                var blockers = new List<string>();

                if (depRes?.EntityCollection.Entities.Any() == true)
                {
                    foreach (var dep in depRes.EntityCollection.Entities)
                    {
                        var depType = dep.GetAttributeValue<OptionSetValue>(
                           "dependentcomponenttype")?.Value;
                        var depId = dep.GetAttributeValue<Guid>(
                           "dependentcomponentobjectid");

                        string? depName = await TryGetDependencyNameAsync(
                           target,
                           depType ?? 0,
                           depId,
                           ct
                        );

                        if (!string.IsNullOrEmpty(depName))
                            blockers.Add($"{depName} (Type {depType})");
                        else
                            blockers.Add(
                               $"Unknown Component {depId} (Type {depType})"
                            );
                    }
                }

                var blockerList = blockers.Count > 0
                   ? string.Join(", ", blockers)
                   : "unidentified components";

                var errorMsg =
                   $"Cannot delete entity '{logicalName}' because it is " +
                   $"referenced by: {blockerList}. Please manually remove " +
                   "these references (e.g., from Model-driven Apps, " +
                   "Sitemaps, or Solutions) before trying again.";

                _logger.Error(errorMsg);

                throw new InvalidOperationException(errorMsg, ex);
            }
        }
        else
            _logger.Information(
               "'{Entity}' entity not found.",
               logicalName
            );
    }

    private static async Task<string?> TryGetDependencyNameAsync(
       IDataverseProvider target,
       int type,
       Guid id,
       CancellationToken ct
    )
    {
        try
        {
            string? entityName = type switch
            {
                62 => "sdkmessageprocessingstep",
                80 => "appmodule",
                29 => "workflow",
                60 => "systemform",
                24 => "systemform",
                _ => null
            };

            if (entityName == null)
                return null;

            var result = await target.RetrieveAsync(
               entityName,
               id,
               new[] { DataverseAttributes.Name },
               ct
            );

            return result?.GetAttributeValue<string>(
               DataverseAttributes.Name
            );
        }
        catch
        {
            return null;
        }
    }

    #endregion
}
