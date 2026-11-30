using Jellyfin.Plugin.ImageRepair.Services;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.ImageRepair.ScheduledTasks;

/// <summary>
/// Dashboard -> Scheduled Tasks -> "Restore missing cast &amp; images" (manual only).
/// Re-fetches the cast of all movies / series that have none, then repairs all cast images.
/// </summary>
public sealed class RestoreCastTask : IScheduledTask
{
    private readonly PersonImageService _service;

    public RestoreCastTask(PersonImageService service)
    {
        _service = service;
    }

    public string Name => "Restore missing cast & images";

    public string Key => "ImageRepairRestoreCast";

    public string Description => "Re-downloads the cast of movies and series that have none, then repairs all cast & crew images.";

    public string Category => Plugin.PluginName;

    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
        => _service.RunAsync(true, null, progress, cancellationToken, restoreCast: true);

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => [];
}
