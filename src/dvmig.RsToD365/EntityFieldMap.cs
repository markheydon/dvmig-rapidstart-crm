namespace dvmig.RsToD365;

/// <summary>
/// Resolved attribute mapping between a RapidStart entity and Dynamics 365.
/// </summary>
public sealed class EntityFieldMap
{
    /// <summary>
    /// Source RapidStart entity logical name.
    /// </summary>
    public required string SourceEntityLogicalName { get; init; }

    /// <summary>
    /// Target Dynamics 365 entity logical name.
    /// </summary>
    public required string TargetEntityLogicalName { get; init; }

    /// <summary>
    /// Primary name attribute on the source entity.
    /// </summary>
    public required string SourcePrimaryNameAttribute { get; init; }

    /// <summary>
    /// Primary name attribute on the target entity.
    /// </summary>
    public required string TargetPrimaryNameAttribute { get; init; }

    /// <summary>
    /// Optional description attribute on the source entity.
    /// </summary>
    public string? SourceDescriptionAttribute { get; init; }

    /// <summary>
    /// Optional customer lookup on the source case entity.
    /// </summary>
    public string? SourceCustomerLookupAttribute { get; init; }

    /// <summary>
    /// Optional account lookup on the source opportunity entity.
    /// </summary>
    public string? SourceAccountLookupAttribute { get; init; }

    /// <summary>
    /// Optional contact lookup on the source opportunity entity.
    /// </summary>
    public string? SourceContactLookupAttribute { get; init; }

    /// <summary>
    /// Optional estimated value attribute on the source opportunity entity.
    /// </summary>
    public string? SourceEstimatedValueAttribute { get; init; }

    /// <summary>
    /// Optional estimated close date attribute on the source opportunity entity.
    /// </summary>
    public string? SourceEstimatedCloseDateAttribute { get; init; }

    /// <summary>
    /// Attributes to retrieve when loading source rows.
    /// </summary>
    public IReadOnlyList<string> SourceRetrieveColumns =>
       BuildRetrieveColumns();

    private string[] BuildRetrieveColumns()
    {
        var columns = new List<string>
        {
            SourcePrimaryNameAttribute,
            "statecode",
            "ownerid",
        };

        AddIfPresent(columns, SourceDescriptionAttribute);
        AddIfPresent(columns, SourceCustomerLookupAttribute);
        AddIfPresent(columns, SourceAccountLookupAttribute);
        AddIfPresent(columns, SourceContactLookupAttribute);
        AddIfPresent(columns, SourceEstimatedValueAttribute);
        AddIfPresent(columns, SourceEstimatedCloseDateAttribute);

        return columns.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static void AddIfPresent(List<string> columns, string? attribute)
    {
        if (!string.IsNullOrWhiteSpace(attribute))
            columns.Add(attribute);
    }
}
