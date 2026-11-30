using System.Runtime.InteropServices;
using MediaBrowser.Controller;

namespace Jellyfin.Plugin.ImageRepair.Services;

/// <param name="Key">Translation key for the label (the settings page translates it).</param>
public sealed record StoragePathEntry(string Key, string Label, string Path, bool Exists, string? Hint);

public sealed class StoragePathsResponse
{
    /// <summary>"Windows", "Docker" or "Linux" / "macOS".</summary>
    public string Environment { get; set; } = string.Empty;

    public bool IsDocker { get; set; }

    public string? EnvironmentHint { get; set; }

    public List<StoragePathEntry> Paths { get; set; } = [];

    public static StoragePathsResponse Create(IServerApplicationPaths paths)
    {
        var docker = IsDockerHost();
        var env = docker ? "Docker"
            : RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "Windows"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macOS"
            : "Linux";

        var result = new StoragePathsResponse
        {
            Environment = env,
            IsDocker = docker,
            EnvironmentHint = docker
                ? "Paths are inside the container. On the host they are below the folder you mounted to /config (or /cache, /metadata), e.g. /config/metadata/People -> <your config volume>/metadata/People."
                : null
        };

        void Add(string key, string label, string? path, string? hint = null)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                result.Paths.Add(new StoragePathEntry(key, label, path, Directory.Exists(path), hint));
            }
        }

        Add("pathPeople", "Cast & crew images (People)", paths.PeoplePath, "One sub-folder per first letter, then one folder per person with folder.jpg / poster.jpg.");
        Add("pathMetadata", "Metadata (main folder)", paths.InternalMetadataPath);
        Add("pathProgramData", "Program data (main folder)", paths.ProgramDataPath);
        Add("pathDatabase", "Database", paths.DataPath);
        Add("pathConfig", "Configuration", paths.ConfigurationDirectoryPath);
        Add("pathPlugins", "Plugins", paths.PluginsPath);
        Add("pathImageCache", "Image cache", paths.ImageCachePath);
        Add("pathLogs", "Logs", paths.LogDirectoryPath);
        return result;
    }

    private static bool IsDockerHost()
    {
        if (string.Equals(System.Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            return File.Exists("/.dockerenv");
        }
        catch (Exception)
        {
            return false;
        }
    }
}
