using dvmig.Core.Interfaces;
using Microsoft.Xrm.Sdk.Query;

namespace dvmig.SyncProbe;

/// <summary>
/// Retrieves all record primary keys for an entity using paged queries.
/// </summary>
internal static class PagedIdCollector
{
    private const int PageSize = 5000;

    /// <summary>
    /// Loads every record id matching the query.
    /// </summary>
    public static async Task<HashSet<Guid>> CollectAsync(
       IDataverseProvider provider,
       QueryExpression query,
       CancellationToken ct = default
    )
    {
        var ids = new HashSet<Guid>();

        query.PageInfo = new PagingInfo
        {
            Count = PageSize,
            PageNumber = 1
        };

        while (true)
        {
            var page = await provider.RetrieveMultipleAsync(query, ct);

            foreach (var entity in page.Entities)
                ids.Add(entity.Id);

            if (!page.MoreRecords)
                break;

            query.PageInfo.PageNumber++;
            query.PageInfo.PagingCookie = page.PagingCookie;
        }

        return ids;
    }
}
