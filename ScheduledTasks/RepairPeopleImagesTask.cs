using Jellyfin.Plugin.ImageRepair.Services;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.ImageRepair.ScheduledTasks;

/// <summary>
/// Dashboard -> Scheduled Tasks -> "Repair cast &amp; crew images".
/// </summary>
public sealed class RepairPeopleImagesTask : IScheduledTask
{
    private readonly PersonImageService _service;

    public RepairPeopleImagesTask(PersonImageService service)
    {
        _service = service;
    }

    public string Name => "Repair cast & crew images";

    public string Key => "ImageRepairPeopleImages";

    public string Description => "Finds actors and crew members with missing or broken images and re-downloads them.";

    public string Category => Plugin.PluginName;

    public Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
        => _service.RunAsync(true, null, progress, cancellationToken);

    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return
        [
            new TaskTriggerInfo
            {
                Type = TaskTriggerInfoType.DailyTrigger,
                TimeOfDayTicks = TimeSpan.FromHours(4).Ticks
            }
        ];
    }
}
