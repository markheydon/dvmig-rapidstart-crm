using dvmig.Core.Interfaces;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace dvmig.SyncProbe;

internal static class RelationshipDiagnostics
{
    private static readonly string[] ContactLinkColumns =
    [
        "fullname",
        "parentcustomerid",
        "accountid",
        "parentcontactid",
        "contactid"
    ];

    public static async Task<int> RunAsync(
       string[] args,
       IDataverseProvider source,
       IDataverseProvider target,
       CancellationToken ct
    )
    {
        if (args.Length < 3)
        {
            Console.Error.WriteLine(
               "Usage: --diagnose-relationship <accountId> <contactId>"
            );

            return 1;
        }

        if (!Guid.TryParse(args[1], out var accountId) ||
            !Guid.TryParse(args[2], out var contactId))
        {
            Console.Error.WriteLine("Account and contact IDs must be GUIDs.");

            return 1;
        }

        WriteHeading("Contact on source");
        await DumpContactAsync(source, contactId, ct);
        WriteHeading("Contact on target");
        await DumpContactAsync(target, contactId, ct);

        WriteHeading("Connections on source (account/contact endpoints)");
        await DumpConnectionsAsync(source, accountId, contactId, ct);

        WriteHeading("Connections on target (account/contact endpoints)");
        await DumpConnectionsAsync(target, accountId, contactId, ct);

        WriteHeading("Open tasks on source (sample)");
        await DumpOpenTasksSampleAsync(source, ct);

        WriteHeading("Target migration failures for task");
        await DumpTaskFailuresAsync(target, ct);

        return 0;
    }

    private static async Task DumpContactAsync(
       IDataverseProvider provider,
       Guid contactId,
       CancellationToken ct
    )
    {
        var contact = await provider.RetrieveAsync(
           "contact",
           contactId,
           ContactLinkColumns,
           ct
        );

        if (contact == null)
        {
            Console.WriteLine("  (not found)");

            return;
        }

        Console.WriteLine($"  fullname: {contact.GetAttributeValue<string>("fullname")}");
        WriteEntityReference(contact, "parentcustomerid");
        WriteEntityReference(contact, "accountid");
        WriteEntityReference(contact, "parentcontactid");

        var extra = contact.Attributes.Keys
           .Where(k =>
              k.Contains("account", StringComparison.OrdinalIgnoreCase) ||
              k.Contains("customer", StringComparison.OrdinalIgnoreCase) ||
              k.StartsWith("fw_", StringComparison.OrdinalIgnoreCase))
           .Except(ContactLinkColumns, StringComparer.OrdinalIgnoreCase)
           .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
           .ToList();

        if (extra.Count > 0)
        {
            Console.WriteLine("  Other account/customer/fw_* attributes:");

            foreach (var key in extra)
                WriteAttribute(contact, key);
        }
    }

    private static async Task DumpConnectionsAsync(
       IDataverseProvider provider,
       Guid accountId,
       Guid contactId,
       CancellationToken ct
    )
    {
        var query = new QueryExpression("connection")
        {
            ColumnSet = new ColumnSet(
               "name",
               "record1id",
               "record2id",
               "record1roleid",
               "record2roleid",
               "statecode",
               "statuscode"
            ),
            Criteria = new FilterExpression(LogicalOperator.Or)
        };

        query.Criteria.AddCondition(
           "record1id",
           ConditionOperator.Equal,
           accountId
        );
        query.Criteria.AddCondition(
           "record1id",
           ConditionOperator.Equal,
           contactId
        );
        query.Criteria.AddCondition(
           "record2id",
           ConditionOperator.Equal,
           accountId
        );
        query.Criteria.AddCondition(
           "record2id",
           ConditionOperator.Equal,
           contactId
        );

        var rows = await RetrieveAllAsync(provider, query, ct);

        if (rows.Count == 0)
        {
            Console.WriteLine("  (none)");

            return;
        }

        foreach (var row in rows)
        {
            Console.WriteLine(
               $"  {row.Id}: {row.GetAttributeValue<string>("name")}"
            );
            WriteEntityReference(row, "record1id");
            WriteEntityReference(row, "record2id");
            WriteEntityReference(row, "record1roleid");
            WriteEntityReference(row, "record2roleid");
        }
    }

