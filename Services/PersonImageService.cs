using System.Text.Json;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.ImageRepair.Configuration;
using MediaBrowser.Controller.Dto;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.ImageRepair.Services;

/// <summary>
/// Finds people (actors, directors, ...) whose primary image is missing or broken and repairs them.
/// Keeps a live <see cref="RunStatus"/> for the settings page.
/// </summary>
public sealed class PersonImageService
{
    private const int MaxIssuesKept = 1000;

    private readonly ILibraryManager _libraryManager;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<PersonImageService> _logger;
    private readonly SemaphoreSlim _runLock = new(1, 1);
    private readonly object _sync = new();

    private RunStatus _status = new();
    private List<PersonImageIssue> _openIssues = [];
    private int _openIssuesTotal;
    private CancellationTokenSource? _runCts;
    private PersistedStats _stats;

    public PersonImageService(ILibraryManager libraryManager, IFileSystem fileSystem, ILogger<PersonImageService> logger)
    {
        _libraryManager = libraryManager;
        _fileSystem = fileSystem;
        _logger = logger;
        if (Plugin.RemovedOldVersions.Count > 0)
        {
            _logger.LogInformation("Image Repair: removed older plugin versions: {Folders}", string.Join(", ", Plugin.RemovedOldVersions));
        }
        _stats = PersistedStats.Load();
        if (_stats.LastRun is not null)
        {
            // A run interrupted by a server restart must not look like it is still running.
            if (_stats.LastRun.IsRunning)
            {
                _stats.LastRun.State = RunState.Cancelled;
                _stats.LastRun.Message = "Interrupted by server restart."; _stats.LastRun.MessageKey = "msgInterrupted";
            }

            _status = _stats.LastRun;
        }
    }

    private static PluginConfiguration Config => Plugin.Instance?.Configuration ?? new PluginConfiguration();

    public bool IsRunning => _status.IsRunning;

    public StatusResponse GetStatus()
    {
        lock (_sync)
        {
            return new StatusResponse
            {
                Current = _status,
                AllTimeRuns = _stats.TotalRuns,
                AllTimeFixed = _stats.TotalFixed,
                LastFinishedUtc = _stats.LastRun?.FinishedUtc,
                OpenIssues = _openIssues.Take(MaxIssuesKept).ToList(),
                OpenIssuesTotal = _openIssuesTotal,
                LastFixed = _stats.LastFixed.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Take(MaxIssuesKept).ToList(),
                LastFixedTotal = _stats.LastFixed.Count,
                LastFixedUtc = _stats.LastFixedUtc
            };
        }
    }

    /// <summary>Cancels the running scan/repair, if any.</summary>
    public bool Cancel()
    {
        var cts = _runCts;
        if (cts is null || !_status.IsRunning)
        {
            return false;
        }

        cts.Cancel();
        return true;
    }

