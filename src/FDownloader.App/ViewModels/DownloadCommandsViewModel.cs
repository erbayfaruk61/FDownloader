using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Domain;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// İndirme listesi komutları: başlatma, duraklatma, yeniden başlatma, dosya/klasör açma.
/// </summary>
public partial class DownloadCommandsViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;
    private readonly ClipboardWatcher _clipboardWatcher;

    public DownloadCommandsViewModel(MainViewModel main, DownloadManager downloadManager, ClipboardWatcher clipboardWatcher)
    {
        _main = main;
        _downloadManager = downloadManager;
        _clipboardWatcher = clipboardWatcher;
    }

    [ObservableProperty] private string _selectedHybridIcon = "▶";
    [ObservableProperty] private string _selectedHybridText = "Başlat";
    [ObservableProperty] private string _selectedHybridTooltip = "Seçili İndirmeyi Başlat / Devam Et";
    [ObservableProperty] private string _selectedHybridColor = "#10B981";

    [RelayCommand]
    public async Task StartAllAsync()
    {
        // Hatalı ve iptal edilmiş indirmeler "bekleyen" değildir; onları kullanıcı tek tek yeniden başlatır
        var waiting = _main.Downloads.Where(d => d.Status is DownloadStatus.Paused or DownloadStatus.Queued).ToList();
        foreach (var item in waiting)
        {
            item.Status = DownloadStatus.Connecting;
            await _downloadManager.StartOrResumeTaskAsync(item.Id);
        }
    }

    [RelayCommand]
    public async Task PauseAllAsync()
    {
        var running = _main.Downloads.Where(d => d.IsActive).ToList();
        foreach (var item in running)
        {
            item.Status = DownloadStatus.Paused;
            await _downloadManager.PauseTaskAsync(item.Id);
        }
    }

    [RelayCommand]
    public async Task StartItemAsync(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        target.IsStalled = false;
        target.ConsecutiveZeroSpeedCount = 0;
        target.Status = DownloadStatus.Connecting;
        await _downloadManager.StartOrResumeTaskAsync(target.Id);
    }

    [RelayCommand]
    public async Task PauseItemAsync(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        target.Status = DownloadStatus.Paused;
        await _downloadManager.PauseTaskAsync(target.Id);
    }

    [RelayCommand]
    public async Task StartSelectedAsync()
    {
        var selectedList = _main.FilteredDownloads.Where(d => d.IsSelected).ToList();
        if (selectedList.Count > 0)
        {
            foreach (var item in selectedList)
            {
                item.Status = DownloadStatus.Connecting;
                await _downloadManager.StartOrResumeTaskAsync(item.Id);
            }
        }
        else if (_main.SelectedDownload != null)
        {
            await StartItemAsync(_main.SelectedDownload);
        }
    }

    [RelayCommand]
    public async Task PauseSelectedAsync()
    {
        var selectedList = _main.FilteredDownloads.Where(d => d.IsSelected).ToList();
        if (selectedList.Count > 0)
        {
            foreach (var item in selectedList)
            {
                item.Status = DownloadStatus.Paused;
                await _downloadManager.PauseTaskAsync(item.Id);
            }
        }
        else if (_main.SelectedDownload != null)
        {
            await PauseItemAsync(_main.SelectedDownload);
        }
    }

    [RelayCommand]
    public async Task RestartItemAsync(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        target.DownloadedBytes = 0;
        target.ProgressPercent = 0;
        target.IsStalled = false;
        target.ConsecutiveZeroSpeedCount = 0;
        target.Status = DownloadStatus.Connecting;
        await _downloadManager.RestartTaskAsync(target.Id);
    }

    [RelayCommand]
    public async Task RestartSelectedAsync()
    {
        var selectedList = _main.FilteredDownloads.Where(d => d.IsSelected).ToList();
        if (selectedList.Count > 0)
        {
            foreach (var item in selectedList)
            {
                await RestartItemAsync(item);
            }
        }
        else if (_main.SelectedDownload != null)
        {
            await RestartItemAsync(_main.SelectedDownload);
        }
    }

    [RelayCommand]
    public async Task ToggleItemStartPauseAsync(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        if (target.IsActive)
        {
            await PauseItemAsync(target);
        }
        else
        {
            await StartItemAsync(target);
        }
        UpdateHybridState();
    }

    [RelayCommand]
    public async Task ToggleStartPauseSelectedAsync()
    {
        var selectedList = _main.GetEffectiveSelectedList();
        if (selectedList.Count > 0)
        {
            bool hasActive = selectedList.Any(d => d.IsActive && !d.IsStalled);
            if (hasActive)
            {
                foreach (var item in selectedList.Where(d => d.IsActive && !d.IsStalled))
                {
                    item.Status = DownloadStatus.Paused;
                    await _downloadManager.PauseTaskAsync(item.Id);
                }
            }
            else
            {
                foreach (var item in selectedList.Where(d => !d.IsActive || d.IsStalled))
                {
                    item.IsStalled = false;
                    item.ConsecutiveZeroSpeedCount = 0;
                    item.Status = DownloadStatus.Connecting;
                    await _downloadManager.StartOrResumeTaskAsync(item.Id);
                }
            }
        }
        else if (_main.SelectedDownload != null)
        {
            await ToggleItemStartPauseAsync(_main.SelectedDownload);
        }
        else if (_main.Downloads.Count > 0)
        {
            var candidate = _main.Downloads.Any(d => d.IsActive && !d.IsStalled) ? (_main.Downloads.FirstOrDefault(d => d.IsActive && !d.IsStalled) ?? _main.Downloads[0]) : (_main.Downloads.FirstOrDefault(d => d.Status is DownloadStatus.Queued or DownloadStatus.Paused or DownloadStatus.Failed) ?? _main.Downloads[0]);
            _main.SelectedDownload = candidate;
            await ToggleItemStartPauseAsync(candidate);
        }
        else
        {
            if (_main.Downloads.Any(d => d.IsActive))
            {
                await PauseAllAsync();
            }
            else
            {
                await StartAllAsync();
            }
        }
        UpdateHybridState();
    }

    public void UpdateHybridState()
    {
        var selectedList = _main.GetEffectiveSelectedList();
        if (selectedList.Count == 1)
        {
            var item = selectedList[0];
            SelectedHybridIcon = item.HybridActionIcon;
            SelectedHybridText = item.HybridActionText;
            SelectedHybridTooltip = item.HybridActionTooltip;
            SelectedHybridColor = item.HybridActionColor;
        }
        else if (selectedList.Count > 1)
        {
            bool hasActive = selectedList.Any(d => d.IsActive);
            if (hasActive)
            {
                SelectedHybridIcon = "⏸";
                SelectedHybridText = Loc["Toolbar.PauseSelected"];
                SelectedHybridTooltip = $"⏸ {Loc["Toolbar.PauseSelected"]} ({selectedList.Count})";
                SelectedHybridColor = "#F59E0B";
            }
            else
            {
                SelectedHybridIcon = "▶";
                SelectedHybridText = Loc["Toolbar.StartSelected"];
                SelectedHybridTooltip = $"▶ {Loc["Toolbar.StartSelected"]} ({selectedList.Count})";
                SelectedHybridColor = "#10B981";
            }
        }
        else
        {
            bool anyActive = _main.Downloads.Any(d => d.IsActive);
            if (anyActive)
            {
                SelectedHybridIcon = "⏸";
                SelectedHybridText = Loc["Common.Pause"];
                SelectedHybridTooltip = $"⏸ {Loc["Common.Pause"]}";
                SelectedHybridColor = "#F59E0B";
            }
            else
            {
                SelectedHybridIcon = "▶";
                SelectedHybridText = Loc["Toolbar.StartShort"];
                SelectedHybridTooltip = $"▶ {Loc["Toolbar.StartShort"]}";
                SelectedHybridColor = "#10B981";
            }
        }
    }

    [RelayCommand]
    public async Task ClearCompletedAsync()
    {
        var completedList = _main.Downloads.Where(d => d.IsCompleted).ToList();
        if (completedList.Count == 0) return;
        foreach (var item in completedList)
        {
            await _downloadManager.RemoveTaskAsync(item.Id, deleteFile: false);
            _main.Downloads.Remove(item);
            _main.SelectedDownloads.Remove(item);
        }
        if (_main.SelectedDownload != null && (completedList.Contains(_main.SelectedDownload) || !_main.Downloads.Contains(_main.SelectedDownload)))
        {
            _main.SelectedDownload = null;
        }
        if (_main.SelectedDownloads.Count == 0)
        {
            _main.SelectedDownload = null;
        }
        else if (_main.SelectedDownloads.Count == 1)
        {
            _main.SelectedDownload = _main.SelectedDownloads[0];
        }
        _main.TorrentPanel.CurrentTorrentDetails = _main.SelectedDownload != null && _main.SelectedDownload.IsTorrent
            ? _downloadManager.GetTorrentDetails(_main.SelectedDownload.Id)
            : null;
        _main.ApplyFilter();
        _main.UpdateGlobalStats();
        _main.SpeedGraph.RefreshSpeedGraph();
        UpdateHybridState();
    }

    [RelayCommand]
    public void OpenFile(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        var path = target.SavePath;
        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        else
        {
            OpenFolder(target);
        }
    }

    [RelayCommand]
    public void OpenFolder(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        var path = target.SavePath;
        if (string.IsNullOrEmpty(path))
            path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        try
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{path}\"",
                    UseShellExecute = false
                });
            }
            else
            {
                var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                    dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (Directory.Exists(dir))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = $"\"{dir}\"",
                        UseShellExecute = false
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"OpenFolder error: {ex.Message}");
        }
    }

    [RelayCommand]
    public void CopyUrl(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null || string.IsNullOrWhiteSpace(target.OriginalUrl)) return;
        try
        {
            _clipboardWatcher.ProcessText(target.OriginalUrl);
        }
        catch { }
    }

    [RelayCommand]
    public void OpenInBrowser(DownloadItemViewModel? item)
    {
        item ??= _main.SelectedDownload;
        if (item == null || string.IsNullOrWhiteSpace(item.OriginalUrl)) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = item.OriginalUrl,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _main.ShowNotification("Hata", $"Tarayıcı açılamadı: {ex.Message}", null, "⚠️", CompletionSound.Notify);
        }
    }
}
