using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Domain;
using FDownloader.Core.Manager;

namespace FDownloader.App.ViewModels;

/// <summary>
/// İndirme adresini yenileme (Link Refresh) diyaloğu.
/// </summary>
public partial class RefreshLinkViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public RefreshLinkViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isRefreshLinkDialogOpen = false;
    [ObservableProperty] private string _refreshLinkOldUrl = string.Empty;
    [ObservableProperty] private string _refreshLinkNewUrl = string.Empty;
    [ObservableProperty] private string _refreshLinkStatusText = string.Empty;
    [ObservableProperty] private bool _refreshLinkIsLoading = false;
    private DownloadItemViewModel? _targetRefreshItem;

    [RelayCommand]
    public void OpenRefreshLinkDialog(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;

        _targetRefreshItem = target;
        RefreshLinkOldUrl = target.OriginalUrl;
        RefreshLinkNewUrl = string.Empty;
        RefreshLinkStatusText = "Tarayıcıdan aldığınız yeni / taze indirme bağlantısını yapıştırın:";
        RefreshLinkIsLoading = false;
        IsRefreshLinkDialogOpen = true;
    }

    [RelayCommand]
    public async Task ConfirmRefreshLinkAsync()
    {
        if (_targetRefreshItem == null || string.IsNullOrWhiteSpace(RefreshLinkNewUrl))
        {
            RefreshLinkStatusText = "Lütfen geçerli bir URL girin.";
            return;
        }

        var newUrl = RefreshLinkNewUrl.Trim();
        RefreshLinkIsLoading = true;
        RefreshLinkStatusText = "Yeni bağlantı doğrulanıyor ve indirme güncelleniyor...";

        try
        {
            _targetRefreshItem.OriginalUrl = newUrl;
            await _downloadManager.UpdateTaskUrlAsync(_targetRefreshItem.Id, newUrl, resumeImmediately: true);
            _targetRefreshItem.Status = DownloadStatus.Connecting;
            _targetRefreshItem.IsStalled = false;

            IsRefreshLinkDialogOpen = false;
            _main.ShowNotification("🔄 Link Yenilendi", $"'{_targetRefreshItem.FileName}' yeni bağlantı ile kaldığı yerden devam ediyor.", null, "🔄", CompletionSound.Notify);
        }
        catch (Exception ex)
        {
            RefreshLinkStatusText = $"Hata: {ex.Message}";
        }
        finally
        {
            RefreshLinkIsLoading = false;
        }
    }

    [RelayCommand]
    public void CancelRefreshLinkDialog()
    {
        _targetRefreshItem = null;
        IsRefreshLinkDialogOpen = false;
    }
}
