using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.ImageRepair.Services;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum PersonImageProblem
{
    /// <summary>Image is registered in the database but the file is gone (grey tile).</summary>
    FileMissing,

    /// <summary>File exists but is empty, too small or not a valid image (grey tile).</summary>
    FileCorrupt,

    /// <summary>Only a remote URL is stored, never downloaded locally (often grey tile).</summary>
    RemoteNotDownloaded,

    /// <summary>No image registered at all (blue tile with silhouette).</summary>
    NoImage
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RunState
{
    Idle,
    RestoringCast,
    Scanning,
    Repairing,
    Finished,
    Cancelled,
    Failed
}

/// <param name="LastSearchedUtc">For <see cref="PersonImageProblem.NoImage"/>: when the online databases were last searched without result (null = not searched yet).</param>
/// <param name="NextSearchUtc">When the next automatic search for this person is due.</param>
/// <summary>A person whose image was repaired; <paramref name="Before"/> is the problem it had.</summary>
public sealed record FixedPerson(Guid PersonId, string Name, PersonImageProblem Before);

public sealed record PersonImageIssue(
    Guid PersonId,
    string Name,
    PersonImageProblem Problem,
    string? ImagePath,
    DateTime? LastSearchedUtc = null,
    DateTime? NextSearchUtc = null);

/// <summary>
/// Live status of the current (or last) run. Polled by the settings page.
/// </summary>
public sealed class RunStatus
{
    public RunState State { get; set; } = RunState.Idle;

    public bool IsRunning => State is RunState.Scanning or RunState.Repairing or RunState.RestoringCast;

    public bool RepairMode { get; set; }

    public bool CastRestoreMode { get; set; }

    // Cast restore
    public int TitlesWithoutCast { get; set; }

    public int CastRestoreTotal { get; set; }

    public int CastRestoreDone { get; set; }

    public int CastRestored { get; set; }

    public int CastNotFound { get; set; }

    public string? Scope { get; set; }

    public DateTime? StartedUtc { get; set; }

    public DateTime? FinishedUtc { get; set; }

    public double ProgressPercent { get; set; }

    public string? CurrentItem { get; set; }

    public string? Message { get; set; }

    /// <summary>Translation key for <see cref="Message"/>, used by the settings page.</summary>
    public string? MessageKey { get; set; }

    /// <summary>Optional value inserted into the translated message (e.g. an error text).</summary>
    public string? MessageArg { get; set; }

    // Scan
    public int PeopleTotal { get; set; }

    public int PeopleScanned { get; set; }

    public int TitlesTotal { get; set; }

    public int TitlesScanned { get; set; }

    public int TitlesWithBrokenImages { get; set; }

    public int TitlesWithMissingImages { get; set; }

    public int FileMissing { get; set; }

    public int FileCorrupt { get; set; }

    public int RemoteNotDownloaded { get; set; }

    public int NoImage { get; set; }

    public int BrokenImages => FileMissing + FileCorrupt + RemoteNotDownloaded;

    // Repair
    public int RepairTotal { get; set; }

    public int RepairDone { get; set; }

    public int Fixed { get; set; }

    public int StillBroken { get; set; }

    public int Errors { get; set; }

    public int SkippedByRetryDelay { get; set; }

    /// <summary>Max. people per run that applied to this run (0 = unlimited).</summary>
    public int RepairLimit { get; set; }

    /// <summary>People that were not repaired because of the per-run limit; they follow in the next run.</summary>
    public int RepairRemaining { get; set; }
}

public sealed class StatusResponse
{
    public RunStatus Current { get; set; } = new();

    public int AllTimeRuns { get; set; }

    public int AllTimeFixed { get; set; }

    public DateTime? LastFinishedUtc { get; set; }

    public List<PersonImageIssue> OpenIssues { get; set; } = [];

    public int OpenIssuesTotal { get; set; }

    /// <summary>People repaired in the most recent run that repaired anything.</summary>
    public List<FixedPerson> LastFixed { get; set; } = [];

    public int LastFixedTotal { get; set; }

    /// <summary>Start of the run the <see cref="LastFixed"/> list belongs to.</summary>
    public DateTime? LastFixedUtc { get; set; }
}
