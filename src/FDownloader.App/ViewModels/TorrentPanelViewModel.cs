using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Domain;
using FDownloader.Core.Manager;
using FDownloader.Core.Torrent;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Seçili torrentin detayları: dosya öncelikleri, izleyiciler ve torrent komutları.
/// </summary>
public partial class TorrentPanelViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public TorrentPanelViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private TorrentDetails? _currentTorrentDetails;
    [ObservableProperty] private string _torrentDetailsSelectAllText = "✅ Tümünü İndir";
    [ObservableProperty] private string _torrentDetailsDeselectAllText = "⬜ Tümünü Bırak";
    [ObservableProperty] private string _torrentDetailsSelectAllBackground = "Transparent";
    [ObservableProperty] private string _torrentDetailsSelectAllBorderBrush = "#33FFFFFF";
    [ObservableProperty] private string _torrentDetailsDeselectAllBackground = "Transparent";
    [ObservableProperty] private string _torrentDetailsDeselectAllBorderBrush = "#33FFFFFF";

    // İzleyici Ekleme Modalı
    [ObservableProperty] private bool _isAddTrackerDialogOpen = false;

    [ObservableProperty] private string _newTrackerUrlsText = string.Empty;

    [RelayCommand]
    public async Task ToggleTorrentFilePriority(TorrentFileInfo? file)
    {
        if (file == null || _main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent) return;
        bool newDownloadState = !file.IsSelected;
        file.IsSelected = newDownloadState;
        file.Priority = newDownloadState ? "Normal" : "DoNotDownload";
        await _downloadManager.SetTorrentFilePriorityAsync(_main.SelectedDownload.Id, file.Index, newDownloadState);
        CurrentTorrentDetails = _downloadManager.GetTorrentDetails(_main.SelectedDownload.Id);
    }

    [RelayCommand]
    public async Task SelectAllTorrentFiles()
    {
        if (_main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent) return;
        await _downloadManager.SetAllTorrentFilesPriorityAsync(_main.SelectedDownload.Id, true);
        CurrentTorrentDetails = _downloadManager.GetTorrentDetails(_main.SelectedDownload.Id);
    }

    [RelayCommand]
    public async Task DeselectAllTorrentFiles()
    {
        if (_main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent) return;
        await _downloadManager.SetAllTorrentFilesPriorityAsync(_main.SelectedDownload.Id, false);
        CurrentTorrentDetails = _downloadManager.GetTorrentDetails(_main.SelectedDownload.Id);
    }

    partial void OnCurrentTorrentDetailsChanged(TorrentDetails? value)
    {
        UpdateTorrentDetailsSelectionState();
    }

    public void UpdateTorrentDetailsSelectionState()
    {
        if (CurrentTorrentDetails?.Files == null || CurrentTorrentDetails.Files.Count == 0)
        {
            TorrentDetailsSelectAllText = "✅ Tümünü İndir";
            TorrentDetailsDeselectAllText = "⬜ Tümünü Bırak";
            TorrentDetailsSelectAllBackground = "Transparent";
            TorrentDetailsSelectAllBorderBrush = "#33FFFFFF";
            TorrentDetailsDeselectAllBackground = "Transparent";
            TorrentDetailsDeselectAllBorderBrush = "#33FFFFFF";
            return;
        }
        bool allSelected = CurrentTorrentDetails.Files.All(f => f.IsSelected);
        bool noneSelected = CurrentTorrentDetails.Files.All(f => !f.IsSelected);
        if (allSelected)
        {
            TorrentDetailsSelectAllText = "✅ Tümünü İndir";
            TorrentDetailsDeselectAllText = "⬜ Tümünü Bırak";
            TorrentDetailsSelectAllBackground = "#2510B981";
            TorrentDetailsSelectAllBorderBrush = "#10B981";
            TorrentDetailsDeselectAllBackground = "Transparent";
            TorrentDetailsDeselectAllBorderBrush = "#33FFFFFF";
        }
        else if (noneSelected)
        {
            TorrentDetailsSelectAllText = "⬜ Tümünü İndir";
            TorrentDetailsDeselectAllText = "✅ Tümünü Bırak";
            TorrentDetailsSelectAllBackground = "Transparent";
            TorrentDetailsSelectAllBorderBrush = "#33FFFFFF";
            TorrentDetailsDeselectAllBackground = "#25EF4444";
            TorrentDetailsDeselectAllBorderBrush = "#EF4444";
        }
        else
        {
            TorrentDetailsSelectAllText = "⬜ Tümünü İndir";
            TorrentDetailsDeselectAllText = "⬜ Tümünü Bırak";
            TorrentDetailsSelectAllBackground = "Transparent";
            TorrentDetailsSelectAllBorderBrush = "#33FFFFFF";
            TorrentDetailsDeselectAllBackground = "Transparent";
            TorrentDetailsDeselectAllBorderBrush = "#33FFFFFF";
        }
    }

    [RelayCommand]

    public async Task ToggleSequentialDownload(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null || !target.IsTorrent) return;
        var newState = await _downloadManager.ToggleTorrentSequentialDownloadAsync(target.Id);

        target.IsSequentialDownload = newState;
    }

    [RelayCommand]
    public async Task StopTorrentSeeding(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        await _downloadManager.StopTorrentSeedingAsync(target.Id);
        target.IsSeeding = false;
        target.UploadSpeedBytesPerSecond = 0;
        target.Status = DownloadStatus.Completed;
        _main.ShowNotification("🌊 BitTorrent", $"'{target.FileName}' için gönderme (seeding) durduruldu.", null, "⏹️", CompletionSound.Notify);
    }

    [RelayCommand]
    public async Task ForceRecheckTorrent(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null || !target.IsTorrent) return;
        await _downloadManager.ForceRecheckTorrentAsync(target.Id);
        target.Status = DownloadStatus.Verifying;
    }

    [RelayCommand]
    public void OpenAddTrackerDialog()
    {
        if (_main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent) return;
        NewTrackerUrlsText = string.Empty;
        IsAddTrackerDialogOpen = true;
    }

    [RelayCommand]
    public void CancelAddTrackerDialog()
    {
        IsAddTrackerDialogOpen = false;
        NewTrackerUrlsText = string.Empty;
    }

    [RelayCommand]
    public async Task ConfirmAddTrackers()
    {
        IsAddTrackerDialogOpen = false;
        if (_main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent || string.IsNullOrWhiteSpace(NewTrackerUrlsText))
            return;
        var urls = NewTrackerUrlsText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        await _downloadManager.AddTrackersToTorrentAsync(_main.SelectedDownload.Id, urls);
        NewTrackerUrlsText = string.Empty;
        CurrentTorrentDetails = _downloadManager.GetTorrentDetails(_main.SelectedDownload.Id);
    }

    [RelayCommand]
    public async Task ForceReannounceTrackers()
    {
        if (_main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent) return;
        await _downloadManager.ForceReannounceTorrentAsync(_main.SelectedDownload.Id);
    }

    [RelayCommand]
    public async Task SetTorrentFilePriorityLevel(object? parameter)
    {
        if (parameter is not string paramStr || _main.SelectedDownload == null || !_main.SelectedDownload.IsTorrent) return;
        var parts = paramStr.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var index)) return;
        var priority = parts[1] switch
        {
            "DoNotDownload" => MonoTorrent.Priority.DoNotDownload,
            "Low" => MonoTorrent.Priority.Low,
            "High" => MonoTorrent.Priority.High,
            _ => MonoTorrent.Priority.Normal
        };
        await _downloadManager.SetTorrentFilePriorityAsync(_main.SelectedDownload.Id, index, priority);
        CurrentTorrentDetails = _downloadManager.GetTorrentDetails(_main.SelectedDownload.Id);
    }

    [RelayCommand]
    public async Task StartTorrentPayloadAsync(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null || string.IsNullOrWhiteSpace(target.SavePath) || !File.Exists(target.SavePath)) return;

        try
        {
            var saveDir = Path.GetDirectoryName(target.SavePath) ?? _main.Settings.SettingsDefaultSaveDirectory;
            var task = await _downloadManager.AddTorrentDownloadAsync(target.SavePath, saveDir, startImmediately: true);
            var newTorrentVm = DownloadItemViewModel.FromTask(task);
            newTorrentVm.Status = DownloadStatus.Downloading;
            _main.Downloads.Insert(0, newTorrentVm);
            _main.ApplyFilter();
            _main.UpdateGlobalStats();
            _main.ShowNotification("🌊 Torrent Başlatıldı", $"'{task.FileName}' içeriği indirilmeye başlandı.", target.SavePath, "🌊", CompletionSound.Notify);
        }
        catch (Exception ex)
        {
            _main.ShowNotification("Hata", $"Torrent başlatılamadı: {ex.Message}", null, "⚠️", CompletionSound.Notify);
        }
    }
}
