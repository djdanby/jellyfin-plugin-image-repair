using System.Runtime.InteropServices;
using MediaBrowser.Controller;

namespace Jellyfin.Plugin.ImageRepair.Services;

public sealed record StoragePathEntry(string Label, string Path, bool Exists, string? Hint);

public sealed class StoragePathsResponse
{
    /// <summary>"Windows", "Docker" or "Linux" / "macOS".</summary>
    public string Environment { get; set; } = string.Empty;

    public string? EnvironmentHint { get; set; }

    public List<StoragePathEntry> Paths { get; set; } = [];

    public static StoragePathsResponse Create(IServerApplicationPaths paths)
    {
        var docker = IsDocker();
        var env = docker ? "Docker"
            : RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "Windows"
            : RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "macOS"
            : "Linux";

        var result = new StoragePathsResponse
        {
            Environment = env,
            EnvironmentHint = docker
                ? "Paths are inside the container. On the host they are below the folder you mounted to /config (or /cache, /metadata), e.g. /config/metadata/People -> <your config volume>/metadata/People."
                : null
        };

        void Add(string label, string? path, string? hint = null)
        {
            if (!string.IsNullOrWhiteSpace(path))
            {
                result.Paths.Add(new StoragePathEntry(label, path, Directory.Exists(path), hint));
            }
        }

        Add("Cast & crew images (People)", paths.PeoplePath, "One sub-folder per first letter, then one folder per person with folder.jpg / poster.jpg.");
        Add("Metadata (main folder)", paths.InternalMetadataPath);
        Add("Program data (main folder)", paths.ProgramDataPath);
        Add("Database", paths.DataPath);
        Add("Configuration", paths.ConfigurationDirectoryPath);
        Add("Plugins", paths.PluginsPath);
        Add("Image cache", paths.ImageCachePath);
        Add("Logs", paths.LogDirectoryPath);
        return result;
    }

    private static bool IsDocker()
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
