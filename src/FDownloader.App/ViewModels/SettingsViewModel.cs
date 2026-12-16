using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.App.Services;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;
using FDownloader.Core.Network;
using FDownloader.Core.Torrent;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Ayarlar penceresi: yükleme, kaydetme, sıfırlama ve içe/dışa aktarma.
/// </summary>
public partial class SettingsViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public SettingsViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    public const int SettingsTabAppearance = 4;
    public const int SettingsTabNotification = 2;
    public const int SettingsTabSpeedAndNetwork = 0;
    public const int SettingsTabStorage = 1;
    public const int SettingsTabTorrent = 3;
    public const int SettingsTabBitTorrent = 3;
    public const int SettingsTabSiteGrabber = 5;
    public const int SettingsTabBrowser = 6;
    public const int SettingsTabBehavior = 7;
    public const int SettingsTabAbout = 8;

    [ObservableProperty] private bool _isSettingsDialogOpen;

    [ObservableProperty] private int _settingsTabIndex = SettingsTabSpeedAndNetwork;
    [ObservableProperty] private string _settingsDefaultSaveDirectory = string.Empty;
    [ObservableProperty] private int _settingsMaxConcurrentDownloads = 4;
    [ObservableProperty] private int _settingsDefaultSegments = 8;
    [ObservableProperty] private bool _enableSuggestions = true;
    [ObservableProperty] private bool _isSuggestionBannerVisible = false;
    [ObservableProperty] private int _torrentListeningPort = 55123;
    [ObservableProperty] private bool _torrentEnableUpnp = true;
    [ObservableProperty] private bool _torrentEnableDht = true;
    [ObservableProperty] private bool _torrentEnablePex = true;
    [ObservableProperty] private bool _torrentEnableLsd = true;
    [ObservableProperty] private int _torrentEncryptionMode = 0; // 0: Tercih Et, 1: Zorunlu Kıl, 2: Devre Dışı
    [ObservableProperty] private int _torrentMaxConnectionsTotal = 200;
    [ObservableProperty] private int _torrentMaxConnectionsPerTorrent = 60;
    [ObservableProperty] private bool _torrentEnableAutoSequential = false;
    [ObservableProperty] private double _torrentSeedRatioLimit = 1.0;
    [ObservableProperty] private bool _torrentStopSeedingWhenRatioReached = false;
    [ObservableProperty] private string? _torrentNetworkInterfaceId;
    [ObservableProperty] private bool _autoExtractArchives = false;
    [ObservableProperty] private bool _extractArchivesToSubfolder = true;
    [ObservableProperty] private bool _deleteArchiveAfterExtract = false;
    [ObservableProperty] private bool _startWithWindows = false;
    [ObservableProperty] private bool _startMinimizedToTray = false;
    [ObservableProperty] private bool _minimizeToTrayOnClose = true;
    [ObservableProperty] private bool _showTrayIcon = true;
    [ObservableProperty] private bool _preventSleepWhileDownloading = true;
    [ObservableProperty] private bool _warnOnExitWithActiveDownloads = true;
    [ObservableProperty] private ObservableCollection<NetworkInterfaceInfo> _networkInterfaces = new();
    [ObservableProperty] private NetworkInterfaceInfo? _selectedNetworkInterface;

    /// <summary>Kayıtlı genel, torrent ve sistem ayarlarını yükler.</summary>
    public void LoadSettings()
    {
        // BitTorrent ayarlarını yükle
        var tSettings = _downloadManager.GetTorrentSettings();
        TorrentListeningPort = tSettings.ListeningPort;
        TorrentEnableUpnp = tSettings.EnableUpnp;
        TorrentEnableDht = tSettings.EnableDht;
        TorrentEnablePex = tSettings.EnablePeX;
        TorrentEnableLsd = tSettings.EnableLsd;
        TorrentEncryptionMode = tSettings.EncryptionMode;
        TorrentMaxConnectionsTotal = tSettings.MaxConnectionsTotal;
        TorrentMaxConnectionsPerTorrent = tSettings.MaxConnectionsPerTorrent;
        TorrentEnableAutoSequential = tSettings.EnableAutoSequentialForVideo;
        TorrentSeedRatioLimit = tSettings.SeedRatioLimit;
        TorrentStopSeedingWhenRatioReached = tSettings.StopSeedingWhenRatioReached;
        TorrentNetworkInterfaceId = tSettings.NetworkInterfaceId;
        LoadNetworkInterfaces(tSettings.NetworkInterfaceId);
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.AutoExtractArchives), out var autoExt))
            AutoExtractArchives = autoExt;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.ExtractArchivesToSubfolder), out var subf))
            ExtractArchivesToSubfolder = subf;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.DeleteArchiveAfterExtract), out var delArch))
            DeleteArchiveAfterExtract = delArch;
        var showSugStr = _downloadManager.GetSetting(SettingKeys.ShowSuggestions);
        if (bool.TryParse(showSugStr, out var showSug))
            EnableSuggestions = showSug;
        else
            EnableSuggestions = true;
        IsSuggestionBannerVisible = EnableSuggestions;
        // Sistem Başlangıcı ve Tepsi Ayarları
        if (OperatingSystem.IsWindows())
        {
            StartWithWindows = Services.WindowsStartupService.IsStartupEnabled();
        }
        else if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.StartWithWindows), out var sww))
        {
            StartWithWindows = sww;
        }
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.StartMinimizedToTray), out var smt))
            StartMinimizedToTray = smt;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.MinimizeToTrayOnClose), out var mtc))
            MinimizeToTrayOnClose = mtc;
        else
            MinimizeToTrayOnClose = true;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.ShowTrayIcon), out var sti))
            ShowTrayIcon = sti;
        else
            ShowTrayIcon = true;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.PreventSleepWhileDownloading), out var pswd))
            PreventSleepWhileDownloading = pswd;
        else
            PreventSleepWhileDownloading = true;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.WarnOnExitWithActiveDownloads), out var woe))
            WarnOnExitWithActiveDownloads = woe;
        else
            WarnOnExitWithActiveDownloads = true;
    }

    private void LoadNetworkInterfaces(string? savedId)
    {
        NetworkInterfaces.Clear();
        var defaultItem = new NetworkInterfaceInfo(
            "",
            "Varsayılan",
            "Tüm Ağ Adaptörleri",
            "🌐 Varsayılan (Tüm Ağ Adaptörleri - Otomatik)",
            null,
            true,
            false);
        NetworkInterfaces.Add(defaultItem);
        var list = NetworkInterfaceHelper.GetAvailableInterfaces();
        foreach (var item in list)
        {
            NetworkInterfaces.Add(item);
        }
        SelectedNetworkInterface = NetworkInterfaces.FirstOrDefault(n => !string.IsNullOrEmpty(savedId) && (n.Id == savedId || n.Name == savedId))
            ?? defaultItem;
    }

    [RelayCommand]
    public void OpenSettingsDialog()
    {
        _main.Appearance.RememberCurrentTheme();
        SettingsTabIndex = SettingsTabSpeedAndNetwork;
        IsSettingsDialogOpen = true;
    }

    [RelayCommand]
    public void OpenSpeedLimitSettings()
    {
        _main.Appearance.RememberCurrentTheme();
        SettingsTabIndex = SettingsTabSpeedAndNetwork;
        IsSettingsDialogOpen = true;
    }

    [RelayCommand]
    public void SaveSettings()
    {
        _downloadManager.MaxConcurrentDownloads = SettingsMaxConcurrentDownloads;
        _downloadManager.SetSetting(SettingKeys.Language, Loc.CurrentLanguage);
        _main.Appearance.SaveAppearanceSettings();
        _main.Sound.SaveSoundSettings();
        _downloadManager.SetSetting(SettingKeys.AutoExtractArchives, AutoExtractArchives.ToString());
        _downloadManager.SetSetting(SettingKeys.ExtractArchivesToSubfolder, ExtractArchivesToSubfolder.ToString());
        _downloadManager.SetSetting(SettingKeys.DeleteArchiveAfterExtract, DeleteArchiveAfterExtract.ToString());
        _downloadManager.SetSetting(SettingKeys.ShowSuggestions, EnableSuggestions.ToString());
        _downloadManager.SetSetting(SettingKeys.StartWithWindows, StartWithWindows.ToString());
        _downloadManager.SetSetting(SettingKeys.StartMinimizedToTray, StartMinimizedToTray.ToString());
        _downloadManager.SetSetting(SettingKeys.MinimizeToTrayOnClose, MinimizeToTrayOnClose.ToString());
        _downloadManager.SetSetting(SettingKeys.ShowTrayIcon, ShowTrayIcon.ToString());
        _downloadManager.SetSetting(SettingKeys.PreventSleepWhileDownloading, PreventSleepWhileDownloading.ToString());
        _downloadManager.SetSetting(SettingKeys.WarnOnExitWithActiveDownloads, WarnOnExitWithActiveDownloads.ToString());
        if (!string.IsNullOrWhiteSpace(SettingsDefaultSaveDirectory))
        {
            _downloadManager.SetSetting(SettingKeys.DefaultSaveDirectory, SettingsDefaultSaveDirectory);
            _main.AddDownload.AddDialogSavePath = SettingsDefaultSaveDirectory;
        }
        _main.RateLimit.SaveLimitSettings();
        if (OperatingSystem.IsWindows())
        {
            Services.WindowsStartupService.ConfigureStartup(StartWithWindows, StartMinimizedToTray);
        }
        IsSuggestionBannerVisible = EnableSuggestions;
        _main.Appearance.RememberCurrentTheme();
        _main.Appearance.ReapplyTheme();
        _main.RateLimit.UpdateLimitDisplays();
        _main.SpeedGraph.UpdateDiskSpace();
        // BitTorrent ayarlarını kaydet ve motora uygula
        var tSettings = new TorrentSettings
        {
            ListeningPort = TorrentListeningPort,
            EnableUpnp = TorrentEnableUpnp,
            EnableDht = TorrentEnableDht,
            EnablePeX = TorrentEnablePex,
            EnableLsd = TorrentEnableLsd,
            EncryptionMode = TorrentEncryptionMode,
            MaxConnectionsTotal = TorrentMaxConnectionsTotal,
            MaxConnectionsPerTorrent = TorrentMaxConnectionsPerTorrent,
            EnableAutoSequentialForVideo = TorrentEnableAutoSequential,
            SeedRatioLimit = TorrentSeedRatioLimit,
            StopSeedingWhenRatioReached = TorrentStopSeedingWhenRatioReached,
            NetworkInterfaceId = SelectedNetworkInterface?.Id ?? ""
        };
        _ = _downloadManager.SaveTorrentSettingsAsync(tSettings);
        _main.Scheduler.SaveSchedulerSettings();
        IsSettingsDialogOpen = false;
    }

    /// <summary>
    /// Tüm ayarları fabrika varsayılanlarına sıfırlar.
    /// </summary>
    [RelayCommand]
    public void ResetSettingsToDefaults()
    {
        _downloadManager.ClearAllSettings();

        // Varsayılan değerleri yeniden yükle
        var defaultDownloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        SettingsDefaultSaveDirectory = defaultDownloads;
        _main.AddDownload.AddDialogSavePath = defaultDownloads;
        SettingsMaxConcurrentDownloads = 4;
        SettingsDefaultSegments = 8;
        _downloadManager.MaxConcurrentDownloads = 4;

        _main.RateLimit.GlobalDownloadLimitKiB = 0;
        _main.RateLimit.GlobalUploadLimitKiB = 0;
        _main.RateLimit.AltDownloadLimitKiB = 0;
        _main.RateLimit.AltUploadLimitKiB = 0;
        _main.RateLimit.IsAltRateLimitActive = false;

        AutoExtractArchives = false;
        ExtractArchivesToSubfolder = true;
        DeleteArchiveAfterExtract = false;
        EnableSuggestions = true;
        IsSuggestionBannerVisible = true;

        StartWithWindows = false;
        StartMinimizedToTray = false;
        MinimizeToTrayOnClose = true;
        ShowTrayIcon = true;
        PreventSleepWhileDownloading = true;
        WarnOnExitWithActiveDownloads = true;

        if (OperatingSystem.IsWindows())
        {
            try { Services.WindowsStartupService.ConfigureStartup(false, false); } catch { }
        }

        _main.Appearance.SetThemeMode(AppThemeMode.OceanBlue);
        _main.Appearance.RememberCurrentTheme();

        _main.Sound.SetCompletionSound(CompletionSound.Notify);
        _main.Appearance.SetProgressBarStyle(ProgressBarStyleKey.Klasik);

        // Dil varsayılanı: Sistem dili
        var sysLang = FDownloader.Core.Localization.LocalizationService.DetectSystemLanguage();
        _main.SetAppLanguage(sysLang);

        // BitTorrent varsayılanları
        TorrentListeningPort = 55123;
        TorrentEnableUpnp = true;
        TorrentEnableDht = true;
        TorrentEnablePex = true;
        TorrentEnableLsd = true;
        TorrentEncryptionMode = 0;
        TorrentMaxConnectionsTotal = 200;
        TorrentMaxConnectionsPerTorrent = 50;
        TorrentEnableAutoSequential = true;
        TorrentSeedRatioLimit = 1.0;
        TorrentStopSeedingWhenRatioReached = false;

        // Proxy varsayılanı: Sistem proxy'si
        _downloadManager.SaveProxyConfig(new FDownloader.Core.Network.ProxyConfig { Mode = FDownloader.Core.Network.ProxyMode.System });

        _main.RateLimit.UpdateLimitDisplays();
        _main.SpeedGraph.UpdateDiskSpace();

        _main.ShowNotification(
            Loc["Settings.ResetConfirmTitle"],
            "Tüm ayarlar fabrika varsayılanlarına başarıyla sıfırlandı.",
            null,
            "🔄",
            CompletionSound.Notify);
    }

    /// <summary>
    /// Kayıtlı ayarları bir JSON dosyasına dışa aktarır.
    /// </summary>
    [RelayCommand]
    public async Task ExportSettings()
    {
        if (RequestSaveSettingsFile == null) return;

        try
        {
            var filePath = await RequestSaveSettingsFile();
            if (string.IsNullOrWhiteSpace(filePath)) return;

            var settingsDict = _downloadManager.GetAllSettings();
            var json = System.Text.Json.JsonSerializer.Serialize(settingsDict, new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true
            });

            await File.WriteAllTextAsync(filePath, json, System.Text.Encoding.UTF8);

            _main.ShowNotification(
                Loc["Common.Settings"],
                $"{Loc["Settings.ExportSuccess"]} ({Path.GetFileName(filePath)})",
                filePath,
                "📤",
                CompletionSound.Notify);
        }
        catch (Exception ex)
        {
            _main.ShowNotification("Hata", $"Ayarlar dışa aktarılamadı: {ex.Message}", null, "⚠️", CompletionSound.Notify);
        }
    }

    /// <summary>
    /// Önceden yedeklenmiş bir JSON ayar dosyasını içe aktarır ve uygular.
    /// </summary>
    [RelayCommand]
    public async Task ImportSettings()
    {
        if (RequestOpenSettingsFile == null) return;

        try
        {
            var filePath = await RequestOpenSettingsFile();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;

            var json = await File.ReadAllTextAsync(filePath, System.Text.Encoding.UTF8);
            var settingsDict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json);

            if (settingsDict == null || settingsDict.Count == 0)
            {
                _main.ShowNotification("Hata", Loc["Settings.ImportFailed"], null, "⚠️", CompletionSound.Notify);
                return;
            }

            _downloadManager.ImportSettings(settingsDict);

            // Ayarları UI değişkenlerine yeniden yükle
            if (settingsDict.TryGetValue(SettingKeys.Language, out var lang))
            {
                _main.SetAppLanguage(lang);
            }

            if (settingsDict.TryGetValue(SettingKeys.DefaultSaveDirectory, out var dir) && Directory.Exists(dir))
            {
                SettingsDefaultSaveDirectory = dir;
                _main.AddDownload.AddDialogSavePath = dir;
            }

            if (settingsDict.TryGetValue(SettingKeys.ThemeMode, out var themeStr) &&
                int.TryParse(themeStr, out var themeInt) && Enum.IsDefined(typeof(AppThemeMode), themeInt))
            {
                _main.Appearance.SetThemeMode((AppThemeMode)themeInt);
                _main.Appearance.RememberCurrentTheme();
            }

            if (settingsDict.TryGetValue(SettingKeys.CompletionSound, out var soundStr) &&
                int.TryParse(soundStr, out var soundInt) && Enum.IsDefined(typeof(CompletionSound), soundInt))
            {
                _main.Sound.SetCompletionSound((CompletionSound)soundInt);
            }

            if (settingsDict.TryGetValue(SettingKeys.ProgressBarStyle, out var styleStr) &&
                int.TryParse(styleStr, out var styleInt) && Enum.IsDefined(typeof(ProgressBarStyleKey), styleInt))
            {
                _main.Appearance.SetProgressBarStyle((ProgressBarStyleKey)styleInt);
            }

            if (settingsDict.TryGetValue(SettingKeys.AutoExtractArchives, out var autoExt) && bool.TryParse(autoExt, out var bAutoExt))
                AutoExtractArchives = bAutoExt;

            if (settingsDict.TryGetValue(SettingKeys.ExtractArchivesToSubfolder, out var subf) && bool.TryParse(subf, out var bSubf))
                ExtractArchivesToSubfolder = bSubf;

            if (settingsDict.TryGetValue(SettingKeys.DeleteArchiveAfterExtract, out var delArch) && bool.TryParse(delArch, out var bDelArch))
                DeleteArchiveAfterExtract = bDelArch;

            if (settingsDict.TryGetValue(SettingKeys.ShowSuggestions, out var showSug) && bool.TryParse(showSug, out var bShowSug))
            {
                EnableSuggestions = bShowSug;
                IsSuggestionBannerVisible = bShowSug;
            }

            if (settingsDict.TryGetValue(SettingKeys.GlobalDownloadLimitKiB, out var gdl) && int.TryParse(gdl, out var igdl))
                _main.RateLimit.GlobalDownloadLimitKiB = igdl;

            if (settingsDict.TryGetValue(SettingKeys.GlobalUploadLimitKiB, out var gul) && int.TryParse(gul, out var igul))
                _main.RateLimit.GlobalUploadLimitKiB = igul;

            if (settingsDict.TryGetValue(SettingKeys.AltDownloadLimitKiB, out var adl) && int.TryParse(adl, out var iadl))
                _main.RateLimit.AltDownloadLimitKiB = iadl;

            if (settingsDict.TryGetValue(SettingKeys.AltUploadLimitKiB, out var aul) && int.TryParse(aul, out var iaul))
                _main.RateLimit.AltUploadLimitKiB = iaul;

            if (settingsDict.TryGetValue(SettingKeys.IsAltRateLimitActive, out var arl) && bool.TryParse(arl, out var bArl))
                _main.RateLimit.IsAltRateLimitActive = bArl;

            if (settingsDict.TryGetValue(SettingKeys.PreventSleepWhileDownloading, out var pswd) && bool.TryParse(pswd, out var bPswd))
                PreventSleepWhileDownloading = bPswd;

            if (settingsDict.TryGetValue(SettingKeys.WarnOnExitWithActiveDownloads, out var woe) && bool.TryParse(woe, out var bWoe))
                WarnOnExitWithActiveDownloads = bWoe;

            _main.RateLimit.UpdateLimitDisplays();
            _main.SpeedGraph.UpdateDiskSpace();

            _main.ShowNotification(
                Loc["Common.Settings"],
                $"{Loc["Settings.ImportSuccess"]} ({Path.GetFileName(filePath)})",
                filePath,
                "📥",
                CompletionSound.Notify);
        }
        catch (Exception ex)
        {
            _main.ShowNotification("Hata", $"{Loc["Settings.ImportFailed"]}: {ex.Message}", null, "⚠️", CompletionSound.Notify);
        }
    }

    [RelayCommand]
    public void CancelSettings()
    {
        _main.Appearance.RestoreRememberedTheme();
        if (OperatingSystem.IsWindows())
            StartWithWindows = Services.WindowsStartupService.IsStartupEnabled();
        else if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.StartWithWindows), out var sww))
            StartWithWindows = sww;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.StartMinimizedToTray), out var smt))
            StartMinimizedToTray = smt;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.MinimizeToTrayOnClose), out var mtc))
            MinimizeToTrayOnClose = mtc;
        else
            MinimizeToTrayOnClose = true;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.ShowTrayIcon), out var sti))
            ShowTrayIcon = sti;
        else
            ShowTrayIcon = true;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.PreventSleepWhileDownloading), out var pswd))
            PreventSleepWhileDownloading = pswd;
        else
            PreventSleepWhileDownloading = true;
        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.WarnOnExitWithActiveDownloads), out var woe))
            WarnOnExitWithActiveDownloads = woe;
        else
            WarnOnExitWithActiveDownloads = true;

        _main.RateLimit.LoadLimitSettings();
        _main.RateLimit.UpdateLimitDisplays();
        IsSettingsDialogOpen = false;
    }

    public Func<Task<string?>>? RequestSaveSettingsFile { get; set; }
    public Func<Task<string?>>? RequestOpenSettingsFile { get; set; }

    [RelayCommand]
    public async Task BrowseSettingsDefaultSaveDirectory()
    {
        if (_main.RequestBrowseFolder != null)
        {
            var folder = await _main.RequestBrowseFolder();
            if (!string.IsNullOrWhiteSpace(folder))
            {
                SettingsDefaultSaveDirectory = folder;
            }
        }
    }

    [RelayCommand]
    public void DismissSuggestions()
    {
        IsSuggestionBannerVisible = false;
        EnableSuggestions = false;
        _downloadManager.SetSetting(SettingKeys.ShowSuggestions, "False");
        _main.ShowNotification("💡 Bilgi", "Başlangıç önerileri kapatıldı. Dilediğiniz zaman Ayarlar menüsünden tekrar açabilirsiniz.", null, "✓", CompletionSound.Sessiz);
    }
}
