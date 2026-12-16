using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.App.Services;
using FDownloader.App.Views;
using FDownloader.Core.Config;
using FDownloader.Core.Domain;
using FDownloader.Core.Events;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;
using FDownloader.Core.Video;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Ana pencere: indirme listesi, filtreleme, seçim ve motor olayları.
/// Diğer ekran ve özellikler alt ViewModel'lerdedir.
/// </summary>
public partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly DownloadManager _downloadManager;
    private readonly DownloadEventBus _eventBus;
    private readonly ClipboardWatcher _clipboardWatcher;
    private readonly System.Collections.Generic.HashSet<long> _initialCompletedTaskIds = new();

    // ─── Alt ViewModel'ler ──────────────────────────────────────────────────
    public SchedulerViewModel Scheduler { get; }
    public ChecksumViewModel Checksum { get; }
    public RefreshLinkViewModel RefreshLink { get; }
    public TempFilesViewModel TempFiles { get; }
    public SiteGrabberViewModel SiteGrabber { get; }
    public AppearanceViewModel Appearance { get; }
    public SoundViewModel Sound { get; }
    public ColumnsViewModel Columns { get; }
    public RateLimitViewModel RateLimit { get; }
    public SpeedGraphViewModel SpeedGraph { get; }
    public ArchiveViewModel Archive { get; }
    public TorrentPanelViewModel TorrentPanel { get; }
    public UpdateViewModel Update { get; }
    public BrowserExtensionViewModel Extension { get; }
    public FirstRunWizardViewModel Wizard { get; }
    public SettingsViewModel Settings { get; }
    public AddDownloadViewModel AddDownload { get; }
    public FileConflictViewModel FileConflict { get; }
    public DeleteDialogViewModel DeleteDialog { get; }
    public DownloadCommandsViewModel Commands { get; }

    public string WindowTitle => "FDownloader - İndirme Yöneticisi";

    // ─── İndirme Listesi ve Filtreleme ─────────────────────────────────────
    [ObservableProperty] private ObservableCollection<DownloadItemViewModel> _downloads = new();
    [ObservableProperty] private ObservableCollection<DownloadItemViewModel> _filteredDownloads = new();
    [ObservableProperty] private DownloadItemViewModel? _selectedDownload;
    [ObservableProperty] private ObservableCollection<DownloadItemViewModel> _selectedDownloads = new();
    [ObservableProperty] private int _selectedCategoryIndex = 0; // 0: Tümü, 1: İndiriliyor, 2: Tamamlandı, 3: Duraklatıldı, 4: BitTorrent, 5: Video, 6: Müzik, 7: Sıkıştırılmış, 8: Belgeler
    [ObservableProperty] private string _searchQuery = string.Empty;

    // ─── Alt Panel (BitTorrent & IDM detayları) ───────────────────────────
    [ObservableProperty] private int _selectedDetailTabIndex = 0; // 0: Genel, 1: Parçalar, 2: Torrent Eşleri

    // ─── Pano İzleyici ────────────────────────────────────────────────────
    [ObservableProperty] private bool _isClipboardMonitoringEnabled = true;

    // ─── Çoklu Dil Desteği (P6-02: Localization) ──────────────────────────

    /// <summary>Ana ve alt ViewModel'lerin tüm bağlamalarını yeniler.</summary>
    public override void RefreshAllBindings()
    {
        base.RefreshAllBindings();
        ViewModelBase[] children = [Scheduler, Checksum, RefreshLink, TempFiles, SiteGrabber, Appearance, Sound, Columns, RateLimit, SpeedGraph, Archive, TorrentPanel, Update, Extension, Wizard, Settings, AddDownload, FileConflict, DeleteDialog, Commands];
        foreach (var child in children)
        {
            child.RefreshAllBindings();
        }
    }

    public void SetAppLanguage(string langCode)
    {
        Loc.CurrentLanguage = langCode;
        _downloadManager.SetSetting(SettingKeys.Language, langCode);
        foreach (var item in Downloads)
        {
            item.RefreshTranslations();
        }
        Commands.UpdateHybridState();
        UpdateGlobalStats();
        UpdateStatusCountTexts();
        Extension.UpdateExtensionStatus();
        RateLimit.UpdateLimitDisplays();
        RefreshAllBindings();
    }

    // ─── Pencere ve seçim istekleri (View tarafından dinlenir) ─────────────
    public event Action? RequestBringToFront;
    internal void BringToFront() => RequestBringToFront?.Invoke();
    public event Action<DownloadItemViewModel>? RequestSelectItem;
    public event Action? RequestSelectAll;

    // ─── Çıkış Onayı ve Tepsiye Küçültme ───────────────────────────────────
    [ObservableProperty] private bool _isExitConfirmDialogOpen = false;
    [ObservableProperty] private string _exitConfirmMessage = string.Empty;
    public event Action? RequestCloseWindow;
    public event Action? RequestHideToTray;

    private readonly DispatcherTimer _uiUpdateTimer;

    // Alt durum çubuğu sayaçları (hDM stili)
    [ObservableProperty] private int _totalCount = 0;
    [ObservableProperty] private int _completedCount = 0;
    [ObservableProperty] private int _activeCount = 0;
    [ObservableProperty] private int _pausedCount = 0;
    [ObservableProperty] private int _failedCount = 0;
    [ObservableProperty] private string _totalCountText = "";
    [ObservableProperty] private string _completedCountText = "";
    [ObservableProperty] private string _activeStatusCountText = "";
    [ObservableProperty] private string _pausedCountText = "";
    [ObservableProperty] private string _failedCountText = "";

    public MainViewModel(
        DownloadManager downloadManager,
        DownloadEventBus eventBus,
        ClipboardWatcher clipboardWatcher,
        YtDlpMediaService mediaService,
        SiteGrabberService siteGrabberService,
        UpdateService updateService)
    {
        _downloadManager = downloadManager;
        _eventBus = eventBus;
        _clipboardWatcher = clipboardWatcher;
        Scheduler = new SchedulerViewModel(this, downloadManager);
        Checksum = new ChecksumViewModel(this);
        RefreshLink = new RefreshLinkViewModel(this, downloadManager);
        TempFiles = new TempFilesViewModel(this, downloadManager);
        SiteGrabber = new SiteGrabberViewModel(this, downloadManager, siteGrabberService);
        Appearance = new AppearanceViewModel(this, downloadManager);
        Sound = new SoundViewModel(downloadManager);
        Columns = new ColumnsViewModel();
        RateLimit = new RateLimitViewModel(downloadManager);
        SpeedGraph = new SpeedGraphViewModel(this);
        Archive = new ArchiveViewModel(this, downloadManager);
        TorrentPanel = new TorrentPanelViewModel(this, downloadManager);
        Update = new UpdateViewModel(this, updateService);
        Extension = new BrowserExtensionViewModel(this);
        Wizard = new FirstRunWizardViewModel(this, downloadManager);
        Settings = new SettingsViewModel(this, downloadManager);
        AddDownload = new AddDownloadViewModel(this, downloadManager, mediaService);
        FileConflict = new FileConflictViewModel(this);
        DeleteDialog = new DeleteDialogViewModel(this, downloadManager);
        Commands = new DownloadCommandsViewModel(this, downloadManager, clipboardWatcher);

        // Canlı Çoklu Dil (i18n) Olay Dinleyicisi: Dil değiştiğinde tüm UI binding'lerini anında yeniler
        FDownloader.Core.Localization.LocalizationService.Instance.PropertyChanged += (_, _) =>
        {
            foreach (var item in Downloads)
            {
                item.RefreshTranslations();
            }
            Commands.UpdateHybridState();
            UpdateGlobalStats();
            RefreshAllBindings();
        };

        // UI Performans Zamanlayıcısı: Global istatistikleri ve sparkline grafiğini saniyede 2 kez (500ms) düzenli günceller
        _uiUpdateTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };

        _uiUpdateTimer.Tick += (_, _) => UpdateGlobalStats();
        _uiUpdateTimer.Start();

        _clipboardWatcher.IsEnabled = true;

        Scheduler.InitializeScheduler();

        Scheduler.InitializeScheduler();

        var defaultDownloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        var savedLang = _downloadManager.GetSetting(SettingKeys.Language);
        if (!string.IsNullOrWhiteSpace(savedLang))
        {
            Loc.CurrentLanguage = savedLang;
        }
        else
        {
            // İlk açılışta sistem dilini otomatik algıla
            Loc.CurrentLanguage = FDownloader.Core.Localization.LocalizationService.DetectSystemLanguage();
        }

        var savedSaveDir = _downloadManager.GetSetting(SettingKeys.DefaultSaveDirectory);
        if (!string.IsNullOrWhiteSpace(savedSaveDir) && Directory.Exists(savedSaveDir))
        {
            defaultDownloads = savedSaveDir;
        }
        AddDownload.AddDialogSavePath = defaultDownloads;
        Settings.SettingsDefaultSaveDirectory = defaultDownloads;
        Appearance.LoadAppearanceSettings();
        Sound.LoadSoundSettings();
        SpeedGraph.InitializeSpeedHistory();
        Commands.UpdateHybridState();
        RateLimit.UpdateLimitDisplays();
        SpeedGraph.UpdateDiskSpace();
        SubscribeToEvents();
        LoadExistingTasks();
        _ = Update.CheckForUpdatesSilentlyAsync();
        Settings.LoadSettings();
        Archive.LoadSavedArchivePasswords();
        RateLimit.LoadLimitSettings();

        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.TurboMp3Mode), out var bTurbo))
            AddDownload.IsTurboMp3ModeEnabled = bTurbo;

        RateLimit.UpdateLimitDisplays();

        // P6-01: İlk Açılış Sihirbazı kontrolü (UI thread üzerinde pencere ve bağlam yüklendikten hemen sonra tetikle)
        Dispatcher.UIThread.Post(Wizard.LoadFirstRunWizardState);
    }

    private void SubscribeToEvents()
    {
        // 1. Sunucu Probe tamamlandı (Dosya adı ve boyut güncellenir)
        _eventBus.Subscribe<ProbeCompletedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.FileName = e.FileName;
                    if (item.Category == DownloadCategory.Other)
                    {
                        item.Category = DownloadCategoryExtensions.FromFileName(e.FileName);
                    }
                    if (e.TotalBytes > 0) item.TotalBytes = e.TotalBytes;
                    ApplyFilter();
                }
            });
        });
        // 2. Görev Başlatıldı (Durum 'İndiriliyor'a geçer)
        _eventBus.Subscribe<TaskStartedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.Status = DownloadStatus.Downloading;
                    ApplyFilter();
                    UpdateGlobalStats();
                    Commands.UpdateHybridState();
                }
            });
        });
        // 3. Canlı İlerleme Güncellemesi
        _eventBus.Subscribe<ProgressUpdatedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    if (item.Status is DownloadStatus.Paused or DownloadStatus.Completed or DownloadStatus.Cancelled or DownloadStatus.Failed)
                    {
                        return;
                    }
                    item.Status = DownloadStatus.Downloading;
                    item.DownloadedBytes = e.DownloadedBytes;
                    if (SelectedDownload == item) OnPropertyChanged(nameof(DetailSelectedDownloadedSize));
                    if (e.TotalBytes > 0) item.TotalBytes = e.TotalBytes;
                    item.ProgressPercent = e.ProgressPercent;
                    item.SpeedBytesPerSecond = e.SpeedBytesPerSecond;
                    item.EtaDisplay = e.Eta.HasValue ? FormatEta(e.Eta.Value) : "-";
                    // Hız sıfıra düştü ve bir süre düzelmedi kontrolü
                    if (item.Status == DownloadStatus.Downloading)
                    {
                        // Torrent henüz meta verisi arama aşamasındaysa hız 0 olması doğaldır, bağlantı koptu sayılmaz
                        bool isTorrentSearchingMetadata = item.IsTorrent && (item.TotalBytes == 0 || item.IsTorrentMetaSearching);
                        if (e.SpeedBytesPerSecond <= 0)
                        {
                            if (!isTorrentSearchingMetadata)
                            {
                                item.ConsecutiveZeroSpeedCount++;
                                // Yaklaşık 6-7 saniye boyunca veri akışı durduysa
                                if (item.ConsecutiveZeroSpeedCount >= 16 && !item.IsStalled)
                                {
                                    item.IsStalled = true;
                                    SoundPlayerService.PlayWarning();
                                }
                            }
                        }
                        else
                        {
                            item.ConsecutiveZeroSpeedCount = 0;
                            if (item.IsStalled)
                            {
                                item.IsStalled = false;
                            }
                        }
                    }
                    if (e.Segments.Count > 0)
                    {
                        item.SegmentProgresses = e.Segments.Select(s =>
                        {
                            var total = s.EndByte - s.StartByte + 1;
                            return total > 0 ? (double)s.DownloadedBytes / total : 0.0;
                        }).ToList();
                    }
                    if (item.IsTorrent)
                    {
                        var details = _downloadManager.GetTorrentDetails(e.TaskId);
                        if (details != null)
                        {
                            item.SeedsCount = details.Seeds;
                            item.LeechesCount = details.Leeches;
                            item.UploadSpeedBytesPerSecond = details.UploadSpeed;
                            item.IsSeeding = details.State.Contains("Seed", StringComparison.OrdinalIgnoreCase);
                            if (SelectedDownload?.Id == e.TaskId)
                            {
                                TorrentPanel.CurrentTorrentDetails = details;
                            }
                        }
                    }
                }
            });
        });
        // 3.5. Görev Adı / Dosya Adı Güncellendi
        _eventBus.Subscribe<TaskRenamedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null && !string.IsNullOrWhiteSpace(e.NewName))
                {
                    item.FileName = e.NewName;
                    ApplyFilter();
                }
            });
        });

        _eventBus.Subscribe<TaskCompletedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                bool wasAlreadyCompleted = (item != null && item.Status == DownloadStatus.Completed) || _initialCompletedTaskIds.Contains(e.TaskId);

                if (item != null)
                {
                    item.Status = DownloadStatus.Completed;
                    item.ProgressPercent = 100.0;
                    item.SpeedBytesPerSecond = 0;
                    item.EtaDisplay = "Tamamlandı";
                    item.LastErrorMessage = null;
                    item.IsStalled = false;
                    item.SavePath = e.FilePath;

                    // Streaming indirmelerde TotalBytes -1 olabilir; gerçek boyutu yaz
                    if (e.TotalBytes > 0) item.TotalBytes = e.TotalBytes;

                    if (!string.IsNullOrEmpty(e.FilePath) && (File.Exists(e.FilePath) || Directory.Exists(e.FilePath)))
                    {
                        var name = Path.GetFileName(e.FilePath);
                        if (!string.IsNullOrWhiteSpace(name)) item.FileName = name;
                    }

                    ApplyFilter();
                }

                UpdateGlobalStats();
                Commands.UpdateHybridState();
                SpeedGraph.UpdateDiskSpace();

                // Eğer görev zaten önceden tamamlanmış olarak yüklenmişse (açılış restore veya eski indirme) bildirim, ses ve oto-çıkarma tetikleme
                if (wasAlreadyCompleted)
                {
                    return;
                }

                // 🔔 İndirme Tamamlandı Bildirimi ve Ses (Sağ Alt Köşe)
                ShowCompletionNotification(item?.FileName ?? "Dosya", e.FilePath);

                // 🌊 Torrent Dosyası İndirildiğinde Kullanıcıya Dosya Listesini Aç
                if (!string.IsNullOrEmpty(e.FilePath) && e.FilePath.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase) && File.Exists(e.FilePath))
                {
                    Dispatcher.UIThread.Post(async () =>
                    {
                        try
                        {
                            BringToFront();
                            await AddDownload.HandleDroppedFileOrUrlAsync(e.FilePath);
                        }
                        catch { }
                    });
                }

                // 📦 Otomatik Arşiv Çıkarma (Auto-Extract)
                if (Settings.AutoExtractArchives && !string.IsNullOrEmpty(e.FilePath) && ArchiveExtractorService.IsFirstVolumeOrStandalone(e.FilePath))
                {
                    Archive.StartAutoExtract(e.FilePath);
                }
            });
        });
        // 5. Görev Duraklatıldı
        _eventBus.Subscribe<TaskPausedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.Status = DownloadStatus.Paused;
                    item.SpeedBytesPerSecond = 0;
                    item.PushSpeedBar(0);
                    item.EtaDisplay = "Duraklatıldı";
                    ApplyFilter();
                }
                UpdateGlobalStats();
                Commands.UpdateHybridState();
            });
        });
        // Görev Devam Ettirildi (Torrent veya HTTP duraklatıldıktan sonra devam edince)
        _eventBus.Subscribe<TaskResumedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.Status = DownloadStatus.Downloading;
                    ApplyFilter();
                    UpdateGlobalStats();
                    Commands.UpdateHybridState();
                }
            });
        });
        // 6. Görev Başarısız (Bağlantı koptu / Hata)
        _eventBus.Subscribe<TaskFailedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.Status = DownloadStatus.Failed;
                    item.IsStalled = true;
                    item.LastErrorMessage = e.Reason;
                    item.SpeedBytesPerSecond = 0;
                    item.EtaDisplay = "-";
                    if (SelectedDownload == item)
                    {
                        OnPropertyChanged(nameof(DetailSelectedLastError));
                        OnPropertyChanged(nameof(DetailLastErrorForeground));
                    }
                    ApplyFilter();
                    SoundPlayerService.PlayWarning();
                }
                UpdateGlobalStats();
                Commands.UpdateHybridState();
            });
        });
        // 6.5. Görev Yeniden Bağlanma / Deneme (Auto-retry)
        _eventBus.Subscribe<TaskRetryingEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.Status = DownloadStatus.Retrying;
                    item.IsStalled = false;
                    item.EtaDisplay = $"Tekrar deneniyor ({e.AttemptNumber}. deneme, {(int)e.Delay.TotalSeconds}sn)";
                    ApplyFilter();
                }
                UpdateGlobalStats();
                Commands.UpdateHybridState();
            });
        });
        // 7. Pano algılama olayı (ClipGrab / IDM tarzı)
        _eventBus.Subscribe<ClipboardUrlDetectedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!SiteGrabber.IsSiteGrabberDialogOpen && !Settings.IsSettingsDialogOpen)
                {
                    BringToFront();
                    if (!AddDownload.IsAddDialogOpen || !string.Equals(AddDownload.AddDialogUrl, e.Url, StringComparison.OrdinalIgnoreCase))
                    {
                        AddDownload.OpenAddDialogWithUrl(e.Url, e.UrlType);
                    }
                }
            });
        });
        // 8. Tarayıcı eklentisi algılama olayı (Port 9666 Köprüsü)
        _eventBus.Subscribe<BrowserDownloadCapturedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                BringToFront();
                AddDownload.OpenAddDialogForBrowserCapture(e.Url, e.FileName, e.Referrer, e.Cookies, e.UserAgent, e.FileBase64);
            });
        });

        _eventBus.Subscribe<BrowserBatchDownloadCapturedEvent>(async e =>
        {
            if (e.Items == null || e.Items.Count == 0) return;

            await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                BringToFront();

                if (e.Items.Count == 1)
                {
                    var single = e.Items[0];
                    AddDownload.OpenAddDialogForBrowserCapture(single.Url, single.FileName, single.Referrer, single.Cookies, single.UserAgent, single.FileBase64);
                    return;
                }

                int addedCount = 0;
                var defaultDir = !string.IsNullOrWhiteSpace(AddDownload.AddDialogSavePath)
                    ? AddDownload.AddDialogSavePath
                    : (!string.IsNullOrWhiteSpace(Settings.SettingsDefaultSaveDirectory)
                        ? Settings.SettingsDefaultSaveDirectory
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));

                foreach (var item in e.Items)
                {
                    if (string.IsNullOrWhiteSpace(item.Url)) continue;
                    var cleanUrl = item.Url.Trim();
                    var fileName = !string.IsNullOrWhiteSpace(item.FileName)
                        ? item.FileName
                        : Path.GetFileName(cleanUrl.Split('?')[0].Trim('\"', '\''));
                    if (string.IsNullOrWhiteSpace(fileName) || fileName.Length < 3)
                    {
                        fileName = "download_" + Guid.NewGuid().ToString("N")[..6];
                    }

                    var req = new PendingDownloadRequest
                    {
                        Url = cleanUrl,
                        SaveDir = defaultDir,
                        FileName = fileName,
                        Referrer = item.Referrer,
                        Cookies = item.Cookies,
                        UserAgent = item.UserAgent,
                        IsMedia = YtDlpMediaService.IsMediaUrl(cleanUrl),
                        IsTorrent = cleanUrl.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase) || cleanUrl.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase),
                        FileBase64 = item.FileBase64
                    };

                    await AddDownload.ExecutePendingDownloadAsync(req, overwriteExisting: false);
                    addedCount++;
                }

                ShowNotification("📑 Toplu İndirme Eklendi", $"{addedCount} adet dosya (PDF/Belge vb.) indirme listesine eklendi ve başlatıldı.", null, "✓", CompletionSound.Notify);
            });
        });
        // 8.1. Tarayıcı eklentisi canlılık ve sürüm bildirimi (Heartbeat)
        _eventBus.Subscribe<BrowserExtensionHeartbeatEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                Extension.OnExtensionHeartbeat(e);
            });
        });
        // 9. BitTorrent Meta Verisi İndi (Dosya listesi ve boyutu hazır)
        _eventBus.Subscribe<TorrentMetadataLoadedEvent>(e =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                var item = Downloads.FirstOrDefault(d => d.Id == e.TaskId);
                if (item != null)
                {
                    item.TotalBytes = e.TotalBytes;
                    if (!string.IsNullOrWhiteSpace(e.Name))
                    {
                        item.FileName = e.Name;
                    }
                }
                if (SelectedDownload?.Id == e.TaskId)
                {
                    TorrentPanel.CurrentTorrentDetails = _downloadManager.GetTorrentDetails(e.TaskId);
                }
                UpdateGlobalStats();
            });
        });
    }

    internal void ShowNotification(string title, string message, string? filePath, string icon = "✓", CompletionSound sound = CompletionSound.Notify, bool isArchive = false)
    {
        try
        {
            var toast = new ToastNotificationWindow(title, message, filePath, icon, sound, isArchive);
            toast.Show();
        }
        catch { }
    }

    private void ShowCompletionNotification(string fileName, string? filePath)
    {
        ShowNotification("İndirme Tamamlandı!", fileName, filePath, "✓", Sound.CurrentSound, false);
    }

    private void LoadExistingTasks()
    {
        Downloads.Clear();
        foreach (var task in _downloadManager.Tasks)
        {
            if (task.Status == DownloadStatus.Completed)
            {
                _initialCompletedTaskIds.Add(task.Id);
            }
            var fileName = string.IsNullOrWhiteSpace(task.FileName) ? task.Name : task.FileName;
            var cat = task.Category;
            if (cat == DownloadCategory.Other)
            {
                cat = DownloadCategoryExtensions.FromFileName(fileName);
            }
            var savePath = task.FinalFilePath;
            var totalBytes = task.TotalBytes;
            var downloadedBytes = task.DownloadedBytes;
            if (task.Status == DownloadStatus.Completed)
            {
                if (!string.IsNullOrEmpty(savePath) && File.Exists(savePath))
                {
                    var len = new FileInfo(savePath).Length;
                    if (len > 0)
                    {
                        totalBytes = len;
                        downloadedBytes = len;
                    }
                }
                else if (totalBytes > 0 && downloadedBytes <= 0)
                {
                    downloadedBytes = totalBytes;
                }
            }
            Downloads.Add(new DownloadItemViewModel
            {
                Id = task.Id,
                FileName = fileName,
                OriginalUrl = task.OriginalUrl,
                TotalBytes = totalBytes,
                DownloadedBytes = downloadedBytes,
                ProgressPercent = task.Status == DownloadStatus.Completed ? 100.0 : task.ProgressPercent,
                Status = task.Status,
                Category = cat,
                CreatedAt = task.CreatedAt,
                SavePath = savePath
            });
        }
        ApplyFilter();
        UpdateGlobalStats();
    }

    partial void OnSelectedCategoryIndexChanged(int value) => ApplyFilter();
    partial void OnSearchQueryChanged(string value) => ApplyFilter();
    private static bool IsItemInCategory(DownloadItemViewModel d, int categoryIndex) => categoryIndex switch
    {
        1 => d.IsActive,
        2 => d.IsCompleted,
        3 => d.Status == DownloadStatus.Paused,
        4 => d.IsTorrent,
        5 => d.Category == DownloadCategory.Video,
        6 => d.Category == DownloadCategory.Music,
        7 => d.Category == DownloadCategory.Archive,
        8 => d.Category == DownloadCategory.Document,
        _ => true
    };

    internal void ApplyFilter()
    {
        var query = SearchQuery?.Trim().ToLowerInvariant();
        var items = Downloads.AsEnumerable();
        if (!string.IsNullOrEmpty(query))
        {
            items = items.Where(d => d.FileName.ToLowerInvariant().Contains(query) ||
                                     d.OriginalUrl.ToLowerInvariant().Contains(query));
        }
        items = SelectedCategoryIndex switch
        {
            1 => items.Where(d => d.IsActive),
            2 => items.Where(d => d.IsCompleted),
            3 => items.Where(d => d.Status == DownloadStatus.Paused),
            4 => items.Where(d => d.IsTorrent),
            5 => items.Where(d => d.Category == DownloadCategory.Video),
            6 => items.Where(d => d.Category == DownloadCategory.Music),
            7 => items.Where(d => d.Category == DownloadCategory.Archive),
            8 => items.Where(d => d.Category == DownloadCategory.Document),
            _ => items // 0: Tümü
        };
        // Eğer seçili kategoride (örn. Torrent veya İndiriliyor) hiç öğe kalmadıysa ama listede başka dosyalar varsa 'Tümü'ne dön
        if (SelectedCategoryIndex > 0 && Downloads.Count > 0 && !Downloads.Any(d => IsItemInCategory(d, SelectedCategoryIndex)))
        {
            _selectedCategoryIndex = 0;
            OnPropertyChanged(nameof(SelectedCategoryIndex));
            items = Downloads.AsEnumerable();
            if (!string.IsNullOrEmpty(query))
            {
                items = items.Where(d => d.FileName.ToLowerInvariant().Contains(query) ||
                                         d.OriginalUrl.ToLowerInvariant().Contains(query));
            }
        }

        var targetList = items.ToList();
        FilteredDownloads.Clear();
        foreach (var itm in targetList)
        {
            FilteredDownloads.Add(itm);
        }

        // Sayaçları güncelle

        TotalCount = Downloads.Count;

        CompletedCount = Downloads.Count(d => d.IsCompleted);

        ActiveCount = Downloads.Count(d => d.IsActive);

        PausedCount = Downloads.Count(d => d.Status == DownloadStatus.Paused);

        FailedCount = Downloads.Count(d => d.IsFailed);

        UpdateStatusCountTexts();
    }

    private void UpdateStatusCountTexts()
    {
        TotalCountText = string.Format(Loc["Status.Total"], TotalCount);
        CompletedCountText = string.Format(Loc["Status.Completed"], CompletedCount);
        ActiveStatusCountText = string.Format(Loc["Status.Active"], ActiveCount);
        PausedCountText = string.Format(Loc["Status.Paused"], PausedCount);
        FailedCountText = string.Format(Loc["Status.Failed"], FailedCount);
    }

    public string DetailSelectedFileName => SelectedDownload != null ? SelectedDownload.FileName : Loc["Detail.NoItemSelected"];
    public string DetailSelectedSavePath => SelectedDownload != null ? SelectedDownload.SavePath : "-";
    public string DetailSelectedSourceUrl => SelectedDownload != null ? SelectedDownload.OriginalUrl : "-";
    public string DetailSelectedDownloadedSize => SelectedDownload != null ? SelectedDownload.DownloadedBytesDisplay : "0 B";
    public string DetailSelectedLastError => SelectedDownload != null ? (!string.IsNullOrWhiteSpace(SelectedDownload.LastErrorMessage) ? SelectedDownload.LastErrorMessage : Loc["Detail.NoError"]) : Loc["Detail.NoError"];
    public string DetailLastErrorForeground => (SelectedDownload != null && !string.IsNullOrWhiteSpace(SelectedDownload.LastErrorMessage)) ? "#EF4444" : "#10B981";

    [RelayCommand]
    public void OpenLogFile() => FDownloader.Core.Logging.AppFileLoggerProvider.OpenLogFile();

    [RelayCommand]
    public void OpenLogFolder() => FDownloader.Core.Logging.AppFileLoggerProvider.OpenLogFolder();

    [RelayCommand]
    public void CopyRecentLogs()
    {
        var logs = string.Join(Environment.NewLine, FDownloader.Core.Logging.AppFileLoggerProvider.RecentLogs);
        if (string.IsNullOrWhiteSpace(logs)) logs = "Kayıtlı log bulunamadı / No logs found.";
        ClipboardWatcher.SetWindowsClipboardText(logs);
    }

    public string RecentLogsText
    {
        get
        {
            var logs = FDownloader.Core.Logging.AppFileLoggerProvider.RecentLogs;
            if (logs.Count == 0) return "Henüz sistem hatası veya log kaydı yok / No log records yet.";
            return string.Join(Environment.NewLine, logs.TakeLast(25));
        }
    }

    partial void OnSelectedDownloadChanged(DownloadItemViewModel? value)
    {
        OnPropertyChanged(nameof(DetailSelectedSourceUrl));
        OnPropertyChanged(nameof(DetailSelectedDownloadedSize));
        if (value != null)
        {
            if (value.IsTorrent)
            {
                TorrentPanel.CurrentTorrentDetails = _downloadManager.GetTorrentDetails(value.Id);
            }
            else
            {
                TorrentPanel.CurrentTorrentDetails = null;
            }
            OnPropertyChanged(nameof(DetailSelectedFileName));
            OnPropertyChanged(nameof(DetailSelectedSavePath));
            OnPropertyChanged(nameof(DetailSelectedLastError));
            OnPropertyChanged(nameof(DetailLastErrorForeground));
        }
        else
        {
            TorrentPanel.CurrentTorrentDetails = null;
        }
        SpeedGraph.RefreshSpeedGraph();
        Commands.UpdateHybridState();
    }

    /// <summary>
    /// UI ListBox seçimini senkronize eder. Tek tıkla sadece o indirmeyi, çoklu seçimde seçilenleri hatasız bağlar.
    /// </summary>
    public void SyncSelectedItems(System.Collections.IList? selectedItems)
    {
        var currentList = selectedItems?.OfType<DownloadItemViewModel>().ToList() ?? new List<DownloadItemViewModel>();
        // 1. SelectedDownloads koleksiyonunu güncelle
        SelectedDownloads.Clear();
        foreach (var item in currentList)
        {
            SelectedDownloads.Add(item);
        }
        // 2. Her bir ViewModel üzerindeki IsSelected bayrağını güncelle
        var selectedSet = new HashSet<long>(currentList.Select(x => x.Id));
        foreach (var item in Downloads)
        {
            item.IsSelected = selectedSet.Contains(item.Id);
        }
        // 3. Tekil seçim mi yoksa çoklu seçim mi?
        if (currentList.Count == 1)
        {
            SelectedDownload = currentList[0];
            TorrentPanel.CurrentTorrentDetails = SelectedDownload.IsTorrent ? _downloadManager.GetTorrentDetails(SelectedDownload.Id) : null;
        }
        else if (currentList.Count > 1)
        {
            SelectedDownload = currentList.Last();
            TorrentPanel.CurrentTorrentDetails = null;
        }
        else
        {
            SelectedDownload = null;
            TorrentPanel.CurrentTorrentDetails = null;
        }
        // 4. Canlı hız grafiği başlık ve verilerini yenile
        SpeedGraph.RefreshSpeedGraph();
        Commands.UpdateHybridState();
    }

    /// <summary>
    /// Yeni eklenen indirmeyi seçili hale getirir ve üstteki hız grafiği bölümünde anında gösterir.
    /// </summary>
    public void FocusNewDownload(DownloadItemViewModel newItem)
    {
        SelectedDownloads.Clear();
        SelectedDownloads.Add(newItem);
        foreach (var d in Downloads)
        {
            d.IsSelected = (d == newItem);
        }
        SelectedDownload = newItem;
        TorrentPanel.CurrentTorrentDetails = newItem.IsTorrent ? _downloadManager.GetTorrentDetails(newItem.Id) : null;
        SpeedGraph.RefreshSpeedGraph();
        Commands.UpdateHybridState();
        RequestSelectItem?.Invoke(newItem);
    }

    partial void OnIsClipboardMonitoringEnabledChanged(bool value)
    {
        _clipboardWatcher.IsEnabled = value;
    }

    // ─── Silme Komutları (Delete tuşu / Shift+Delete / Buton) ───────────
    internal List<DownloadItemViewModel> GetEffectiveSelectedList()
    {
        // 1. Öncelik: ListBox'ın o anki gerçek seçili öğeleri
        var selectedList = SelectedDownloads != null && SelectedDownloads.Count > 0
            ? SelectedDownloads.Where(d => Downloads.Contains(d)).DistinctBy(d => d.Id).ToList()
            : new List<DownloadItemViewModel>();
        // 2. Çoklu seçim listesi boşsa ama IsSelected bayrağı açık olanlar varsa
        if (selectedList.Count == 0)
        {
            selectedList = FilteredDownloads.Where(d => d.IsSelected && Downloads.Contains(d)).DistinctBy(d => d.Id).ToList();
        }
        // 3. Hala boşsa ve SelectedDownload tekili seçiliyse
        if (selectedList.Count == 0 && SelectedDownload != null && Downloads.Contains(SelectedDownload))
        {
            selectedList.Add(SelectedDownload);
        }
        return selectedList;
    }

    [RelayCommand]
    public void SelectAll()
    {
        SelectedDownloads.Clear();
        foreach (var item in FilteredDownloads)
        {
            item.IsSelected = true;
            SelectedDownloads.Add(item);
        }
        if (FilteredDownloads.Count > 0)
        {
            SelectedDownload = FilteredDownloads.Last();
        }
        RequestSelectAll?.Invoke();
        SpeedGraph.RefreshSpeedGraph();
        Commands.UpdateHybridState();
    }

    // ─── Komutlar: ⚙️ Ayarlar Modalı ──────────────────────────────────────

    /// <summary>
    /// Aktif indirmeler varken çıkış yapılmak istendiğinde onay sürecini başlatır veya doğrudan pencereyi kapatır.
    /// </summary>
    public bool TryRequestAppExit()
    {
        var activeDownloadsCount = Downloads.Count(d => d.IsActive);
        if (Settings.WarnOnExitWithActiveDownloads && activeDownloadsCount > 0)
        {
            ExitConfirmMessage = string.Format(
                System.Globalization.CultureInfo.CurrentCulture,
                Loc["ExitConfirm.Message"],
                activeDownloadsCount);
            IsExitConfirmDialogOpen = true;
            return false;
        }

        return true;
    }

    [RelayCommand]
    public async Task ConfirmExitApp()
    {
        IsExitConfirmDialogOpen = false;
        await Commands.PauseAllAsync();
        RequestCloseWindow?.Invoke();
    }

    [RelayCommand]
    public void MinimizeToTrayFromExitDialog()
    {
        IsExitConfirmDialogOpen = false;
        RequestHideToTray?.Invoke();
    }

    [RelayCommand]
    public void CancelExitDialog()
    {
        IsExitConfirmDialogOpen = false;
    }

    // ─── Komutlar: Yeni İndirme Ekleme ────────────────────────────────────
    public Func<Task<string?>>? RequestBrowseFolder { get; set; }

    // ─── 11. Gelişmiş Zamanlayıcı Komutları ──────────────────────────────────

    [RelayCommand]
    public void Dispose()
    {
        Scheduler.Dispose();
        GC.SuppressFinalize(this);
    }

    internal void UpdateGlobalStats()
    {
        Extension.UpdateExtensionStatus();
        SpeedGraph.UpdateSpeedStats();
        Commands.UpdateHybridState();
        // P6-07: Aktif indirme durumuna gore Windows uyku modunu yonet
        if (Settings.PreventSleepWhileDownloading && Downloads.Any(d => d.IsActive))
        {
            Services.PowerManagementService.PreventSleep();
        }
        else
        {
            Services.PowerManagementService.AllowSleep();
        }
    }

    private static string FormatEta(TimeSpan eta)
    {
        if (eta.TotalHours >= 1)
            return $"{eta.Hours}s {eta.Minutes}d";
        if (eta.TotalMinutes >= 1)
            return $"{eta.Minutes}d {eta.Seconds}sn";
        return $"{eta.Seconds}sn";
    }
}
