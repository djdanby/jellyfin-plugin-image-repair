namespace Jellyfin.Plugin.ImageRepair.Services;

/// <summary>A Jellyfin system backup (created with Jellyfin's own backup service).</summary>
public sealed class BackupInfo
{
    public string Path { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public DateTimeOffset DateCreated { get; set; }

    public long SizeBytes { get; set; }

    public bool Database { get; set; }

    public bool Metadata { get; set; }
}
