using dvmig.Core.Interfaces;
using dvmig.Core.Providers;
using dvmig.Core.Settings;
using dvmig.Core.Shared;
using Microsoft.Crm.Sdk.Messages;

namespace dvmig.RsToD365;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var apply = args.Contains("--apply", StringComparer.OrdinalIgnoreCase);
        var ct = CancellationToken.None;

        var settings = new SettingsService().LoadSettings();

        if (string.IsNullOrWhiteSpace(settings.TargetConnectionString))
        {
            WriteError(
               "Target connection string is empty. " +
               "Configure it in dvmig.Cli Settings first."
            );

            return 1;
        }

        var targetUrl = StringMasker.GetEnvironmentUrl(
           settings.TargetConnectionString
        );

        Console.WriteLine($"Target URL (from settings): {targetUrl}");
        Console.WriteLine($"Mode: {(apply ? "apply (writes enabled)" : "dry-run")}");
        Console.WriteLine();

        await using var scope = await ConnectAsync(
           settings.TargetConnectionString,
           settings.TargetIsLegacy,
           ct
        );

        if (scope.Provider == null)
            return 1;

        var provider = scope.Provider;

        EntityFieldMap caseMap;
        EntityFieldMap opportunityMap;

        try
        {
            (caseMap, opportunityMap) = await FieldMapResolver.ResolveAsync(provider, ct);
        }
        catch (Exception ex)
        {
            WriteError($"Field map resolution failed: {ex.Message}");

            return 1;
        }

        WriteFieldMap(caseMap);
        WriteFieldMap(opportunityMap);
        Console.WriteLine();

        var who = (WhoAmIResponse)await provider.ExecuteAsync(new WhoAmIRequest(), ct);
        Console.WriteLine(
           $"Target WhoAmI: OrganizationId={who.OrganizationId}, UserId={who.UserId}"
        );
        Console.WriteLine();

        var runner = new RsToD365Runner(
           provider,
           new MigrationProgressStore(),
           apply
        );

        await runner.RunAsync(caseMap, opportunityMap, ct);

        return runner.HadFailures ? 1 : 0;
    }

    private static void WriteFieldMap(EntityFieldMap map)
    {
        Console.WriteLine(
           $"Field map {map.SourceEntityLogicalName} -> {map.TargetEntityLogicalName}:"
        );
        Console.WriteLine($"  source primary: {map.SourcePrimaryNameAttribute}");
        Console.WriteLine($"  target primary: {map.TargetPrimaryNameAttribute}");

        if (map.SourceDescriptionAttribute != null)
            Console.WriteLine($"  description: {map.SourceDescriptionAttribute}");

        if (map.SourceCustomerLookupAttribute != null)
            Console.WriteLine($"  customer: {map.SourceCustomerLookupAttribute}");

        if (map.SourceAccountLookupAttribute != null)
            Console.WriteLine($"  account: {map.SourceAccountLookupAttribute}");

        if (map.SourceContactLookupAttribute != null)
            Console.WriteLine($"  contact: {map.SourceContactLookupAttribute}");

        if (map.SourceEstimatedValueAttribute != null)
            Console.WriteLine($"  value: {map.SourceEstimatedValueAttribute}");

        if (map.SourceEstimatedCloseDateAttribute != null)
            Console.WriteLine(
               $"  close date: {map.SourceEstimatedCloseDateAttribute}"
            );
    }

    private static async Task<ConnectionScope> ConnectAsync(
       string connectionString,
       bool isLegacy,
       CancellationToken ct
    )
    {
        try
        {
            var provider = await ProviderFactory.CreateAsync(connectionString, isLegacy);

            return new ConnectionScope(provider);
        }
        catch (Exception ex)
        {
            WriteError($"Target connection failed: {ex.GetBaseException().Message}");

            return new ConnectionScope(null);
        }
    }

    private static void WriteError(string message) =>
        Console.Error.WriteLine($"ERROR: {message}");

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
