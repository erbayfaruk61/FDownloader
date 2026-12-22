using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Domain;
using FDownloader.Core.Events;
using FDownloader.Core.Manager;
using FDownloader.Core.Torrent;
using FDownloader.Core.Utilities;
using FDownloader.Core.Video;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Yeni indirme ekleme: URL analizi, medya kalitesi, torrent dosya seçimi ve indirmeyi başlatma.
/// </summary>
public partial class AddDownloadViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;
    private readonly YtDlpMediaService _mediaService;

    public AddDownloadViewModel(MainViewModel main, DownloadManager downloadManager, YtDlpMediaService mediaService)
    {
        _main = main;
        _downloadManager = downloadManager;
        _mediaService = mediaService;
    }

    [ObservableProperty] private string _addDialogSelectAllText = "✅ Tümünü Seç";
    [ObservableProperty] private string _addDialogDeselectAllText = "⬜ Tümünü Bırak";
    [ObservableProperty] private string _addDialogSelectAllBackground = "Transparent";
    [ObservableProperty] private string _addDialogSelectAllBorderBrush = "#33FFFFFF";
    [ObservableProperty] private string _addDialogDeselectAllBackground = "Transparent";
    [ObservableProperty] private string _addDialogDeselectAllBorderBrush = "#33FFFFFF";

    // Turbo MP3 Modu: Açıkken yakalanan medya indirmeleri doğrudan MP3 formatına ayarlanır
    [ObservableProperty] private bool _isTurboMp3ModeEnabled = false;

    [ObservableProperty] private bool _isAddDialogOpen;
    [ObservableProperty] private string _addDialogUrl = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirmAddDownload))]
    private string _addDialogTitle = string.Empty;

    [ObservableProperty] private string _addDialogSavePath = string.Empty;
    [ObservableProperty] private bool _addDialogIsMp3 = true; // Varsayılan MP3
    [ObservableProperty] private bool _addDialogIsMp4 = false;

    // Video ve Ses Kalite/Çözünürlük Seçenekleri (4K, 1440p, 1080p, 720p, 480p, 360p, 320k)
    [ObservableProperty] private ObservableCollection<MediaQualityOption> _addDialogQualityOptions = new();

    [ObservableProperty] private MediaQualityOption? _addDialogSelectedQuality;

    // Torrent Seeding Seçenekleri (Ekle Diyaloğu)
    [ObservableProperty] private bool _addDialogStopSeedingImmediately = false;

    [ObservableProperty] private double _addDialogSeedRatioLimit = 0.50;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirmAddDownload))]
    private bool _addDialogIsMediaDetected = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddDialogShowTorrentSection))]
    [NotifyPropertyChangedFor(nameof(AddDialogShowTorrentResolving))]
    private bool _addDialogIsTorrentDetected = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirmAddDownload))]
    private bool _addDialogIsLoading = false;

    [ObservableProperty] private string? _addDialogThumbnailUrl;

    [ObservableProperty] private string _addDialogStatusText = string.Empty;

    // Playlist seçenekleri

    [ObservableProperty] private bool _addDialogIsPlaylistDetected = false;

    /// <summary>
    /// Medya indirmelerinde başlık ve meta verileri henüz çekilmemişken indirmeyi başlatmayı kısıtlar.
    /// </summary>
    public bool CanConfirmAddDownload
    {
        get
        {
            if (AddDialogIsLoading) return false;
            if (AddDialogIsMediaDetected)
            {
                if (string.IsNullOrWhiteSpace(AddDialogTitle)) return false;
                var trimmed = AddDialogTitle.Trim();
                if (trimmed.Equals("Medya", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("Medya İndirme", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("Video", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Equals("Audio", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [ObservableProperty] private bool _addDialogDownloadSingleOnly = true; // Sadece seçili şarkı/video

    [ObservableProperty] private bool _addDialogDownloadWholePlaylist = false; // Tüm playlist

    [ObservableProperty] private string _addDialogPlaylistNoticeText = string.Empty;

    // Tarayıcıdan aktarılan başlıklar (Çerezler ve Referanslar)

    [ObservableProperty] private string? _addDialogReferrer;

    [ObservableProperty] private string? _addDialogCookies;

    [ObservableProperty] private string? _addDialogUserAgent;
    [ObservableProperty] private string? _addDialogFileBase64;

    // Torrent İndirme Öncesi Dosya Seçim Listesi (Torrent Stili)
        private int _torrentInspectCounter = 0;

    [ObservableProperty] private ObservableCollection<TorrentFileInfo> _addDialogTorrentFiles = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddDialogShowTorrentSection))]
    private bool _addDialogHasTorrentFiles = false;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AddDialogShowTorrentResolving))]
    private bool _addDialogIsTorrentResolving = false;

    public bool AddDialogShowTorrentSection => AddDialogIsTorrentDetected && AddDialogHasTorrentFiles;
    public bool AddDialogShowTorrentResolving => AddDialogIsTorrentDetected && AddDialogIsTorrentResolving;
    [ObservableProperty] private string _addDialogDiskSpaceText = string.Empty;
    [ObservableProperty] private bool _addDialogHasDiskWarning = false;
    [ObservableProperty] private string _addDialogDiskWarningText = string.Empty;
    [ObservableProperty] private string _addDialogTorrentSelectedSizeText = string.Empty;

    partial void OnAddDialogSavePathChanged(string value)
    {
        UpdateAddDialogDiskSpace();
    }

    partial void OnIsTurboMp3ModeEnabledChanged(bool value)
    {
        _downloadManager.SetSetting(SettingKeys.TurboMp3Mode, value.ToString());
    }

    partial void OnAddDialogIsMp3Changed(bool value)
    {
        if (value && AddDialogIsMp4) AddDialogIsMp4 = false;
        else if (!value && !AddDialogIsMp4) AddDialogIsMp4 = true;
        RefreshAddDialogQualityOptions(_lastDetectedMediaInfo);
    }

    partial void OnAddDialogIsMp4Changed(bool value)
    {
        if (value && AddDialogIsMp3) AddDialogIsMp3 = false;
        else if (!value && !AddDialogIsMp3) AddDialogIsMp3 = true;
        RefreshAddDialogQualityOptions(_lastDetectedMediaInfo);
    }

    private FDownloader.Core.Video.MediaMetadata? _lastDetectedMediaInfo;

    public void RefreshAddDialogQualityOptions(FDownloader.Core.Video.MediaMetadata? info = null)
    {
        _lastDetectedMediaInfo = info ?? _lastDetectedMediaInfo;
        AddDialogQualityOptions.Clear();

        if (AddDialogIsMp4)
        {
            var availableHeights = _lastDetectedMediaInfo?.Formats?
                .Where(f => f.Height.HasValue && f.Height.Value > 0)
                .Select(f => f.Height!.Value)
                .Distinct()
                .OrderByDescending(h => h)
                .ToList() ?? new List<int>();

            var standardResolutions = new (int Height, string Label)[]
            {
                (2160, "🎬 4K Ultra HD (2160p)"),
                (1440, "🎬 2K Quad HD (1440p)"),
                (1080, "🎬 Full HD (1080p)"),
                (720, "🎬 HD (720p)"),
                (480, "🎬 SD (480p)"),
                (360, "🎬 Düşük (360p)")
            };

            AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
            {
                DisplayText = "🌟 En Yüksek Kalite (Otomatik)",
                FormatSpecifier = "bestvideo[ext=mp4]+bestaudio[ext=m4a]/bestvideo+bestaudio/best[ext=mp4]/best",
                Height = availableHeights.Count > 0 ? availableHeights[0] : 1080,
                IsAudioOnly = false
            });

            foreach (var (h, label) in standardResolutions)
            {
                if (availableHeights.Count > 0 && h > availableHeights.Max())
                {
                    continue;
                }

                var fmt = _lastDetectedMediaInfo?.Formats?.FirstOrDefault(f => f.Height == h);
                var sizeText = (fmt?.FileSize.HasValue == true && fmt.FileSize.Value > 0)
                    ? $" (~{SpeedCalculator.FormatBytes(fmt.FileSize.Value)})"
                    : "";

                AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
                {
                    DisplayText = $"{label}{sizeText}",
                    FormatSpecifier = $"bestvideo[height<={h}][ext=mp4]+bestaudio[ext=m4a]/bestvideo[height<={h}]+bestaudio/best[height<={h}]/best",
                    Height = h,
                    FileSizeBytes = fmt?.FileSize,
                    IsAudioOnly = false
                });
            }
        }
        else
        {
            AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
            {
                DisplayText = "🎵 MP3 En Yüksek Kalite (320 kbps)",
                FormatSpecifier = "-x --audio-format mp3 --audio-quality 0 --embed-metadata",
                IsAudioOnly = true
            });
            AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
            {
                DisplayText = "🎵 MP3 Yüksek Kalite (256 kbps)",
                FormatSpecifier = "-x --audio-format mp3 --audio-quality 2 --embed-metadata",
                IsAudioOnly = true
            });
            AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
            {
                DisplayText = "🎵 MP3 Standart (192 kbps)",
                FormatSpecifier = "-x --audio-format mp3 --audio-quality 4 --embed-metadata",
                IsAudioOnly = true
            });
            AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
            {
                DisplayText = "🎵 MP3 Hızlı / Düşük Boyut (128 kbps)",
                FormatSpecifier = "-x --audio-format mp3 --audio-quality 5 --embed-metadata",
                IsAudioOnly = true
            });
            AddDialogQualityOptions.Add(new FDownloader.Core.Video.MediaQualityOption
            {
                DisplayText = "🎵 M4A / AAC (Orijinal Kayıpsız Akış)",
                FormatSpecifier = "-x --audio-format m4a --embed-metadata",
                IsAudioOnly = true
            });
        }

        AddDialogSelectedQuality = AddDialogQualityOptions.FirstOrDefault();
    }

    partial void OnAddDialogDownloadSingleOnlyChanged(bool value)
    {
        if (value && AddDialogDownloadWholePlaylist) AddDialogDownloadWholePlaylist = false;
        else if (!value && !AddDialogDownloadWholePlaylist) AddDialogDownloadWholePlaylist = true;
    }

    partial void OnAddDialogDownloadWholePlaylistChanged(bool value)
    {
        if (value && AddDialogDownloadSingleOnly) AddDialogDownloadSingleOnly = false;
        else if (!value && !AddDialogDownloadSingleOnly) AddDialogDownloadSingleOnly = true;
    }

    partial void OnAddDialogUrlChanged(string value)
    {
        AnalyzeAddUrl(value);
    }

    public Func<Task<string?>>? RequestBrowseTorrentFile { get; set; }

    [RelayCommand]
    public async Task BrowseAddDialogSavePath()
    {
        if (_main.RequestBrowseFolder != null)
        {
            var folder = await _main.RequestBrowseFolder();
            if (!string.IsNullOrWhiteSpace(folder))
            {
                AddDialogSavePath = folder;
            }
        }
    }

    [RelayCommand]
    public async Task BrowseTorrentFile()
    {
        if (RequestBrowseTorrentFile != null)
        {
            var path = await RequestBrowseTorrentFile();
            if (!string.IsNullOrWhiteSpace(path))
            {
                ResetAddDialogState();
                AddDialogTitle = Path.GetFileName(path);
                IsAddDialogOpen = true;
                if (!string.Equals(AddDialogUrl, path, StringComparison.Ordinal))
                {
                    AddDialogUrl = path;
                }
                else
                {
                    AnalyzeAddUrl(path);
                }
            }
        }
    }

    public Task HandleDroppedFileOrUrlAsync(string pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl)) return Task.CompletedTask;
        var clean = pathOrUrl.Trim().Trim('\"', '\'');
        ResetAddDialogState();
        AddDialogTitle = string.Empty;
        IsAddDialogOpen = true;
        if (!string.Equals(AddDialogUrl, clean, StringComparison.Ordinal))
        {
            AddDialogUrl = clean;
        }
        else
        {
            AnalyzeAddUrl(clean);
        }
        return Task.CompletedTask;
    }

    private void ResetAddDialogState()
    {
        Interlocked.Increment(ref _torrentInspectCounter);
        AddDialogTorrentFiles.Clear();
        AddDialogHasTorrentFiles = false;
        AddDialogIsTorrentResolving = false;
        AddDialogHasDiskWarning = false;
        AddDialogDiskWarningText = string.Empty;
        AddDialogTorrentSelectedSizeText = string.Empty;
        AddDialogThumbnailUrl = null;
        AddDialogIsMediaDetected = false;
        AddDialogIsTorrentDetected = false;
        AddDialogIsPlaylistDetected = false;
        AddDialogIsLoading = false;
        AddDialogQualityOptions.Clear();
        AddDialogSelectedQuality = null;
        AddDialogReferrer = null;
        AddDialogCookies = null;
        AddDialogUserAgent = null;
        AddDialogFileBase64 = null;
        AddDialogIsMp3 = true;
        AddDialogIsMp4 = false;
        AddDialogDownloadSingleOnly = true;
        AddDialogDownloadWholePlaylist = false;
        AddDialogPlaylistNoticeText = string.Empty;
    }

    [RelayCommand]
    public void OpenAddDownloadDialog()
    {
        ResetAddDialogState();
        AddDialogUrl = string.Empty;
        AddDialogTitle = string.Empty;
        AddDialogStatusText = "URL veya Magnet linki girin";
        UpdateAddDialogDiskSpace();
        IsAddDialogOpen = true;
    }

    /// <summary>Turbo MP3 modu açıkken bu bağlantı diyalog ve pencere açılmadan arka planda indirilecekse true döner.</summary>
    public bool ShouldHandleAsTurbo(string url, ClipboardUrlType? urlType = null) =>
        IsTurboMp3ModeEnabled && ((urlType == ClipboardUrlType.MediaVideo) || YtDlpMediaService.IsMediaUrl(url));

    public void OpenAddDialogWithUrl(string url, ClipboardUrlType urlType)
    {
        // Turbo MP3 Modu: Eğer aktifse ve URL bir medya bağlantısıysa diyalog açmadan arka planda doğrudan MP3 olarak başlat
        if (IsTurboMp3ModeEnabled && (urlType == ClipboardUrlType.MediaVideo || YtDlpMediaService.IsMediaUrl(url)))
        {
            _ = StartTurboMp3DownloadAsync(url);
            return;
        }

        ResetAddDialogState();
        AddDialogTitle = string.Empty;
        IsAddDialogOpen = true;
        if (!string.Equals(AddDialogUrl, url, StringComparison.Ordinal))
        {
            AddDialogUrl = url;
        }
        else
        {
            AnalyzeAddUrl(url);
        }
    }

    public void OpenAddDialogForBrowserCapture(
        string url, string? fileName, string? referrer, string? cookies, string? userAgent, string? fileBase64 = null)
    {
        // Turbo MP3 Modu: Eğer aktifse ve URL bir medya bağlantısıysa diyalog açmadan arka planda doğrudan MP3 olarak başlat
        if (IsTurboMp3ModeEnabled && YtDlpMediaService.IsMediaUrl(url))
        {
            _ = StartTurboMp3DownloadAsync(url, fileName, referrer, cookies, userAgent);
            return;
        }

        ResetAddDialogState();
        AddDialogReferrer = referrer;
        AddDialogCookies = cookies;
        AddDialogUserAgent = userAgent;
        AddDialogFileBase64 = fileBase64;

        if (!string.IsNullOrWhiteSpace(fileName))
        {
            AddDialogTitle = fileName;
        }
        else
        {
            AddDialogTitle = string.Empty;
        }

        IsAddDialogOpen = true;
        if (!string.Equals(AddDialogUrl, url, StringComparison.Ordinal))
        {
            AddDialogUrl = url;
        }
        else
        {
            AnalyzeAddUrl(url, fileName);
        }

        if (!AddDialogIsTorrentDetected && !string.IsNullOrWhiteSpace(fileName))
        {
            AddDialogStatusText = $"🌐 Tarayıcıdan yakalandı: {fileName}";
        }
    }

    /// <summary>
    /// Turbo MP3 Modu: Diyalog açmadan medyayı doğrudan MP3 olarak indirmeye başlar.
    /// </summary>
    private async Task StartTurboMp3DownloadAsync(
        string url, string? suggestedTitle = null, string? referrer = null, string? cookies = null, string? userAgent = null)
    {
        try
        {
            var saveDir = !string.IsNullOrWhiteSpace(AddDialogSavePath) 
                ? AddDialogSavePath 
                : (!string.IsNullOrWhiteSpace(_main.Settings.SettingsDefaultSaveDirectory) 
                    ? _main.Settings.SettingsDefaultSaveDirectory 
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));

            // Turbo modda tek video beklenir: "watch?v=...&list=..." gibi bağlantılar tüm listeyi değil sadece videoyu indirir.
            bool hasPlaylist = url.Contains("/playlist", StringComparison.OrdinalIgnoreCase) &&
                               !url.Contains("v=", StringComparison.OrdinalIgnoreCase);

            string initialTitle = !string.IsNullOrWhiteSpace(suggestedTitle) ? suggestedTitle : "Medya";
            initialTitle = FileNameSanitizer.Sanitize(initialTitle);
            if (!initialTitle.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            {
                initialTitle += ".mp3";
            }

            var pendingReq = new PendingDownloadRequest
            {
                Url = url,
                SaveDir = saveDir,
                FileName = initialTitle,
                IsMedia = true,
                IsTorrent = false,
                IsMp3 = true,
                IsPlaylist = hasPlaylist,
                Referrer = referrer,
                Cookies = cookies,
                UserAgent = userAgent,
                FormatSpecifier = null
            };

            await ExecutePendingDownloadAsync(pendingReq, overwriteExisting: false);
            _main.ShowNotification("⚡ Turbo MP3 İndirmesi Başlatıldı", initialTitle, null, "⚡", CompletionSound.Notify);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Turbo MP3 indirmesi başlatılamadı: {url} | {ex.Message}");
            _main.ShowNotification("⚡ Turbo MP3 indirmesi başlatılamadı", ex.Message, null, "⚠", CompletionSound.Notify);
        }
    }

    private void AnalyzeAddUrl(string? rawUrl, string? suggestedFileName = null)
    {
        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            AddDialogIsMediaDetected = false;
            AddDialogIsTorrentDetected = false;
            AddDialogIsPlaylistDetected = false;
            AddDialogTorrentFiles.Clear();
            AddDialogHasTorrentFiles = false;
            AddDialogIsTorrentResolving = false;
            AddDialogHasDiskWarning = false;
            AddDialogDiskWarningText = string.Empty;
            AddDialogTorrentSelectedSizeText = string.Empty;
            AddDialogStatusText = "URL veya Magnet linki girin";
            return;
        }

        var url = rawUrl.Trim();
        var cleanUrl = url.Split('?')[0].Trim('\"', '\'');

        // 1. BitTorrent Kontrolü
        bool isTorrentMatch = url.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase) ||
                              cleanUrl.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase) ||
                              url.Contains(".torrent?", StringComparison.OrdinalIgnoreCase) ||
                              (!string.IsNullOrWhiteSpace(suggestedFileName) && suggestedFileName.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase)) ||
                              (!string.IsNullOrWhiteSpace(AddDialogTitle) && AddDialogTitle.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase));
        if (isTorrentMatch)
        {
            AddDialogIsTorrentDetected = true;
            AddDialogIsMediaDetected = false;
            AddDialogIsPlaylistDetected = false;
            AddDialogThumbnailUrl = null;
            AddDialogQualityOptions.Clear();
            AddDialogSelectedQuality = null;

            if (url.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
            {
                var dnMatch = System.Text.RegularExpressions.Regex.Match(url, @"[?&]dn=([^&]+)");
                AddDialogTitle = dnMatch.Success ? Uri.UnescapeDataString(dnMatch.Groups[1].Value.Replace('+', ' ')) : "Magnet Torrent";
            }
            else
            {
                AddDialogTitle = !string.IsNullOrWhiteSpace(suggestedFileName) ? suggestedFileName : Path.GetFileName(cleanUrl);
            }

            AddDialogStatusText = "BitTorrent indirmesi algılandı. Dosyalar inceleniyor...";
            _ = LoadAddDialogTorrentFilesAsync(url);
            return;
        }

        // 2. YouTube & Medya Kontrolü
        bool isMedia = YtDlpMediaService.IsMediaUrl(url);
        if (isMedia)
        {
            AddDialogIsMediaDetected = true;
            AddDialogIsTorrentDetected = false;
            AddDialogTorrentFiles.Clear();
            AddDialogHasTorrentFiles = false;
            AddDialogIsTorrentResolving = false;
            AddDialogHasDiskWarning = false;
            AddDialogDiskWarningText = string.Empty;
            AddDialogTorrentSelectedSizeText = string.Empty;
            Interlocked.Increment(ref _torrentInspectCounter);

            // Playlist algılama
            bool hasPlaylist = url.Contains("list=", StringComparison.OrdinalIgnoreCase) ||
                               url.Contains("/playlist", StringComparison.OrdinalIgnoreCase);
            bool hasVideoId = url.Contains("v=", StringComparison.OrdinalIgnoreCase) ||
                              url.Contains("youtu.be/", StringComparison.OrdinalIgnoreCase);

            if (hasPlaylist)
            {
                AddDialogIsPlaylistDetected = true;
                if (hasVideoId)
                {
                    AddDialogPlaylistNoticeText = "🎵 Çalma Listesi (Playlist) Algılandı: Hem bu parça hem de liste bulundu.";
                    AddDialogDownloadSingleOnly = true;
                    AddDialogDownloadWholePlaylist = false;
                }
                else
                {
                    AddDialogPlaylistNoticeText = "🎵 Çalma Listesi (Playlist) Algılandı: Tüm liste indirilecek.";
                    AddDialogDownloadSingleOnly = false;
                    AddDialogDownloadWholePlaylist = true;
                }
            }
            else
            {
                AddDialogIsPlaylistDetected = false;
                AddDialogDownloadSingleOnly = true;
                AddDialogDownloadWholePlaylist = false;
            }

            FetchMediaInfoInBackground(url);
        }
        else
        {
            AddDialogIsMediaDetected = false;
            AddDialogIsTorrentDetected = false;
            AddDialogIsPlaylistDetected = false;
            AddDialogThumbnailUrl = null;
            AddDialogQualityOptions.Clear();
            AddDialogSelectedQuality = null;
            AddDialogTorrentFiles.Clear();
            AddDialogHasTorrentFiles = false;
            AddDialogIsTorrentResolving = false;
            AddDialogHasDiskWarning = false;
            AddDialogDiskWarningText = string.Empty;
            AddDialogTorrentSelectedSizeText = string.Empty;
            Interlocked.Increment(ref _torrentInspectCounter);

            var fallbackName = FileNameSanitizer.ExtractFromUrl(url) ?? Path.GetFileName(cleanUrl);
            AddDialogTitle = !string.IsNullOrWhiteSpace(suggestedFileName)
                ? FileNameSanitizer.Sanitize(suggestedFileName)
                : fallbackName;
            AddDialogStatusText = "Doğrudan indirme bağlantısı.";
        }
    }

    private async void FetchMediaInfoInBackground(string url)
    {
        _lastDetectedMediaInfo = null;
        AddDialogIsLoading = true;

        bool isYouTube = url.Contains("youtube.com", StringComparison.OrdinalIgnoreCase) || url.Contains("youtu.be", StringComparison.OrdinalIgnoreCase);
        bool isFacebook = url.Contains("facebook.com", StringComparison.OrdinalIgnoreCase) || url.Contains("fb.watch", StringComparison.OrdinalIgnoreCase) || url.Contains("fbcdn.net", StringComparison.OrdinalIgnoreCase);
        AddDialogStatusText = isYouTube ? "YouTube bilgisi alınıyor..." : (isFacebook ? "Facebook video bilgisi alınıyor..." : "Medya bilgisi alınıyor...");
        try
        {
            var info = await _mediaService.GetMediaInfoAsync(url);
            AddDialogIsLoading = false;
            if (info != null)
            {
                AddDialogTitle = info.Title;
                AddDialogThumbnailUrl = info.ThumbnailUrl;
                AddDialogStatusText = $"{info.Title} ({info.Duration:mm\\:ss})";
                RefreshAddDialogQualityOptions(info);
            }
            else
            {
                AddDialogTitle = "Medya İndirme";
                AddDialogStatusText = "Medya algılandı. MP4 veya MP3 formatı seçebilirsiniz.";
                RefreshAddDialogQualityOptions(null);
            }
        }
        catch
        {
            AddDialogIsLoading = false;
        }
    }

    [RelayCommand]
    public async Task ConfirmAddDownloadAsync()
    {
        if (string.IsNullOrWhiteSpace(AddDialogUrl)) return;
        // Medya indirmelerinde başlık ve meta verileri henüz çekilmemişse veya yükleniyorsa indirmeyi başlatma
        if (!CanConfirmAddDownload)
        {
            AddDialogStatusText = "⚠️ Lütfen medya başlığı ve bilgileri yüklenene kadar bekleyin...";
            return;
        }
        var url = AddDialogUrl.Trim();
        var saveDir = AddDialogSavePath;
        try
        {
            bool isMedia = AddDialogIsMediaDetected;
            bool isTorrent = url.StartsWith("magnet:") || 
                             url.Split('?')[0].Trim('"', '\'').EndsWith(".torrent", StringComparison.OrdinalIgnoreCase) || 
                             (!string.IsNullOrWhiteSpace(AddDialogTitle) && AddDialogTitle.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase)) ||
                             AddDialogIsTorrentDetected;
            string targetFileName;
            if (isMedia)
            {
                targetFileName = !string.IsNullOrWhiteSpace(AddDialogTitle) ? AddDialogTitle : "Medya";

                // Eğer dosya adında uzantı zaten varsa önce onu temizleyip tekilleştir
                if (targetFileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    targetFileName = targetFileName.Substring(0, targetFileName.Length - 4);
                }
                else if (targetFileName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                {
                    targetFileName = targetFileName.Substring(0, targetFileName.Length - 4);
                }

                if (AddDialogIsMp3)
                {
                    targetFileName += ".mp3";
                }
                else
                {
                    targetFileName += ".mp4";
                }
            }
            else if (isTorrent)
            {
                if (!string.IsNullOrWhiteSpace(AddDialogTitle) && !AddDialogTitle.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
                {
                    targetFileName = AddDialogTitle;
                }
                else if (AddDialogTorrentFiles.Count == 1)
                {
                    targetFileName = Path.GetFileName(AddDialogTorrentFiles[0].Path);
                }
                else if (!string.IsNullOrWhiteSpace(AddDialogTitle))
                {
                    targetFileName = Path.GetFileNameWithoutExtension(AddDialogTitle);
                }
                else
                {
                    targetFileName = "BitTorrent İndirmesi";
                }
            }
            else
            {
                targetFileName = !string.IsNullOrWhiteSpace(AddDialogTitle) ? AddDialogTitle : (FileNameSanitizer.ExtractFromUrl(url) ?? "download.dat");
            }
            targetFileName = FileNameSanitizer.Sanitize(targetFileName);
            var pendingReq = new PendingDownloadRequest
            {
                Url = url,
                SaveDir = saveDir,
                FileName = targetFileName,
                IsMedia = isMedia,
                IsTorrent = isTorrent,
                IsMp3 = AddDialogIsMp3,
                IsPlaylist = AddDialogIsPlaylistDetected && AddDialogDownloadWholePlaylist,
                Referrer = AddDialogReferrer,
                Cookies = AddDialogCookies,
                UserAgent = AddDialogUserAgent,
                TorrentFiles = AddDialogTorrentFiles.Select(f => new TorrentFileSelection { Index = f.Index, IsSelected = f.IsSelected }).ToList(),
                FormatSpecifier = AddDialogSelectedQuality?.FormatSpecifier,
                StopSeedingImmediately = AddDialogStopSeedingImmediately,
                SeedRatioLimit = AddDialogSeedRatioLimit,
                FileBase64 = AddDialogFileBase64
            };

            // Eğer hedef klasörde aynı isimde dosya zaten varsa, teknik özellikleri gösterip soruyoruz

            if (_main.FileConflict.CheckAndPromptFileConflict(pendingReq))
            {
                IsAddDialogOpen = false;
                ResetAddDialogState();
                AddDialogUrl = string.Empty;
                AddDialogTitle = string.Empty;
                return;
            }

            IsAddDialogOpen = false;
            ResetAddDialogState();
            AddDialogUrl = string.Empty;
            AddDialogTitle = string.Empty;
            await ExecutePendingDownloadAsync(pendingReq, overwriteExisting: false);
        }
        catch (Exception ex)
        {
            AddDialogStatusText = $"Hata: {ex.Message}";
            IsAddDialogOpen = true;
        }
    }

    internal async Task ExecutePendingDownloadAsync(PendingDownloadRequest req, bool overwriteExisting)
    {
        try
        {
            var fullPath = Path.Combine(req.SaveDir, req.FileName);
            if (overwriteExisting && File.Exists(fullPath))
            {
                try { File.Delete(fullPath); } catch { }
            }
            if (req.IsMedia)
            {
                var task = await _downloadManager.AddMediaDownloadAsync(
                    req.Url,
                    req.SaveDir,
                    isAudioOnlyMp3: req.IsMp3,
                    isPlaylist: req.IsPlaylist,
                    title: req.FileName,
                    startImmediately: true,
                    formatSpecifier: req.FormatSpecifier);
                var newItem = new DownloadItemViewModel
                {
                    Id = task.Id,
                    FileName = task.FileName,
                    OriginalUrl = task.OriginalUrl,
                    Category = task.Category,
                    Status = DownloadStatus.Downloading,
                    CreatedAt = task.CreatedAt,
                    SavePath = Path.Combine(req.SaveDir, task.FileName)
                };
                _main.Downloads.Insert(0, newItem);
                _main.ApplyFilter();
                _main.UpdateGlobalStats();
                _main.FocusNewDownload(newItem);
            }
            else if (req.IsTorrent)
            {
                var task = await _downloadManager.AddTorrentDownloadAsync(
                    req.Url, req.SaveDir, startImmediately: true,
                    cookies: req.Cookies, referrer: req.Referrer, userAgent: req.UserAgent);
                if (req.TorrentFiles != null && req.TorrentFiles.Count > 0)
                {
                    bool anySelected = req.TorrentFiles.Any(f => f.IsSelected);
                    if (anySelected)
                    {
                        for (int i = 0; i < req.TorrentFiles.Count; i++)
                        {
                            if (!req.TorrentFiles[i].IsSelected)
                            {
                                await _downloadManager.SetTorrentFilePriorityAsync(task.Id, i, false);
                            }
                        }
                    }
                }
                var newItem = new DownloadItemViewModel
                {
                    Id = task.Id,
                    FileName = task.FileName,
                    OriginalUrl = task.OriginalUrl,
                    Category = DownloadCategory.Torrent,
                    Status = DownloadStatus.Downloading,
                    CreatedAt = task.CreatedAt,
                    SavePath = req.SaveDir
                };
                _main.Downloads.Insert(0, newItem);
                _main.ApplyFilter();
                _main.UpdateGlobalStats();
                _main.FocusNewDownload(newItem);
            }
            else
            {
                var detectedCategory = DownloadCategoryExtensions.FromFileName(req.FileName);
                var task = await _downloadManager.AddHttpDownloadAsync(
                    req.Url,
                    req.SaveDir,
                    segmentCount: _main.Settings.SettingsDefaultSegments,
                    category: detectedCategory,
                    fileName: req.FileName,
                    referer: req.Referrer,
                    cookies: req.Cookies,
                    userAgent: req.UserAgent,
                    startImmediately: true,
                    allowDuplicate: true,
                    initialDataBase64: req.FileBase64);
                var finalCategory = task.Category != DownloadCategory.Other ? task.Category : detectedCategory;
                var newItem = new DownloadItemViewModel
                {
                    Id = task.Id,
                    FileName = !string.IsNullOrWhiteSpace(task.FileName) ? task.FileName : req.FileName,
                    OriginalUrl = task.OriginalUrl,
                    Category = finalCategory,
                    Status = DownloadStatus.Connecting,
                    CreatedAt = task.CreatedAt,
                    SavePath = Path.Combine(req.SaveDir, task.FileName)
                };
                _main.Downloads.Insert(0, newItem);
                _main.ApplyFilter();
                _main.UpdateGlobalStats();
                _main.FocusNewDownload(newItem);
            }
        }
        catch (Exception ex)
        {
            _main.ShowNotification("İndirme Hatası", $"İndirme başlatılamadı: {ex.Message}", null, "❌", CompletionSound.Notify);
        }
    }

    private async Task LoadAddDialogTorrentFilesAsync(string pathOrUrl)
    {
        int requestId = Interlocked.Increment(ref _torrentInspectCounter);
        AddDialogTorrentFiles.Clear();
        AddDialogHasTorrentFiles = false;
        AddDialogIsTorrentResolving = pathOrUrl.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase);
        if (AddDialogIsTorrentResolving)
        {
            AddDialogStatusText = "🔄 Eşlerden dosya listesi (meta verisi) taranıyor... Bekleyebilir veya doğrudan 'İndirmeyi Başlat' diyebilirsiniz.";
        }
        try
        {
            var files = await _downloadManager.InspectTorrentFilesAsync(
                pathOrUrl, AddDialogCookies, AddDialogReferrer, AddDialogUserAgent);
            if (requestId != _torrentInspectCounter || !AddDialogIsTorrentDetected || !IsAddDialogOpen)
                return;
            AddDialogTorrentFiles.Clear();
            if (files.Count > 0)
            {
                var distinctFiles = files.DistinctBy(f => (f.Index, f.Path)).ToList();
                foreach (var f in distinctFiles)
                {
                    f.PropertyChanged += (_, _) => UpdateAddDialogDiskSpace();
                    AddDialogTorrentFiles.Add(f);
                }
                AddDialogHasTorrentFiles = true;
                UpdateAddDialogDiskSpace();
                AddDialogStatusText = $"{files.Count} adet dosya listelendi. İndirmek istediklerinizi seçebilirsiniz.";
            }
            else
            {
                UpdateAddDialogDiskSpace();
                AddDialogStatusText = pathOrUrl.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)
                    ? "Magnet linki hazır (Dosya listesi indirme başladığında eşlerden alınacaktır)."
                    : "BitTorrent indirmesi hazır.";
            }
        }
        catch (Exception ex)
        {
            if (requestId != _torrentInspectCounter || !AddDialogIsTorrentDetected || !IsAddDialogOpen) return;
            AddDialogStatusText = $"Hata: {ex.Message}";
        }
        finally
        {
            if (requestId == _torrentInspectCounter)
            {
                AddDialogIsTorrentResolving = false;
            }
        }
    }

    public void UpdateAddDialogDiskSpace()
    {
        AddDialogDiskSpaceText = DiskSpaceChecker.GetDriveInfoSummary(AddDialogSavePath);
        if (AddDialogHasTorrentFiles && AddDialogTorrentFiles.Count > 0)
        {
            long selectedBytes = AddDialogTorrentFiles.Where(f => f.IsSelected).Sum(f => f.Length);
            long totalBytes = AddDialogTorrentFiles.Sum(f => f.Length);
            AddDialogTorrentSelectedSizeText = $"Seçilen: {SpeedCalculator.FormatBytes(selectedBytes)} / Toplam: {SpeedCalculator.FormatBytes(totalBytes)}";
            long freeSpace = DiskSpaceChecker.GetAvailableSpace(AddDialogSavePath);
            if (selectedBytes > 0 && selectedBytes > freeSpace)
            {
                AddDialogHasDiskWarning = true;
                AddDialogDiskWarningText = $"⚠️ Yetersiz Disk Alanı! (Seçilen: {SpeedCalculator.FormatBytes(selectedBytes)}, Boş: {SpeedCalculator.FormatBytes(freeSpace)})";
            }
            else
            {
                AddDialogHasDiskWarning = false;
                AddDialogDiskWarningText = string.Empty;
            }
            bool allSelected = AddDialogTorrentFiles.All(f => f.IsSelected);
            bool noneSelected = AddDialogTorrentFiles.All(f => !f.IsSelected);
            if (allSelected)
            {
                AddDialogSelectAllText = "✅ Tümünü Seç";
                AddDialogDeselectAllText = "⬜ Tümünü Bırak";
                AddDialogSelectAllBackground = "#2510B981";
                AddDialogSelectAllBorderBrush = "#10B981";
                AddDialogDeselectAllBackground = "Transparent";
                AddDialogDeselectAllBorderBrush = "#33FFFFFF";
            }
            else if (noneSelected)
            {
                AddDialogSelectAllText = "⬜ Tümünü Seç";
                AddDialogDeselectAllText = "✅ Tümünü Bırak";
                AddDialogSelectAllBackground = "Transparent";
                AddDialogSelectAllBorderBrush = "#33FFFFFF";
                AddDialogDeselectAllBackground = "#25EF4444";
                AddDialogDeselectAllBorderBrush = "#EF4444";
            }
            else
            {
                AddDialogSelectAllText = "⬜ Tümünü Seç";
                AddDialogDeselectAllText = "⬜ Tümünü Bırak";
                AddDialogSelectAllBackground = "Transparent";
                AddDialogSelectAllBorderBrush = "#33FFFFFF";
                AddDialogDeselectAllBackground = "Transparent";
                AddDialogDeselectAllBorderBrush = "#33FFFFFF";
            }
        }
        else
        {
            AddDialogTorrentSelectedSizeText = string.Empty;
            AddDialogHasDiskWarning = false;
            AddDialogDiskWarningText = string.Empty;
            AddDialogSelectAllText = "✅ Tümünü Seç";
            AddDialogDeselectAllText = "⬜ Tümünü Bırak";
            AddDialogSelectAllBackground = "Transparent";
            AddDialogSelectAllBorderBrush = "#33FFFFFF";
            AddDialogDeselectAllBackground = "Transparent";
            AddDialogDeselectAllBorderBrush = "#33FFFFFF";
        }
    }

    [RelayCommand]
    public void SelectAllAddDialogTorrentFiles()
    {
        foreach (var file in AddDialogTorrentFiles)
        {
            file.IsSelected = true;
        }
        UpdateAddDialogDiskSpace();
    }

    [RelayCommand]
    public void DeselectAllAddDialogTorrentFiles()
    {
        foreach (var file in AddDialogTorrentFiles)
        {
            file.IsSelected = false;
        }
        UpdateAddDialogDiskSpace();
    }

    [RelayCommand]
    public void CancelAddDownload()
    {
        IsAddDialogOpen = false;
        ResetAddDialogState();
        AddDialogUrl = string.Empty;
        AddDialogTitle = string.Empty;
        _ = _downloadManager.CleanUnattachedTorrentManagersAsync();
    }
}
