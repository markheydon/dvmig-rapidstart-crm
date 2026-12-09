using dvmig.Core.Interfaces;
using Microsoft.Xrm.Sdk.Metadata;

namespace dvmig.RsToD365;

/// <summary>
/// Resolves attribute names from entity metadata on the target org.
/// </summary>
public static class FieldMapResolver
{
    /// <summary>
    /// Builds field maps for case and opportunity migration.
    /// </summary>
    public static async Task<(EntityFieldMap Case, EntityFieldMap Opportunity)>
       ResolveAsync(
          IDataverseProvider provider,
          CancellationToken ct = default
       )
    {
        var fwCaseMeta = await RequireMetadataAsync(
           provider,
           MigrationConstants.FwCase,
           ct
        );

        var fwOppMeta = await RequireMetadataAsync(
           provider,
           MigrationConstants.FwOpportunity,
           ct
        );

        var incidentMeta = await RequireMetadataAsync(
           provider,
           MigrationConstants.Incident,
           ct
        );

        var opportunityMeta = await RequireMetadataAsync(
           provider,
           MigrationConstants.Opportunity,
           ct
        );

        var caseMap = BuildCaseMap(fwCaseMeta, incidentMeta);
        var oppMap = BuildOpportunityMap(fwOppMeta, opportunityMeta);

        return (caseMap, oppMap);
    }

    private static EntityFieldMap BuildCaseMap(
       EntityMetadata fwCase,
       EntityMetadata incident
    )
    {
        var customerLookup = ResolveCaseCustomerLookup(fwCase) ??
           throw new InvalidOperationException(
              $"Could not resolve a customer account or contact lookup on " +
              $"{MigrationConstants.FwCase}. Inspect entity metadata and " +
              "extend FieldMapResolver if the attribute name is non-standard."
           );

        return new EntityFieldMap
        {
            SourceEntityLogicalName = MigrationConstants.FwCase,
            TargetEntityLogicalName = MigrationConstants.Incident,
            SourcePrimaryNameAttribute = RequirePrimaryName(fwCase),
            TargetPrimaryNameAttribute = RequirePrimaryName(incident),
            SourceDescriptionAttribute = FindAttribute(fwCase, "description"),
            SourceCustomerLookupAttribute = customerLookup,
        };
    }

    private static EntityFieldMap BuildOpportunityMap(
       EntityMetadata fwOpp,
       EntityMetadata opportunity
    )
    {
        return new EntityFieldMap
        {
            SourceEntityLogicalName = MigrationConstants.FwOpportunity,
            TargetEntityLogicalName = MigrationConstants.Opportunity,
            SourcePrimaryNameAttribute = RequirePrimaryName(fwOpp),
            TargetPrimaryNameAttribute = RequirePrimaryName(opportunity),
            SourceDescriptionAttribute = FindAttribute(fwOpp, "description"),
            SourceAccountLookupAttribute =
               ResolveLookup(fwOpp, "account", "parentaccountid", "accountid"),
            SourceContactLookupAttribute =
               ResolveLookup(fwOpp, "contact", "parentcontactid", "contactid"),
            SourceEstimatedValueAttribute =
               FindFirst(fwOpp, "estimatedvalue", "totallineitemamount"),
            SourceEstimatedCloseDateAttribute =
               FindFirst(fwOpp, "estimatedclosedate", "actualclosedate"),
        };
    }

    private static string? ResolveCaseCustomerLookup(EntityMetadata fwCase)
    {
        var explicitName = FindFirst(
           fwCase,
           "customerid",
           "fw_customerid",
           "fw_accountid",
           "fw_contactid",
           "accountid",
           "contactid"
        );

        if (explicitName != null)
            return explicitName;

        return FindCustomerLookupByTargets(fwCase);
    }

    private static string? FindCustomerLookupByTargets(EntityMetadata metadata)
    {
        if (metadata.Attributes == null)
            return null;

        foreach (var attribute in metadata.Attributes)
        {
            if (attribute is not LookupAttributeMetadata lookup)
                continue;

            var targets = lookup.Targets ?? Array.Empty<string>();

            if (targets.Contains("account", StringComparer.OrdinalIgnoreCase) ||
                targets.Contains("contact", StringComparer.OrdinalIgnoreCase))
            {
                return lookup.LogicalName;
            }
        }

        return null;
    }

    private static string? ResolveLookup(
       EntityMetadata metadata,
       string targetEntity,
       params string[] preferredNames
    )
    {
        var preferred = FindFirst(metadata, preferredNames);

        if (preferred != null)
            return preferred;

        if (metadata.Attributes == null)
            return null;

        foreach (var attribute in metadata.Attributes)
        {
            if (attribute is not LookupAttributeMetadata lookup)
                continue;

            if (lookup.Targets?.Contains(
                   targetEntity,
                   StringComparer.OrdinalIgnoreCase) == true)
            {
                return lookup.LogicalName;
            }
        }

        return null;
    }

    private static string? FindAttribute(EntityMetadata metadata, string name)
    {
        return metadata.Attributes?.Any(a =>
           string.Equals(a.LogicalName, name, StringComparison.OrdinalIgnoreCase))
           == true
           ? name
           : null;
    }

    private static string? FindFirst(EntityMetadata metadata, params string[] names)
    {
        foreach (var name in names)
        {
            var found = FindAttribute(metadata, name);

            if (found != null)
                return found;
        }

        return null;
    }

    private static string RequirePrimaryName(EntityMetadata metadata)
    {
        if (string.IsNullOrWhiteSpace(metadata.PrimaryNameAttribute))
        {
            throw new InvalidOperationException(
               $"Entity {metadata.LogicalName} has no primary name attribute."
            );
        }

        return metadata.PrimaryNameAttribute;
    }

    private static async Task<EntityMetadata> RequireMetadataAsync(
       IDataverseProvider provider,
       string logicalName,
       CancellationToken ct
    )
    {
        return await provider.GetEntityMetadataAsync(logicalName, ct) ??
           throw new InvalidOperationException(
              $"Could not retrieve metadata for entity {logicalName}."
           );
    }
}
