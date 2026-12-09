namespace dvmig.RsToD365;

/// <summary>
/// Planned action for a single RapidStart record.
/// </summary>
public enum MigrationAction
{
    /// <summary>Already stamped; no work.</summary>
    SkipMigrated,

    /// <summary>No progress entry; create target and move children.</summary>
    CreateAndMove,

    /// <summary>Progress has target id; finish move and stamp.</summary>
    ResumeMove,
}
