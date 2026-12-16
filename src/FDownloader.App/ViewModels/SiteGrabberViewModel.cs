using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Domain;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Site yakalayıcı: sayfadaki indirilebilir dosyaları tarar ve listeye ekler.
/// </summary>
public partial class SiteGrabberViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;
    private readonly SiteGrabberService _siteGrabberService;

    public SiteGrabberViewModel(MainViewModel main, DownloadManager downloadManager, SiteGrabberService siteGrabberService)
    {
        _main = main;
        _downloadManager = downloadManager;
        _siteGrabberService = siteGrabberService;
    }

    [ObservableProperty] private bool _isSiteGrabberDialogOpen;
    [ObservableProperty] private string _siteGrabberUrl = string.Empty;
    [ObservableProperty] private bool _siteGrabberIsLoading;
    [ObservableProperty] private string _siteGrabberStatusText = string.Empty;
    [ObservableProperty] private ObservableCollection<GrabbedFileItem> _grabbedFiles = new();

    [RelayCommand]
    public void OpenSiteGrabberDialog()
    {
        SiteGrabberUrl = string.Empty;
        SiteGrabberStatusText = "Taranacak web sitesi adresini girin.";
        GrabbedFiles.Clear();
        _main.Appearance.RememberCurrentTheme();
        _main.Settings.SettingsTabIndex = SettingsViewModel.SettingsTabSiteGrabber;
        _main.Settings.IsSettingsDialogOpen = true;
    }

    [RelayCommand]
    public async Task AnalyzeSiteAsync()
    {
        if (string.IsNullOrWhiteSpace(SiteGrabberUrl)) return;
        SiteGrabberIsLoading = true;
        SiteGrabberStatusText = "Sayfa taranıyor ve dosyalar ayıklanıyor...";
        try
        {
            var files = await _siteGrabberService.AnalyzePageAsync(SiteGrabberUrl.Trim());
            GrabbedFiles = new ObservableCollection<GrabbedFileItem>(files);
            SiteGrabberStatusText = $"{files.Count} indirilebilir dosya ve medya bulundu.";
        }
        catch (Exception ex)
        {
            SiteGrabberStatusText = $"Hata: {ex.Message}";
        }
        finally
        {
            SiteGrabberIsLoading = false;
        }
    }

    [RelayCommand]
    public async Task ConfirmGrabbedDownloadsAsync()
    {
        var selected = GrabbedFiles.Where(f => f.IsSelected).ToList();
        if (selected.Count == 0) return;
        var saveDir = _main.Settings.SettingsDefaultSaveDirectory;
        IsSiteGrabberDialogOpen = false;
        DownloadItemViewModel? firstItem = null;
        foreach (var file in selected)
        {
            var safeName = FileNameSanitizer.ResolveConflict(saveDir, file.FileName);
            var task = await _downloadManager.AddHttpDownloadAsync(file.Url, saveDir, segmentCount: 8, fileName: safeName, startImmediately: true);
            var newItem = new DownloadItemViewModel
            {
                Id = task.Id,
                FileName = safeName,
                OriginalUrl = file.Url,
                Category = file.Category,
                Status = DownloadStatus.Connecting,
                CreatedAt = task.CreatedAt,
                SavePath = Path.Combine(saveDir, safeName)
            };
            _main.Downloads.Insert(0, newItem);
            firstItem ??= newItem;
        }
        _main.ApplyFilter();
        _main.UpdateGlobalStats();
        if (firstItem != null)
        {
            _main.FocusNewDownload(firstItem);
        }
    }

    [RelayCommand]
    public void CancelSiteGrabber()
    {
        IsSiteGrabberDialogOpen = false;
    }
}
