namespace dvmig.RsToD365;

/// <summary>
/// Constants for the RapidStart to Dynamics 365 one-off copy tool.
/// </summary>
internal static class MigrationConstants
{
    public const string FwCase = "fw_case";
    public const string FwOpportunity = "fw_opportunity";
    public const string Incident = "incident";
    public const string Opportunity = "opportunity";
    public const string Annotation = "annotation";
    public const string ActivityPointer = "activitypointer";

    public const string MigratedPrefix = "MIGRATED ";
    public const string ProgressFileName = "rs-to-d365-progress.json";
}
