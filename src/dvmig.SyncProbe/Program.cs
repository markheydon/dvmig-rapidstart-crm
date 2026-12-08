using dvmig.Core.Interfaces;
using dvmig.Core.Providers;
using dvmig.Core.Provisioning;
using dvmig.Core.Settings;
using dvmig.Core.Shared;
using dvmig.Core.Synchronization;
using Microsoft.Crm.Sdk.Messages;

namespace dvmig.SyncProbe;

internal static class Program
{
    private const string EntityLogicalName = "account";

    private static async Task<int> Main(string[] args)
    {
        var ct = CancellationToken.None;
        var settingsService = new SettingsService();
        var settings = settingsService.LoadSettings();
        var logger = new Logger();

        if (string.IsNullOrWhiteSpace(settings.SourceConnectionString))
        {
            WriteError(
               "Source connection string is empty. " +
               "Configure it in dvmig.Cli Settings first."
            );

            return 1;
        }

        if (string.IsNullOrWhiteSpace(settings.TargetConnectionString))
        {
            WriteError(
               "Target connection string is empty. " +
               "Configure it in dvmig.Cli Settings first."
            );

            return 1;
        }

        var sourceUrl = StringMasker.GetEnvironmentUrl(
           settings.SourceConnectionString
        );

        var targetUrl = StringMasker.GetEnvironmentUrl(
           settings.TargetConnectionString
        );

        WriteLine($"Source URL (from settings): {sourceUrl}");
        WriteLine($"Target URL (from settings): {targetUrl}");
        WriteLine();

        await using var sourceScope = await ConnectAsync(
           settings.SourceConnectionString,
           settings.SourceIsLegacy,
           "Source",
           ct
        );

        if (sourceScope.Provider == null)
            return 1;

        await using var targetScope = await ConnectAsync(
           settings.TargetConnectionString,
           settings.TargetIsLegacy,
           "Target",
           ct
        );

        if (targetScope.Provider == null)
            return 1;

        var source = sourceScope.Provider;
        var target = targetScope.Provider;

        if (args.Length > 0 &&
            string.Equals(args[0], "--diagnose-relationship", StringComparison.Ordinal))
        {
            return await RelationshipDiagnostics.RunAsync(
               args,
               source,
               target,
               ct
            );
        }

        var sourceWho = await GetWhoAmIAsync(logger, source, "Source", sourceUrl, ct);
        var targetWho = await GetWhoAmIAsync(logger, target, "Target", targetUrl, ct);
        WriteLine();

        if (sourceWho.OrganizationId == targetWho.OrganizationId)
        {
            WriteError(
               "Source and Target resolve to the same Dataverse organization " +
               $"(OrganizationId={sourceWho.OrganizationId}). " +
               "Sync cannot copy data between environments in this configuration. " +
               "Fix saved connection strings in dvmig.Cli Settings so each Url " +
               "points at the correct environment."
            );

            return 1;
        }

        var failureLogReady = await TryIsFailureLogReadyAsync(target, ct);

        WriteLine(
           $"Target dm_migrationfailure initialized: {failureLogReady}"
        );

        logger.Information(
           "Target dm_migrationfailure initialized: {Ready}",
           failureLogReady
        );

        WriteLine();

        var entityService = new EntityService(logger, target, source);

        var preflightOptions = new SyncOptions
        {
            MigrateOpenRecordsOnly = true
        };

        var sourcePreflightQuery = await entityService.BuildPreflightQueryAsync(
           EntityLogicalName,
           preflightOptions,
           ct
        );

        var sourceCount = await source.GetRecordCountAsync(
           EntityLogicalName,
           sourcePreflightQuery,
           ct
        );

        var targetCountBefore = await target.GetRecordCountAsync(
           EntityLogicalName,
           null,
           ct
        );

        WriteLine(
           $"Source account count (aggregate, in-scope open): {sourceCount}"
        );
        WriteLine($"Target account count before (aggregate): {targetCountBefore}");

        var sourceIds = await PagedIdCollector.CollectAsync(
           source,
           sourcePreflightQuery,
           ct
        );

        var targetIdsBefore = await PagedIdCollector.CollectAsync(
           target,
           SyncQueryBuilder.CreateIdOnlyQuery(EntityLogicalName),
           ct
        );

        var overlap = sourceIds.Intersect(targetIdsBefore).ToList();

        WriteLine($"Source account IDs (paged, in-scope open): {sourceIds.Count}");
        WriteLine($"Target account IDs before (paged): {targetIdsBefore.Count}");
        WriteLine($"Overlapping GUIDs: {overlap.Count}");

        if (overlap.Count > 0)
        {
            WriteLine("First overlapping GUIDs (up to 5):");

            foreach (var id in overlap.Take(5))
                WriteLine($"  {id}");
        }

        const bool forceResync = false;

        if (!forceResync &&
            sourceIds.Count > 0 &&
            overlap.Count == sourceIds.Count)
        {
            WriteLine();
            WriteWarning(
               "Every source account ID already exists on the target. " +
               "Sync will treat all accounts as already synced and will " +
               "not create rows (ForceResync is false)."
            );
        }

        WriteLine();
        Write("Start account sync? [y/n] ");

        var key = Console.ReadKey(intercept: true);
        WriteLine(key.KeyChar.ToString());
        WriteLine();

        if (key.Key is not ConsoleKey.Y)
        {
            WriteLine("Cancelled.");

            return 0;
        }

        var userResolver = new UserService(logger, source, target);
        var syncStateService = new SyncStateService();

        var engine = new SyncEngine(
           source,
           target,
           userResolver,
           logger,
           entityService,
           syncStateService
        );

        logger.Information("Initializing user mappings...");
        await engine.InitializeSyncAsync(ct);

        var options = new SyncOptions
        {
            StripMissingDependencies = true,
            AutoCreateRelatedRecords = settings.AutoCreateRelatedRecords,
            MaxDegreeOfParallelism = settings.MaxParallelism,
            ForceResync = forceResync,
            PreserveAuditData = true,
            MigrateOpenRecordsOnly = true
        };

        var reportedSuccess = 0;
        var reportedFailure = 0;

        var progress = new Progress<bool>(success =>
        {
            if (success)
                Interlocked.Increment(ref reportedSuccess);
            else
                Interlocked.Increment(ref reportedFailure);
        });

        logger.Information("Starting account sync...");
        var syncStarted = DateTime.UtcNow;

        await engine.SyncAsync(
           EntityLogicalName,
           options,
           query: null,
           recordProgress: progress,
           ct
        );

        var elapsed = DateTime.UtcNow - syncStarted;

        var targetCountAfter = await target.GetRecordCountAsync(
           EntityLogicalName,
           null,
           ct
        );

        var targetIdsAfter = await PagedIdCollector.CollectAsync(
           target,
           SyncQueryBuilder.CreateIdOnlyQuery(EntityLogicalName),
           ct
        );

        WriteLine();
        WriteLine($"Sync elapsed: {elapsed.TotalSeconds:F2}s");
        WriteLine($"Progress reported success: {reportedSuccess}");
        WriteLine($"Progress reported failure: {reportedFailure}");
        WriteLine($"Target account count after (aggregate): {targetCountAfter}");
        WriteLine($"Target account IDs after (paged): {targetIdsAfter.Count}");
        WriteLine(
           $"Target aggregate count delta: " +
           $"{targetCountAfter - targetCountBefore}"
        );
        WriteLine(
           $"Target paged ID delta: " +
           $"{targetIdsAfter.Count - targetIdsBefore.Count}"
        );
        WriteLine();
        WriteLine(
           $"Summary: overlapBefore={overlap.Count}, " +
           $"sourceIds={sourceIds.Count}, " +
           $"targetBefore={targetCountBefore}, " +
           $"targetAfter={targetCountAfter}, " +
           $"progressOk={reportedSuccess}, progressFail={reportedFailure}"
        );

        logger.Information(
           "Probe summary: overlapBefore={Overlap}, sourceIds={SourceIds}, " +
           "targetBefore={TargetBefore}, targetAfter={TargetAfter}, " +
           "progressOk={Ok}, progressFail={Fail}",
           overlap.Count,
           sourceIds.Count,
           targetCountBefore,
           targetCountAfter,
           reportedSuccess,
           reportedFailure
        );

        return 0;
    }

