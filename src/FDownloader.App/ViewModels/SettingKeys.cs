namespace FDownloader.App.ViewModels;

/// <summary>
/// Veritabanında saklanan kullanıcı ayarlarının anahtarları.
/// </summary>
internal static class SettingKeys
{
    public const string ProgressBarStyle = "Ui.ProgressBarStyle";
    public const string ThemeMode = "Ui.ThemeMode";
    public const string CompletionSound = "Ui.CompletionSound";
    public const string AutoExtractArchives = "Archive.AutoExtract";
    public const string ExtractArchivesToSubfolder = "Archive.ExtractToSubfolder";
    public const string DeleteArchiveAfterExtract = "Archive.DeleteAfterExtract";
    public const string ShowSuggestions = "Ui.ShowSuggestions";
    public const string StartWithWindows = "System.StartWithWindows";
    public const string StartMinimizedToTray = "System.StartMinimizedToTray";
    public const string MinimizeToTrayOnClose = "System.MinimizeToTrayOnClose";
    public const string ShowTrayIcon = "System.ShowTrayIcon";
    public const string PreventSleepWhileDownloading = "System.PreventSleepWhileDownloading";
    public const string WarnOnExitWithActiveDownloads = "System.WarnOnExitWithActiveDownloads";
    public const string DefaultSaveDirectory = "Download.DefaultSaveDirectory";
    public const string FirstRunCompleted = "App.FirstRunCompleted";
    public const string Language = "Ui.Language";
    public const string GlobalDownloadLimitKiB = "Network.GlobalDownloadLimitKiB";
    public const string GlobalUploadLimitKiB = "Network.GlobalUploadLimitKiB";
    public const string AltDownloadLimitKiB = "Network.AltDownloadLimitKiB";
    public const string AltUploadLimitKiB = "Network.AltUploadLimitKiB";
    public const string IsAltRateLimitActive = "Network.IsAltRateLimitActive";
    public const string TurboMp3Mode = "Media.TurboMp3Mode";
    public const string ArchiveSavedPasswords = "Archive.SavedPasswords";
}
