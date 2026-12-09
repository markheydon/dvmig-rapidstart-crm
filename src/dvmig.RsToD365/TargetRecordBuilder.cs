using Microsoft.Xrm.Sdk;
using static dvmig.Core.Shared.SystemConstants;

namespace dvmig.RsToD365;

/// <summary>
/// Builds Dynamics 365 create entities from RapidStart rows.
/// </summary>
public static class TargetRecordBuilder
{
    /// <summary>
    /// Creates an incident entity from a RapidStart case row.
    /// </summary>
    public static Entity BuildIncident(Entity source, EntityFieldMap map)
    {
        var title = source.GetAttributeValue<string>(map.SourcePrimaryNameAttribute)
           ?? string.Empty;

        var target = new Entity(MigrationConstants.Incident)
        {
            [map.TargetPrimaryNameAttribute] = title,
        };

        CopyDescription(source, map, target, "description");
        CopyOwner(source, target);

        var customer = ResolveCustomer(source, map) ??
           throw new InvalidOperationException(
              $"Case {source.Id} has no account or contact customer."
           );

        target["customerid"] = customer;

        return target;
    }

    /// <summary>
    /// Creates an opportunity entity from a RapidStart opportunity row.
    /// </summary>
    public static Entity BuildOpportunity(Entity source, EntityFieldMap map)
    {
        var name = source.GetAttributeValue<string>(map.SourcePrimaryNameAttribute)
           ?? string.Empty;

        var target = new Entity(MigrationConstants.Opportunity)
        {
            [map.TargetPrimaryNameAttribute] = name,
        };

        CopyDescription(source, map, target, "description");
        CopyOwner(source, target);

        if (!string.IsNullOrWhiteSpace(map.SourceAccountLookupAttribute))
        {
            CopyLookup(
               source,
               map.SourceAccountLookupAttribute,
               target,
               "parentaccountid"
            );
        }

        if (!string.IsNullOrWhiteSpace(map.SourceContactLookupAttribute))
        {
            CopyLookup(
               source,
               map.SourceContactLookupAttribute,
               target,
               "parentcontactid"
            );
        }

        if (!string.IsNullOrWhiteSpace(map.SourceEstimatedValueAttribute) &&
            source.Contains(map.SourceEstimatedValueAttribute))
        {
            target["estimatedvalue"] = source[map.SourceEstimatedValueAttribute];
        }

        if (!string.IsNullOrWhiteSpace(map.SourceEstimatedCloseDateAttribute) &&
            source.Contains(map.SourceEstimatedCloseDateAttribute))
        {
            target["estimatedclosedate"] =
               source[map.SourceEstimatedCloseDateAttribute];
        }

        if (!target.Contains("parentaccountid") &&
            !target.Contains("parentcontactid"))
        {
            throw new InvalidOperationException(
               $"Opportunity {source.Id} has no parent account or contact."
            );
        }

        return target;
    }

    private static EntityReference? ResolveCustomer(Entity source, EntityFieldMap map)
    {
        if (string.IsNullOrWhiteSpace(map.SourceCustomerLookupAttribute))
            return null;

        var reference = source.GetAttributeValue<EntityReference>(
           map.SourceCustomerLookupAttribute
        );

        if (reference == null)
            return null;

        if (reference.LogicalName is "account" or "contact")
            return reference;

        return null;
    }

    private static void CopyDescription(
       Entity source,
       EntityFieldMap map,
       Entity target,
       string targetAttribute
    )
    {
        if (string.IsNullOrWhiteSpace(map.SourceDescriptionAttribute))
            return;

        if (!source.Contains(map.SourceDescriptionAttribute))
            return;

        target[targetAttribute] = source[map.SourceDescriptionAttribute];
    }

    private static void CopyOwner(Entity source, Entity target)
    {
        var owner = source.GetAttributeValue<EntityReference>(
           DataverseAttributes.OwnerId
        );

        if (owner != null)
            target[DataverseAttributes.OwnerId] = owner;
    }

    private static void CopyLookup(
       Entity source,
       string sourceAttribute,
       Entity target,
       string targetAttribute
    )
    {
        if (!source.Contains(sourceAttribute))
            return;

        var reference = source.GetAttributeValue<EntityReference>(sourceAttribute);

        if (reference != null)
            target[targetAttribute] = reference;
    }
}