    private static async Task<ConnectionScope> ConnectAsync(
       string connectionString,
       bool isLegacy,
       string label,
       CancellationToken ct
    )
    {
        try
        {
            var provider = await ProviderFactory.CreateAsync(
               connectionString,
               isLegacy
            );

            return new ConnectionScope(provider);
        }
        catch (Exception ex)
        {
            WriteError($"{label} connection failed: {ex.GetBaseException().Message}");

            return new ConnectionScope(null);
        }
    }

    private static async Task<WhoAmIResponse> GetWhoAmIAsync(
       Logger logger,
       IDataverseProvider provider,
       string label,
       string settingsUrl,
       CancellationToken ct
    )
    {
        var response = (WhoAmIResponse)await provider.ExecuteAsync(
           new WhoAmIRequest(),
           ct
        );

        WriteLine(
           $"{label} WhoAmI: OrganizationId={response.OrganizationId}, " +
           $"UserId={response.UserId}, settingsUrl={settingsUrl}"
        );

        logger.Information(
           "{Label} WhoAmI: OrganizationId={OrgId}, UserId={UserId}, Url={Url}",
           label,
           response.OrganizationId,
           response.UserId,
           settingsUrl
        );

        return response;
    }

    private static async Task<bool> TryIsFailureLogReadyAsync(
       IDataverseProvider target,
       CancellationToken ct
    )
    {
        try
        {
            return await MigrationFailureLog.IsInitializedAsync(target, ct);
        }
        catch (Exception ex)
        {
            WriteWarning(
               "Could not read dm_migrationfailure metadata: " +
               $"{ex.GetBaseException().Message}"
            );

            return false;
        }
    }

    private static void WriteLine(string message = "") =>
        Console.WriteLine(message);

    private static void Write(string message) => Console.Write(message);

    private static void WriteError(string message) =>
        Console.Error.WriteLine($"ERROR: {message}");

    private static void WriteWarning(string message) =>
        Console.WriteLine($"WARNING: {message}");

    /// <summary>
    /// Disposes a connected provider when present.
    /// </summary>
    private sealed class ConnectionScope : IAsyncDisposable
    {
        public IDataverseProvider? Provider { get; }

        public ConnectionScope(IDataverseProvider? provider)
        {
            Provider = provider;
        }

        public async ValueTask DisposeAsync()
        {
            if (Provider is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync();
            else if (Provider is IDisposable disposable)
                disposable.Dispose();
        }
    }
}
