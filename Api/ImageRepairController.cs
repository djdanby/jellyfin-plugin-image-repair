using Jellyfin.Plugin.ImageRepair.ScheduledTasks;
using Jellyfin.Plugin.ImageRepair.Services;
using Jellyfin.Server.Implementations.SystemBackupService;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.SystemBackupService;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.ImageRepair.Api;

/// <summary>
/// Admin-only endpoints used by the plugin settings page.
/// </summary>
[ApiController]
[Authorize(Policy = "RequiresElevation")]
[Route("ImageRepair")]
[Produces("application/json")]
public class ImageRepairController : ControllerBase
{
    private static readonly SemaphoreSlim BackupLock = new(1, 1);

    private readonly PersonImageService _service;
    private readonly ITaskManager _taskManager;
    private readonly IServerApplicationPaths _appPaths;
    private readonly ILogger<ImageRepairController> _logger;

    private readonly IServerConfigurationManager _serverConfig;

    public ImageRepairController(
        PersonImageService service,
        ITaskManager taskManager,
        IServerApplicationPaths appPaths,
        IServerConfigurationManager serverConfig,
        ILogger<ImageRepairController> logger)
    {
        _service = service;
        _taskManager = taskManager;
        _appPaths = appPaths;
        _serverConfig = serverConfig;
        _logger = logger;
    }

    /// <summary>Display language of the server (Dashboard -> General -> Preferred display language).</summary>
    [HttpGet("ServerLanguage")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<object> ServerLanguage()
    {
        return new { Language = _serverConfig.Configuration.UICulture ?? "en" };
    }

    /// <summary>Lists Jellyfin system backups, newest first.</summary>
    [HttpGet("Backups")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<BackupInfo>>> Backups()
    {
        var backupService = BackupService();
        if (backupService is null)
        {
            return StatusCode(StatusCodes.Status501NotImplemented, "backupUnavailable");
        }

        var manifests = await backupService.EnumerateBackups().ConfigureAwait(false);
        return manifests
            .Select(ToInfo)
            .OrderByDescending(b => b.DateCreated)
            .ToList();
    }

    /// <summary>
    /// Creates a backup with Jellyfin's own backup service (same as Dashboard -> Backups),
    /// so it can be restored there. Database always, images/metadata optional.
    /// </summary>
    [HttpPost("Backup")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BackupInfo>> CreateBackup([FromQuery] bool metadata = false)
    {
        if (_service.IsRunning)
        {
            return Conflict("busy");
        }

        var backupService = BackupService();
        if (backupService is null)
        {
            return StatusCode(StatusCodes.Status501NotImplemented, "backupUnavailable");
        }

        if (!await BackupLock.WaitAsync(0).ConfigureAwait(false))
        {
            return Conflict("backupRunning");
        }

        try
        {
            _logger.LogInformation("Image Repair: creating Jellyfin backup (database{Meta})", metadata ? " + metadata" : string.Empty);
            var manifest = await backupService.CreateBackupAsync(new BackupOptionsDto
            {
                Database = true,
                Metadata = metadata,
                Trickplay = false,
                Subtitles = false
            }).ConfigureAwait(false);

            var info = ToInfo(manifest);
            _logger.LogInformation("Image Repair: backup created at {Path}", info.Path);
            return info;
        }
        finally
        {
            BackupLock.Release();
        }
    }

    /// <summary>Resolved on demand so the other endpoints keep working if a server build has no backup service.</summary>
    private IBackupService? BackupService() => HttpContext.RequestServices.GetService<IBackupService>();

    private static BackupInfo ToInfo(BackupManifestDto m)
    {
        long size = 0;
        try
        {
            if (!string.IsNullOrEmpty(m.Path) && System.IO.File.Exists(m.Path))
            {
                size = new FileInfo(m.Path).Length;
            }
        }
        catch (IOException)
        {
            // size stays 0
        }

        return new BackupInfo
        {
            Path = m.Path ?? string.Empty,
            FileName = System.IO.Path.GetFileName(m.Path ?? string.Empty),
            DateCreated = m.DateCreated,
            SizeBytes = size,
            Database = m.Options?.Database ?? false,
            Metadata = m.Options?.Metadata ?? false
        };
    }

    /// <summary>Where Jellyfin stores cast &amp; crew images and its other data (Windows / Docker aware).</summary>
    [HttpGet("Paths")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<StoragePathsResponse> Paths() => StoragePathsResponse.Create(_appPaths);

    /// <summary>Live status of the current / last run plus all-time counters.</summary>
    [HttpGet("Status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<StatusResponse> Status() => _service.GetStatus();

    /// <summary>Starts a scan only (nothing is changed) in the background.</summary>
    [HttpPost("Scan")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult Scan([FromQuery] Guid? itemId)
        => _service.StartInBackground(false, itemId) ? Accepted() : Conflict("Already running.");

    /// <summary>Starts scan + repair of the whole library as scheduled task.</summary>
    [HttpPost("RepairAll")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult RepairAll()
    {
        if (_service.IsRunning)
        {
            return Conflict("Already running.");
        }

        _taskManager.QueueIfNotRunning<RepairPeopleImagesTask>();
        return Accepted();
    }

    /// <summary>Restores the cast of titles without cast, then repairs all images (scheduled task).</summary>
    [HttpPost("RestoreCast")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult RestoreCast()
    {
        if (_service.IsRunning)
        {
            return Conflict("Already running.");
        }

        _taskManager.QueueIfNotRunning<RestoreCastTask>();
        return Accepted();
    }

    /// <summary>Scan + repair of the cast of a single movie / series in the background.</summary>
    [HttpPost("Item/{itemId}")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public ActionResult RepairItem([FromRoute] Guid itemId)
        // A title without any cast first gets its cast restored, otherwise there is nothing to repair.
        => _service.StartInBackground(true, itemId, restoreCast: true) ? Accepted() : Conflict("Already running.");

    /// <summary>Stops the running scan / repair.</summary>
    [HttpPost("Cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public ActionResult Cancel()
    {
        _service.Cancel();
        return NoContent();
    }
}
