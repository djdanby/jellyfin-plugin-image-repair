using Jellyfin.Plugin.ImageRepair.Services;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.ImageRepair.ScheduledTasks;

/// <summary>
/// Dashboard -> Scheduled Tasks -> "Restore missing cast &amp; images" (manual only, name follows the server language).
/// Re-fetches the cast of all movies / series that have none, then repairs all cast images.
/// </summary>
public sealed class RestoreCastTask : IScheduledTask
{
    private readonly PersonImageService _service;
    private readonly IServerConfigurationManager _config;

    public RestoreCastTask(PersonImageService service, IServerConfigurationManager config)
    {
        _service = service;
        _config = config;
    }

    public string Name => TaskTexts.For(_config).RestoreName;

    public string Key => "ImageRepairRestoreCast";

    public string Description => TaskTexts.For(_config).RestoreDesc;

    public string Category => Plugin.PluginName;

    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
        => _service.RunAsync(true, null, progress, cancellationToken, restoreCast: true);

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];
}
