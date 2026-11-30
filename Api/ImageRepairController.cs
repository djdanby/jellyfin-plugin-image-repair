using Jellyfin.Plugin.ImageRepair.ScheduledTasks;
using Jellyfin.Plugin.ImageRepair.Services;
using MediaBrowser.Controller;
using MediaBrowser.Model.Tasks;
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
    private readonly PersonImageService _service;
    private readonly ITaskManager _taskManager;
    private readonly IServerApplicationPaths _appPaths;

    public ImageRepairController(PersonImageService service, ITaskManager taskManager, IServerApplicationPaths appPaths)
    {
        _service = service;
        _taskManager = taskManager;
        _appPaths = appPaths;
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
