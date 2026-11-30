using Jellyfin.Plugin.ImageRepair.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.ImageRepair;

/// <summary>
/// Image Repair: checks cast &amp; crew images and re-downloads missing or broken ones.
/// </summary>
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public const string PluginName = "Image Repair";

    public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
        RemovedOldVersions = Services.OldVersionCleanup.Run(Id);
    }

    /// <summary>Folders of older versions removed at startup (logged by the service).</summary>
    public static IReadOnlyList<string> RemovedOldVersions { get; private set; } = [];

    public static Plugin? Instance { get; private set; }

    public override string Name => PluginName;

    public override Guid Id => Guid.Parse("6f1d2c7a-3b8e-4f5a-9c21-7e4b0d9a1f63");

    public override string Description =>
        "Scans all cast & crew members for missing or broken images (grey tiles) and re-downloads them automatically.";

    public IEnumerable<PluginPageInfo> GetPages()
    {
        return
        [
            new PluginPageInfo
            {
                Name = PluginName,
                DisplayName = PluginName,
                EnableInMainMenu = true, // own entry in the dashboard sidebar (under "Plugins")
                MenuIcon = "healing",
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html"
            }
        ];
    }
}
