using System.Runtime.InteropServices;
using System.Text.Json;
using dvmig.Core.Shared;

namespace dvmig.RsToD365;

/// <summary>
/// Persists source-to-target record ids for resume without duplicate creates.
/// </summary>
public sealed class MigrationProgressStore
{
    private static readonly JsonSerializerOptions SerializerOptions =
       new() { WriteIndented = true };

    private readonly string _filePath;

    private readonly Dictionary<string, Guid> _entries;

    /// <summary>
    /// Initializes a new instance and loads any existing progress file.
    /// </summary>
    public MigrationProgressStore()
    {
        var folder = GetSettingsFolder();
        _filePath = Path.Combine(folder, MigrationConstants.ProgressFileName);
        _entries = LoadFromDisk(_filePath);
    }

    /// <summary>
    /// Gets the target record id for a source key, if present.
    /// </summary>
    public bool TryGetTargetId(string sourceEntity, Guid sourceId, out Guid targetId)
    {
        var key = BuildKey(sourceEntity, sourceId);

        return _entries.TryGetValue(key, out targetId);
    }

    /// <summary>
    /// Records a newly created target id for a source row.
    /// </summary>
    public async Task SaveTargetIdAsync(
       string sourceEntity,
       Guid sourceId,
       Guid targetId,
       CancellationToken ct = default
    )
    {
        var key = BuildKey(sourceEntity, sourceId);
        _entries[key] = targetId;
        await SaveToDiskAsync(ct);
    }

    private async Task SaveToDiskAsync(CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(_entries, SerializerOptions);

        await File.WriteAllTextAsync(_filePath, json, ct);
    }

    private static string BuildKey(string sourceEntity, Guid sourceId) =>
        $"{sourceEntity}|{sourceId:D}";

    private static Dictionary<string, Guid> LoadFromDisk(string filePath)
    {
        if (!File.Exists(filePath))
            return new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var json = File.ReadAllText(filePath);
            var loaded = JsonSerializer.Deserialize<Dictionary<string, Guid>>(json);

            return loaded ??
                   new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string GetSettingsFolder()
    {
        string folder;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            folder = Path.Combine(
               Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
               SystemConstants.AppConstants.AppName
            );
        }
        else
        {
            folder = Path.Combine(
               Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
               "." + SystemConstants.AppConstants.AppName
            );
        }

        if (!Directory.Exists(folder))
            Directory.CreateDirectory(folder);

        return folder;
    }
}
