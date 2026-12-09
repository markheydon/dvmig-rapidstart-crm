namespace dvmig.Core.Synchronization;

/// <summary>
/// Contains configuration options that dictate the behavior of the
/// synchronization process.
/// </summary>
public class SyncOptions
{
    /// <summary>
    /// Gets or sets a value indicating whether to map source created-by
    /// and modified-by users on the target via <c>CallerId</c> (timestamps
    /// are not rewritten; see ADR-0001).
    /// </summary>
    public bool PreserveAuditData { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to automatically strip
    /// unresolvable lookups and retry the sync.
    /// </summary>
    public bool StripMissingDependencies { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to automatically create
    /// missing related records.
    /// </summary>
    public bool AutoCreateRelatedRecords { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum number of concurrent requests to the
    /// target environment.
    /// </summary>
    public int MaxDegreeOfParallelism { get; set; } = 10;

    /// <summary>
    /// Gets or sets a value indicating whether to force a re-sync of
    /// all records, bypassing the local state check.
    /// </summary>
    public bool ForceResync { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to sync only open records
    /// (source <c>statecode</c> 0) on non-activity entities that support
    /// state. Activity entities sync all rows regardless of this flag.
    /// </summary>
    public bool MigrateOpenRecordsOnly { get; set; } = true;

    /// <summary>
    /// Creates a copy of the current options with ForceResync set to true.
    /// </summary>
    public SyncOptions CloneWithForceResync()
    {
        return new SyncOptions
        {
            PreserveAuditData = PreserveAuditData,
            StripMissingDependencies = StripMissingDependencies,
            AutoCreateRelatedRecords = AutoCreateRelatedRecords,
            MaxDegreeOfParallelism = MaxDegreeOfParallelism,
            MigrateOpenRecordsOnly = MigrateOpenRecordsOnly,
            ForceResync = true
        };
    }
}
