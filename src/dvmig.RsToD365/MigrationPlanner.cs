namespace dvmig.RsToD365;

/// <summary>
/// Pure planning helpers for idempotent migration runs.
/// </summary>
public static class MigrationPlanner
{
    /// <summary>
    /// Returns true when the primary name indicates a completed migration.
    /// </summary>
    public static bool ShouldSkipByPrefix(string? primaryName)
    {
        if (string.IsNullOrWhiteSpace(primaryName))
            return false;

        return primaryName.StartsWith(
           MigrationConstants.MigratedPrefix,
           StringComparison.Ordinal
        );
    }

    /// <summary>
    /// Builds the stamped primary name after a successful migration.
    /// </summary>
    public static string StampPrimaryName(string currentName)
    {
        if (ShouldSkipByPrefix(currentName))
            return currentName;

        return MigrationConstants.MigratedPrefix + currentName;
    }

    /// <summary>
    /// Chooses the migration action for a source record.
    /// </summary>
    public static MigrationAction DecideAction(
       string? primaryName,
       bool hasProgressTargetId
    )
    {
        if (ShouldSkipByPrefix(primaryName))
            return MigrationAction.SkipMigrated;

        return hasProgressTargetId
           ? MigrationAction.ResumeMove
           : MigrationAction.CreateAndMove;
    }
}
