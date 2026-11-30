using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.ImageRepair.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Also try to fetch images for people that have no image at all (blue tile).
    /// </summary>
    public bool IncludePeopleWithoutImage { get; set; } = true;

    /// <summary>
    /// People without image whose download already failed are retried only after this many days.
    /// </summary>
    public int RetryWithoutImageAfterDays { get; set; } = 14;

    /// <summary>
    /// Maximum number of people repaired per run (0 = unlimited). Broken images are handled first.
    /// </summary>
    public int MaxPeoplePerRun { get; set; } = 1000;

    /// <summary>
    /// Pause between two people in milliseconds (protects TMDB rate limits).
    /// </summary>
    public int DelayBetweenPeopleMs { get; set; } = 250;

    /// <summary>
    /// Image files smaller than this (bytes) are treated as broken.
    /// </summary>
    public int MinValidFileSizeBytes { get; set; } = 1024;

    /// <summary>
    /// Language of the settings page: empty = automatic (server language), otherwise "en", "de", "fr", ...
    /// </summary>
    public string UiLanguage { get; set; } = string.Empty;
}
