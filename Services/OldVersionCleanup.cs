using System.Text.Json;
using System.Text.Json.Nodes;

namespace Jellyfin.Plugin.ImageRepair.Services;

/// <summary>
/// Removes older installed versions of this plugin from the plugins folder.
/// Jellyfin keeps every version installed from the catalog as a separate folder
/// ("Image Repair_1.5.1.0", "Image Repair_1.8.0.0", ...). The catalog page then
/// shows one of the old, disabled entries as the installed version and the
/// install button seems to jump between versions.
/// </summary>
internal static class OldVersionCleanup
{
    public static IReadOnlyList<string> Run(Guid pluginId)
    {
        var removed = new List<string>();
        try
        {
            var ownDir = Path.GetDirectoryName(typeof(OldVersionCleanup).Assembly.Location);
            var ownVersion = typeof(OldVersionCleanup).Assembly.GetName().Version;
            var pluginsDir = ownDir is null ? null : Path.GetDirectoryName(ownDir);
            if (ownDir is null || ownVersion is null || pluginsDir is null || !Directory.Exists(pluginsDir))
            {
                return removed;
            }

            foreach (var dir in Directory.EnumerateDirectories(pluginsDir))
            {
                if (string.Equals(Path.GetFullPath(dir), Path.GetFullPath(ownDir), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var metaPath = Path.Combine(dir, "meta.json");
                if (!File.Exists(metaPath))
                {
                    continue;
                }

                JsonObject? meta;
                try
                {
                    meta = JsonNode.Parse(File.ReadAllText(metaPath)) as JsonObject;
                }
                catch (JsonException)
                {
                    continue;
                }

                if (meta is null
                    || !Guid.TryParse(meta["guid"]?.GetValue<string>(), out var guid)
                    || guid != pluginId
                    || !Version.TryParse(meta["version"]?.GetValue<string>(), out var version)
                    || version >= ownVersion)
                {
                    continue; // other plugin, or same/newer version (e.g. an update waiting for restart)
                }

                try
                {
                    Directory.Delete(dir, true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Files in use: let Jellyfin delete the folder at the next start.
                    try
                    {
                        meta["status"] = "Deleted";
                        File.WriteAllText(metaPath, meta.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                    }
                    catch (Exception ex2) when (ex2 is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }
                }

                removed.Add(Path.GetFileName(dir));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cleanup is best effort only.
        }

        return removed;
    }
}