    private static async Task DumpOpenTasksSampleAsync(
       IDataverseProvider provider,
       CancellationToken ct
    )
    {
        var query = new QueryExpression("task")
        {
            ColumnSet = new ColumnSet(
               "subject",
               "regardingobjectid",
               "statecode",
               "statuscode"
            ),
            Criteria = new FilterExpression(LogicalOperator.And)
        };

        query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);
        query.PageInfo = new PagingInfo { Count = 20, PageNumber = 1 };

        var batch = await provider.RetrieveMultipleAsync(query, ct);

        if (batch.Entities.Count == 0)
        {
            Console.WriteLine("  (none)");

            return;
        }

        foreach (var row in batch.Entities)
        {
            Console.WriteLine($"  {row.Id}: {row.GetAttributeValue<string>("subject")}");
            WriteEntityReference(row, "regardingobjectid");
        }
    }

    private static async Task DumpTaskFailuresAsync(
       IDataverseProvider target,
       CancellationToken ct
    )
    {
        var query = new QueryExpression("dm_migrationfailure")
        {
            ColumnSet = new ColumnSet(
               "dm_name",
               "dm_errormessage",
               "dm_entitylogicalname",
               "dm_sourceid"
            ),
            Criteria = new FilterExpression
            {
                Conditions =
            {
               new ConditionExpression(
                  "dm_entitylogicalname",
                  ConditionOperator.Equal,
                  "task"
               )
            }
            },
            Orders =
         {
            new OrderExpression("createdon", OrderType.Descending)
         },
            PageInfo = new PagingInfo { Count = 5, PageNumber = 1 }
        };

        try
        {
            var rows = await RetrieveAllAsync(target, query, ct);

            if (rows.Count == 0)
            {
                Console.WriteLine("  (no task rows in dm_migrationfailure or table missing)");

                return;
            }

            foreach (var row in rows)
            {
                var msg = row.GetAttributeValue<string>("dm_errormessage");

                Console.WriteLine($"  {row.GetAttributeValue<string>("dm_name")}");
                Console.WriteLine($"    {msg}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  Could not read failures: {ex.GetBaseException().Message}");
        }
    }

    private static async Task<List<Entity>> RetrieveAllAsync(
       IDataverseProvider provider,
       QueryExpression query,
       CancellationToken ct
    )
    {
        var results = new List<Entity>();
        var page = 1;
        string? pagingCookie = null;

        while (true)
        {
            query.PageInfo = new PagingInfo
            {
                PageNumber = page,
                Count = 5000,
                PagingCookie = pagingCookie
            };

            var batch = await provider.RetrieveMultipleAsync(query, ct);
            results.AddRange(batch.Entities);

            if (!batch.MoreRecords)
                break;

            pagingCookie = batch.PagingCookie;
            page++;
        }

        return results;
    }

    private static void WriteEntityReference(Entity entity, string attribute)
    {
        if (!entity.Contains(attribute))
        {
            Console.WriteLine($"  {attribute}: (missing)");

            return;
        }

        if (entity[attribute] is EntityReference er)
            Console.WriteLine($"  {attribute}: {er.LogicalName} {er.Id}");
        else
            Console.WriteLine($"  {attribute}: {entity[attribute]}");
    }

    private static void WriteAttribute(Entity entity, string attribute)
    {
        var value = entity[attribute];

        if (value is EntityReference er)
            Console.WriteLine($"  {attribute}: {er.LogicalName} {er.Id}");
        else
            Console.WriteLine($"  {attribute}: {value}");
    }

    private static void WriteHeading(string title)
    {
        Console.WriteLine();
        Console.WriteLine(title);
        Console.WriteLine(new string('-', title.Length));
    }
}