    /// <summary>
    /// Starts a scan (optionally with repair) in the background. Returns false if a run is already active.
    /// </summary>
    public bool StartInBackground(bool repair, Guid? itemId, bool restoreCast = false)
    {
        if (_status.IsRunning)
        {
            return false;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await RunAsync(repair, itemId, null, CancellationToken.None, restoreCast).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Image Repair: background run ended with exception");
            }
        });
        return true;
    }

    /// <summary>
    /// Scans all people (or only the cast of one title) and, if <paramref name="repair"/> is set, repairs them.
    /// </summary>
    public async Task<RunStatus> RunAsync(bool repair, Guid? itemId, IProgress<double>? progress, CancellationToken cancellationToken, bool restoreCast = false)
    {
        if (!await _runLock.WaitAsync(0, CancellationToken.None).ConfigureAwait(false))
        {
            return new RunStatus { State = RunState.Failed, Message = "Another scan or repair is already running." };
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _runCts = cts;
        var ct = cts.Token;

        var status = new RunStatus
        {
            State = restoreCast ? RunState.RestoringCast : RunState.Scanning,
            RepairMode = repair,
            CastRestoreMode = restoreCast,
            StartedUtc = DateTime.UtcNow,
            Scope = itemId.HasValue ? "Single title" : "Whole library",
            Message = "Loading people...", MessageKey = "msgLoading"
        };
        lock (_sync)
        {
            _status = status;
        }

        void Report(double pct)
        {
            status.ProgressPercent = Math.Round(Math.Clamp(pct, 0, 100), 1);
            progress?.Report(status.ProgressPercent);
        }

        try
        {
            // Progress split: [restore cast] -> scan -> [repair]
            var restoreShare = restoreCast ? 50.0 : 0.0;
            if (restoreCast)
            {
                status.Message = "Restoring missing cast..."; status.MessageKey = "msgRestoringCast";
                await RestoreCastCoreAsync(itemId, status, p => Report(p * restoreShare / 100.0), ct).ConfigureAwait(false);
                status.State = RunState.Scanning;
            }

            var scanEnd = repair ? restoreShare + ((100 - restoreShare) * 0.3) : 100.0;
            var scanStart = restoreShare;
            var issues = ScanCore(itemId, status, p => Report(scanStart + (p * (scanEnd - scanStart) / 100.0)), ct);
            var scanShare = scanEnd;

            lock (_sync)
            {
                _openIssuesTotal = issues.Count;
                _openIssues = SortIssues(issues).Take(MaxIssuesKept).ToList();
            }

            if (repair)
            {
                status.State = RunState.Repairing;
                await RepairCoreAsync(issues, itemId.HasValue, status, p => Report(scanShare + (p * (100 - scanShare) / 100.0)), ct).ConfigureAwait(false);
            }

            status.State = RunState.Finished;
            status.CurrentItem = null;
            status.MessageKey = "msgFinished";
            status.Message = (restoreCast ? $"Cast restored for {status.CastRestored} of {status.CastRestoreTotal} titles. " : string.Empty)
                + (repair
                    ? $"Done: {status.Fixed} of {status.RepairTotal} images repaired."
                    : $"Scan done: {status.BrokenImages} broken, {status.NoImage} without image.");
            Report(100);
        }
        catch (OperationCanceledException)
        {
            status.State = RunState.Cancelled;
            status.Message = "Cancelled."; status.MessageKey = "msgCancelled";
            throw;
        }
        catch (Exception ex)
        {
            status.State = RunState.Failed;
            status.Message = "Error: " + ex.Message; status.MessageKey = "msgError"; status.MessageArg = ex.Message;
            _logger.LogError(ex, "Image Repair run failed");
            throw;
        }
        finally
        {
            status.FinishedUtc = DateTime.UtcNow;
            status.CurrentItem = null;
            lock (_sync)
            {
                _stats.TotalRuns++;
                _stats.TotalFixed += status.Fixed;
                _stats.LastRun = status;
                _stats.Save();
            }

            _runCts = null;
            _runLock.Release();
        }

        return status;
    }

    private List<PersonImageIssue> ScanCore(Guid? itemId, RunStatus status, Action<double> report, CancellationToken ct)
    {
        var minSize = Config.MinValidFileSizeBytes;
        var retryDays = Math.Max(0, Config.RetryWithoutImageAfterDays);
        var retryState = RetryState.Load();

        // 1) Titles in scope (movies + series, or the single item).
        List<BaseItem> titles;
        if (itemId.HasValue)
        {
            var item = _libraryManager.GetItemById(itemId.Value)
                       ?? throw new ArgumentException("Item not found: " + itemId.Value);
            titles = [item];
        }
        else
        {
            titles = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
                Recursive = true,
                IsVirtualItem = false,
                DtoOptions = new DtoOptions(false)
            }).ToList();
        }

        status.TitlesTotal = titles.Count;

        // 2) People in scope.
        List<Person> people;
        if (itemId.HasValue)
        {
            people = _libraryManager.GetPeople(titles[0])
                .Select(p => _libraryManager.GetPerson(p.Name))
                .OfType<Person>()
                .DistinctBy(p => p.Id)
                .ToList();
        }
        else
        {
            people = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.Person],
                DtoOptions = new DtoOptions(true)
            }).OfType<Person>().ToList();
        }

        status.PeopleTotal = people.Count;
        status.Message = "Checking images..."; status.MessageKey = "msgCheckingImages";

        // 3) Check every person image once (0-60 %).
        var problemByName = new Dictionary<string, PersonImageProblem?>(StringComparer.OrdinalIgnoreCase);
        var issues = new List<PersonImageIssue>();
        for (var i = 0; i < people.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var person = people[i];
            status.CurrentItem = person.Name;

            var problem = Check(person, minSize, out var path);
            problemByName.TryAdd(person.Name ?? string.Empty, problem);

            if (problem is not null)
            {
                switch (problem.Value)
                {
                    case PersonImageProblem.FileMissing: status.FileMissing++; break;
                    case PersonImageProblem.FileCorrupt: status.FileCorrupt++; break;
                    case PersonImageProblem.RemoteNotDownloaded: status.RemoteNotDownloaded++; break;
                    case PersonImageProblem.NoImage: status.NoImage++; break;
                }

                DateTime? lastSearched = null, nextSearch = null;
                if (problem.Value == PersonImageProblem.NoImage && retryState.TryGet(person.Id, out var tried))
                {
                    lastSearched = tried;
                    nextSearch = tried.AddDays(retryDays);
                }

                issues.Add(new PersonImageIssue(person.Id, person.Name ?? "?", problem.Value, path, lastSearched, nextSearch));
            }

            status.PeopleScanned = i + 1;
            if (i % 25 == 0)
            {
                report(60.0 * (i + 1) / Math.Max(1, people.Count));
            }
        }

        // 4) Which titles are affected (60-100 %).
        status.Message = "Checking titles..."; status.MessageKey = "msgCheckingTitles";
        for (var i = 0; i < titles.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var title = titles[i];
            status.CurrentItem = title.Name;

            bool broken = false, missing = false;
            var cast = _libraryManager.GetPeople(title);
            if (cast.Count == 0)
            {
                status.TitlesWithoutCast++;
            }

            foreach (var p in cast)
            {
                if (p.Name is null || !problemByName.TryGetValue(p.Name, out var pr) || pr is null)
                {
                    continue;
                }

                if (pr == PersonImageProblem.NoImage)
                {
                    missing = true;
                }
                else
                {
                    broken = true;
                }
            }

            if (broken)
            {
                status.TitlesWithBrokenImages++;
            }

            if (missing)
            {
                status.TitlesWithMissingImages++;
            }

            status.TitlesScanned = i + 1;
            if (i % 10 == 0)
            {
                report(60 + (40.0 * (i + 1) / Math.Max(1, titles.Count)));
            }
        }

        report(100);
        _logger.LogInformation(
            "Image Repair scan: {People} people, {Titles} titles, {Broken} broken images, {None} without image.",
            status.PeopleScanned, status.TitlesScanned, status.BrokenImages, status.NoImage);
        return issues;
    }

    /// <summary>
    /// Movies / series that have no cast at all get a metadata refresh from the providers,
    /// which re-creates the cast list (existing metadata and images are kept).
    /// </summary>
    private async Task RestoreCastCoreAsync(Guid? itemId, RunStatus status, Action<double> report, CancellationToken ct)
    {
        var config = Config;
        List<BaseItem> titles;
        if (itemId.HasValue)
        {
            var item = _libraryManager.GetItemById(itemId.Value)
                       ?? throw new ArgumentException("Item not found: " + itemId.Value);
            titles = [item];
        }
        else
        {
            titles = _libraryManager.GetItemList(new InternalItemsQuery
            {
                IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Series],
                Recursive = true,
                IsVirtualItem = false,
                DtoOptions = new DtoOptions(false)
            }).ToList();
        }

        status.Message = "Looking for titles without cast..."; status.MessageKey = "msgFindingNoCast";
        var withoutCast = new List<BaseItem>();
        foreach (var t in titles)
        {
            ct.ThrowIfCancellationRequested();
            if (_libraryManager.GetPeople(t).Count == 0)
            {
                withoutCast.Add(t);
            }
        }

        status.CastRestoreTotal = withoutCast.Count;
        status.Message = "Restoring missing cast from metadata providers..."; status.MessageKey = "msgRestoringCast";
        _logger.LogInformation("Image Repair: {Count} of {Total} titles have no cast, refreshing metadata", withoutCast.Count, titles.Count);

        for (var i = 0; i < withoutCast.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var title = withoutCast[i];
            status.CurrentItem = title.Name;

            try
            {
                var options = new MetadataRefreshOptions(new DirectoryService(_fileSystem))
                {
                    MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                    ImageRefreshMode = MetadataRefreshMode.Default,
                    ReplaceAllMetadata = false,
                    ReplaceAllImages = false,
                    ForceSave = true
                };

                await title.RefreshMetadata(options, ct).ConfigureAwait(false);

                if (_libraryManager.GetPeople(title).Count > 0)
                {
                    status.CastRestored++;
                }
                else
                {
                    status.CastNotFound++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                status.Errors++;
                _logger.LogWarning(ex, "Image Repair: could not restore cast for {Name}", title.Name);
            }

            status.CastRestoreDone = i + 1;
            report(100.0 * (i + 1) / withoutCast.Count);

            if (config.DelayBetweenPeopleMs > 0 && i < withoutCast.Count - 1)
            {
                await Task.Delay(config.DelayBetweenPeopleMs, ct).ConfigureAwait(false);
            }
        }

        report(100);
        _logger.LogInformation(
            "Image Repair: cast restored for {Restored} of {Total} titles ({NotFound} without cast at the provider).",
            status.CastRestored, status.CastRestoreTotal, status.CastNotFound);
    }

    private async Task RepairCoreAsync(List<PersonImageIssue> issues, bool singleItem, RunStatus status, Action<double> report, CancellationToken ct)
    {
        var config = Config;
        var retryState = RetryState.Load();
        var retryCutoff = DateTime.UtcNow.AddDays(-Math.Max(0, config.RetryWithoutImageAfterDays));

        var candidates = new List<PersonImageIssue>();
        foreach (var i in SortIssues(issues))
        {
            if (i.Problem == PersonImageProblem.NoImage)
            {
                if (!config.IncludePeopleWithoutImage)
                {
                    continue;
                }

                // A single title (manual repair) ignores the retry back-off.
                if (!singleItem && retryState.TryGet(i.PersonId, out var last) && last >= retryCutoff)
                {
                    status.SkippedByRetryDelay++;
                    continue;
                }
            }

            candidates.Add(i);
        }

        status.RepairLimit = singleItem ? 0 : Math.Max(0, config.MaxPeoplePerRun);
        if (config.MaxPeoplePerRun > 0 && !singleItem && candidates.Count > config.MaxPeoplePerRun)
        {
            // The rest is handled by the next run - the settings page tells the user so.
            status.RepairRemaining = candidates.Count - config.MaxPeoplePerRun;
            candidates = candidates.Take(config.MaxPeoplePerRun).ToList();
        }

        status.RepairTotal = candidates.Count;
        status.Message = "Downloading images..."; status.MessageKey = "msgDownloading";
        var fixedIds = new HashSet<Guid>();

        for (var n = 0; n < candidates.Count; n++)
        {
            ct.ThrowIfCancellationRequested();
            var issue = candidates[n];
            status.CurrentItem = issue.Name;

            try
            {
                if (_libraryManager.GetItemById(issue.PersonId) is Person person)
                {
                    if (await RepairPersonAsync(person, issue, config, ct).ConfigureAwait(false))
                    {
                        status.Fixed++;
                        fixedIds.Add(person.Id);
                        retryState.Remove(person.Id);
                        RecordFixed(new FixedPerson(person.Id, person.Name ?? issue.Name, issue.Problem), status.StartedUtc ?? DateTime.UtcNow);
                    }
                    else
                    {
                        status.StillBroken++;
                        if (issue.Problem == PersonImageProblem.NoImage)
                        {
                            var now = DateTime.UtcNow;
                            retryState.Set(person.Id, now);
                            MarkSearched(person.Id, now, now.AddDays(Math.Max(0, config.RetryWithoutImageAfterDays)));
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                retryState.Save();
                throw;
            }
            catch (Exception ex)
            {
                status.Errors++;
                _logger.LogWarning(ex, "Image Repair: failed to repair image for {Name} ({Id})", issue.Name, issue.PersonId);
            }

            status.RepairDone = n + 1;
            report(100.0 * (n + 1) / candidates.Count);

            if (n % 20 == 0 && fixedIds.Count > 0)
            {
                RemoveFixedIssues(fixedIds);
            }

            if (config.DelayBetweenPeopleMs > 0 && n < candidates.Count - 1)
            {
                await Task.Delay(config.DelayBetweenPeopleMs, ct).ConfigureAwait(false);
            }
        }

        RemoveFixedIssues(fixedIds);
        retryState.Save();

        _logger.LogInformation(
            "Image Repair finished: {Total} attempted, {Fixed} fixed, {Still} still without image, {Errors} errors.",
            status.RepairTotal, status.Fixed, status.StillBroken, status.Errors);
    }

    /// <summary>
    /// Adds a repaired person to the "repaired in the last run" list. The first repair of a new run
    /// replaces the previous run's list, so the list always shows the latest run (live while it runs).
    /// </summary>
    private void RecordFixed(FixedPerson person, DateTime runStartedUtc)
    {
        lock (_sync)
        {
            if (_stats.LastFixedUtc != runStartedUtc)
            {
                _stats.LastFixed = [];
                _stats.LastFixedUtc = runStartedUtc;
            }

            _stats.LastFixed.Add(person);
        }
    }

    /// <summary>Updates the open-issues list so the page shows "searched, nothing found, next try on ...".</summary>
    private void MarkSearched(Guid personId, DateTime searchedUtc, DateTime nextUtc)
    {
        lock (_sync)
        {
            for (var i = 0; i < _openIssues.Count; i++)
            {
                if (_openIssues[i].PersonId == personId)
                {
                    _openIssues[i] = _openIssues[i] with { LastSearchedUtc = searchedUtc, NextSearchUtc = nextUtc };
                }
            }
        }
    }

    private void RemoveFixedIssues(HashSet<Guid> fixedIds)
    {
        lock (_sync)
        {
            var before = _openIssues.Count;
            _openIssues = _openIssues.Where(i => !fixedIds.Contains(i.PersonId)).ToList();
            _openIssuesTotal = Math.Max(0, _openIssuesTotal - (before - _openIssues.Count));
        }
    }

    private async Task<bool> RepairPersonAsync(Person person, PersonImageIssue issue, PluginConfiguration config, CancellationToken cancellationToken)
    {
        var image = person.GetImageInfo(ImageType.Primary, 0);

        // 1) Image only stored as URL: try to download it to the local metadata folder first.
        if (issue.Problem == PersonImageProblem.RemoteNotDownloaded && image is not null)
        {
            try
            {
                await _libraryManager.ConvertImageToLocal(person, image, 0).ConfigureAwait(false);
                if (Check(person, config.MinValidFileSizeBytes, out _) is null)
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Image Repair: remote image for {Name} could not be downloaded, refreshing metadata instead", person.Name);
            }

            image = person.GetImageInfo(ImageType.Primary, 0);
        }

        // 2) Remove the dead database reference (and a corrupt file) so Jellyfin fetches a fresh image.
        if (image is not null && issue.Problem != PersonImageProblem.NoImage)
        {
            if (issue.Problem == PersonImageProblem.FileCorrupt && image.IsLocalFile)
            {
                TryDelete(image.Path);
            }

            person.RemoveImage(image);
            await person.UpdateToRepositoryAsync(ItemUpdateType.ImageUpdate, cancellationToken).ConfigureAwait(false);
        }

        // 3) Full metadata + image refresh from the providers (TMDB etc.).
        var options = new MetadataRefreshOptions(new DirectoryService(_fileSystem))
        {
            MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
            ImageRefreshMode = MetadataRefreshMode.FullRefresh,
            ReplaceAllMetadata = false,
            ReplaceAllImages = true,
            ForceSave = true
        };

        await person.RefreshMetadata(options, cancellationToken).ConfigureAwait(false);

        var refreshed = _libraryManager.GetItemById(person.Id) as Person ?? person;
        return Check(refreshed, config.MinValidFileSizeBytes, out _) is null;
    }

    private static IEnumerable<PersonImageIssue> SortIssues(IEnumerable<PersonImageIssue> issues)
        => issues.OrderBy(i => i.Problem == PersonImageProblem.NoImage ? 1 : 0).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase);

    private static PersonImageProblem? Check(BaseItem person, int minSize, out string? path)
    {
        var image = person.GetImageInfo(ImageType.Primary, 0);
        path = image?.Path;

        if (image is null || string.IsNullOrWhiteSpace(image.Path))
        {
            return PersonImageProblem.NoImage;
        }

        if (!image.IsLocalFile)
        {
            return PersonImageProblem.RemoteNotDownloaded;
        }

        if (!File.Exists(image.Path))
        {
            return PersonImageProblem.FileMissing;
        }

        return IsValidImageFile(image.Path, minSize) ? null : PersonImageProblem.FileCorrupt;
    }

    private static bool IsValidImageFile(string path, int minSize)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.Length < Math.Max(16, minSize))
            {
                return false;
            }

            Span<byte> h = stackalloc byte[12];
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Read(h) < 12)
            {
                return false;
            }

            return (h[0] == 0xFF && h[1] == 0xD8)                                          // JPEG
                   || (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47)       // PNG
                   || (h[0] == 0x52 && h[1] == 0x49 && h[2] == 0x46 && h[3] == 0x46
                       && h[8] == 0x57 && h[9] == 0x45 && h[10] == 0x42 && h[11] == 0x50)  // WEBP
                   || (h[0] == 0x47 && h[1] == 0x49 && h[2] == 0x46)                       // GIF
                   || (h[4] == 0x66 && h[5] == 0x74 && h[6] == 0x79 && h[7] == 0x70);      // AVIF/HEIF
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Image Repair: could not delete corrupt image {Path}", path);
        }
    }

    private static string? DataFile(string name)
    {
        var folder = Plugin.Instance?.DataFolderPath;
        return string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, name);
    }

    private static void WriteJson(string? file, object value)
    {
        if (file is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(value));
        }
        catch (Exception)
        {
            // Non-critical.
        }
    }

    private static T? ReadJson<T>(string? file)
    {
        try
        {
            if (file is not null && File.Exists(file))
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(file));
            }
        }
        catch (Exception)
        {
            // Corrupt state file: start fresh.
        }

        return default;
    }

    /// <summary>All-time counters and the last run, survive server restarts.</summary>
    private sealed class PersistedStats
    {
        public int TotalRuns { get; set; }

        public int TotalFixed { get; set; }

        public RunStatus? LastRun { get; set; }

        /// <summary>People repaired in the most recent run that repaired anything (replaced by the next such run).</summary>
        public List<FixedPerson> LastFixed { get; set; } = [];

        public DateTime? LastFixedUtc { get; set; }

        public static PersistedStats Load() => ReadJson<PersistedStats>(DataFile("stats.json")) ?? new PersistedStats();

        public void Save() => WriteJson(DataFile("stats.json"), this);
    }

    /// <summary>
    /// Remembers when people without any image were last tried, so they are not hammered every run.
    /// </summary>
    private sealed class RetryState
    {
        private readonly Dictionary<Guid, DateTime> _entries;

        private RetryState(Dictionary<Guid, DateTime> entries) => _entries = entries;

        public static RetryState Load() => new(ReadJson<Dictionary<Guid, DateTime>>(DataFile("retry-state.json")) ?? []);

        public bool TryGet(Guid id, out DateTime value) => _entries.TryGetValue(id, out value);

        public void Set(Guid id, DateTime value) => _entries[id] = value;

        public void Remove(Guid id) => _entries.Remove(id);

        public void Save() => WriteJson(DataFile("retry-state.json"), _entries);
    }
}
