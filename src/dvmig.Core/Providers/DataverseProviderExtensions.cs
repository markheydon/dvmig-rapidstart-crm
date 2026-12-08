using System.Globalization;
using System.ServiceModel;
using System.Text.RegularExpressions;
using dvmig.Core.Interfaces;
using dvmig.Core.Shared;
using Microsoft.Crm.Sdk.Messages;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Metadata;
using Microsoft.Xrm.Sdk.Query;

namespace dvmig.Core.Providers;

/// <summary>
/// Provides extension methods for <see cref="IDataverseProvider"/>.
/// </summary>
public static class DataverseProviderExtensions
{
    /// <summary>
    /// Determines whether the specified exception indicates that 
    /// the requested record or object does not exist in Dataverse.
    /// </summary>
    /// <param name="ex">The exception to check.</param>
    /// <returns>True if it is a "Not Found" exception.</returns>
    private const int ObjectDoesNotExistErrorCode = unchecked((int)0x80040217);

    public static bool IsNotFoundException(this Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            if (IsNotFoundFault(current))
                return true;
        }

        return false;
    }

    private static bool IsNotFoundFault(Exception ex)
    {
        if (ex is FaultException<OrganizationServiceFault> organizationFault &&
            organizationFault.Detail?.ErrorCode == ObjectDoesNotExistErrorCode)
        {
            return true;
        }

        if (ex is not FaultException faultEx)
            return false;

        var doesNotExist = SystemConstants.ErrorCodes.DoesNotExist;
        var comparison = StringComparison.OrdinalIgnoreCase;

        return faultEx.Message.Contains(doesNotExist, comparison) ||
               faultEx.Message.Contains(
                  SystemConstants.ErrorKeywords.DoesNotExist,
                  comparison
               ) ||
               faultEx.Message.Contains("Could not find an entity", comparison);
    }

    /// <summary>
    /// Retrieves the primary ID attribute name for a given 
    /// entity logical name.
    /// </summary>
    /// <param name="provider">The Dataverse provider.</param>
    /// <param name="logicalName">The logical name of the entity.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The primary ID attribute name, or null.</returns>
    public static async Task<string?> GetPrimaryIdAttributeAsync(
       this IDataverseProvider provider,
       string logicalName,
       CancellationToken ct = default
    )
    {
        var request = new RetrieveEntityRequest
        {
            LogicalName = logicalName,
            EntityFilters = EntityFilters.Entity
        };

        var metaResponse = (RetrieveEntityResponse)await provider
           .ExecuteAsync(request, ct);

        return metaResponse.EntityMetadata.PrimaryIdAttribute;
    }

    /// <summary>
    /// Gets the total record count for a specific entity type, optionally 
    /// filtered by a query.
    /// </summary>
    /// <param name="provider">The Dataverse provider.</param>
    /// <param name="entityName">The logical name of the entity.</param>
    /// <param name="query">Optional query expression for filtering.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns>The total number of records.</returns>
    public static async Task<long> GetRecordCountAsync(
       this IDataverseProvider provider,
       string entityName,
       QueryExpression? query = null,
       CancellationToken ct = default
    )
    {
        var primaryId = await provider.GetPrimaryIdAttributeAsync(
           entityName,
           ct
        ) ?? $"{entityName}id";

        string fetchXml;

        if (query != null)
        {
            var conversionRequest = new QueryExpressionToFetchXmlRequest
            {
                Query = query
            };

            var conversionResponse = (QueryExpressionToFetchXmlResponse)
               await provider.ExecuteAsync(conversionRequest, ct);

            fetchXml = conversionResponse.FetchXml;

            // Remove existing attributes to make it an aggregate query
            fetchXml = Regex.Replace(fetchXml, "<attribute[^>]+?/>", "");

            fetchXml = Regex.Replace(
               fetchXml,
               "<attribute[^>]+?>.*?</attribute>",
               "",
               RegexOptions.Singleline
            );

            // Remove order clauses as they are not allowed in aggregate queries
            fetchXml = Regex.Replace(fetchXml, "<order[^>]+?/>", "");

            fetchXml = fetchXml.Replace("<fetch", "<fetch aggregate='true'");

            fetchXml = Regex.Replace(
               fetchXml,
               $"(<entity name=[\"']{entityName}[\"']>)",
               $"$1<attribute name='{primaryId}' alias='count' aggregate='count' />",
               RegexOptions.IgnoreCase
            );
        }
        else
        {
            fetchXml = $@"
               <fetch aggregate='true'>
                 <entity name='{entityName}'>
                   <attribute name='{primaryId}' alias='count' aggregate='count' />
                 </entity>
               </fetch>";
        }

        var result = await provider.RetrieveMultipleAsync(
           new FetchExpression(fetchXml),
           ct
        );

        if (result.Entities.Count > 0 &&
            result.Entities[0].Contains("count"))
        {
            var entity = result.Entities[0];
            var aliasedValue = (AliasedValue)entity["count"];

            return Convert.ToInt64(
               aliasedValue.Value,
               CultureInfo.InvariantCulture
            );
        }

        return await CountRecordsByPagingAsync(provider, entityName, query, ct);
    }

    private static async Task<long> CountRecordsByPagingAsync(
       IDataverseProvider provider,
       string entityName,
       QueryExpression? filterQuery,
       CancellationToken ct
    )
    {
        var query = filterQuery != null
           ? new QueryExpression(filterQuery.EntityName)
           {
               Criteria = filterQuery.Criteria,
           }
           : new QueryExpression(entityName);

        query.ColumnSet = new ColumnSet(false);
        query.PageInfo = new PagingInfo
        {
            Count = 5000,
            PageNumber = 1
        };

        long total = 0;

        while (true)
        {
            var page = await provider.RetrieveMultipleAsync(query, ct);
            total += page.Entities.Count;

            if (!page.MoreRecords)
                break;

            query.PageInfo.PageNumber++;
            query.PageInfo.PagingCookie = page.PagingCookie;
        }

        return total;
    }
}
