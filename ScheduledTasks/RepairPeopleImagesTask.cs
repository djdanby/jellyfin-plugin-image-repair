using Jellyfin.Plugin.ImageRepair.Services;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.ImageRepair.ScheduledTasks;

/// <summary>
/// Dashboard -> Scheduled Tasks -> "Repair cast &amp; crew images" (name follows the server language).
/// </summary>
public sealed class RepairPeopleImagesTask : IScheduledTask
{
    private readonly PersonImageService _service;
    private readonly IServerConfigurationManager _config;

    public RepairPeopleImagesTask(PersonImageService service, IServerConfigurationManager config)
    {
        _service = service;
        _config = config;
    }

    public string Name => TaskTexts.For(_config).RepairName;

    public string Key => "ImageRepairPeopleImages";

    public string Description => TaskTexts.For(_config).RepairDesc;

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
