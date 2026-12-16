using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Canlı hız grafiği, toplam hızlar ve disk alanı göstergesi.
/// </summary>
public partial class SpeedGraphViewModel : ViewModelBase
{
    private readonly MainViewModel _main;

    public SpeedGraphViewModel(MainViewModel main)
    {
        _main = main;
    }

    [ObservableProperty] private string _totalDownloadSpeedText = "0 B/s";
    [ObservableProperty] private string _totalUploadSpeedText = "0 B/s";
    [ObservableProperty] private string _activeCountText = "0 İndiriliyor";
    [ObservableProperty] private ObservableCollection<double> _speedHistory = new();
    [ObservableProperty] private bool _isSpeedGraphVisible = true;
    [ObservableProperty] private string _speedGraphToggleTooltip = "Hız Grafiğini Gizle";

    partial void OnIsSpeedGraphVisibleChanged(bool value)
    {
        SpeedGraphToggleTooltip = value ? "Hız Grafiğini Gizle" : "Hız Grafiğini Göster";
    }

    [ObservableProperty] private string _graphTitle = string.Empty;
    [ObservableProperty] private string _graphCurrentSpeedText = "0 B/s";
    [ObservableProperty] private string _graphMinSpeedText = "0 B/s";
    [ObservableProperty] private string _graphMaxSpeedText = "0 B/s";
    [ObservableProperty] private string _graphDetailsText = "Aktif İndirme: 0";
    [ObservableProperty] private ObservableCollection<double> _displaySpeedHistory = new();
    private ObservableCollection<double> _globalSpeedHistory = new();
    private double _globalMinSpeedRecorded;
    private double _globalMaxSpeedRecorded;
    [ObservableProperty] private string _diskFreeSpaceText = "Disk: C:\\ -> Hesaplanıyor...";

    [RelayCommand]
    public void ToggleSpeedGraph()
    {
        IsSpeedGraphVisible = !IsSpeedGraphVisible;
    }

    internal void InitializeSpeedHistory()
    {
        // Başlangıç için hız grafiğine 28 boş çubuk koy
        for (int i = 0; i < 28; i++) SpeedHistory.Add(2.0);
        // Canlı hız grafiğinde sol tarafın boş kalmaması için taban çizgisi çubukları
        for (int i = 0; i < DownloadItemViewModel.MaxHistoryBars; i++)
        {
            _globalSpeedHistory.Add(2.0);
        }
        DisplaySpeedHistory = _globalSpeedHistory;
    }

    /// <summary>Toplam hızları ve tüm hız geçmişlerini günceller, ardından grafiği yeniler.</summary>
    internal void UpdateSpeedStats()
    {
        var active = _main.Downloads.Where(d => d.IsActive).ToList();
        ActiveCountText = Loc.Get("Status.ActiveDownloading", active.Count);
        var totalDownSpeed = active.Sum(d => d.SpeedBytesPerSecond);
        TotalDownloadSpeedText = totalDownSpeed > 0 ? SpeedCalculator.FormatSpeed(totalDownSpeed) : "0 B/s";
        var totalUpSpeed = active.Sum(d => d.UploadSpeedBytesPerSecond);
        TotalUploadSpeedText = totalUpSpeed > 0 ? SpeedCalculator.FormatSpeed(totalUpSpeed) : "0 B/s";
                // Global Max / Min Hız Takibi (Aktif indirme yoksa sıfırla ki yeni indirme eski tepe hızına göre ezilmesin)
        if (active.Count == 0)
        {
            _globalMaxSpeedRecorded = 0;
            _globalMinSpeedRecorded = 0;
        }
        else
        {
            if (totalDownSpeed > _globalMaxSpeedRecorded)
                _globalMaxSpeedRecorded = totalDownSpeed;

            if (totalDownSpeed > 0)
            {
                if (_globalMinSpeedRecorded == 0 || totalDownSpeed < _globalMinSpeedRecorded)
                    _globalMinSpeedRecorded = totalDownSpeed;
            }
        }

        // Canlı Hız Grafiği
        double barHeight = 2.0;
        if (totalDownSpeed > 0)
        {
            double scale = Math.Max(64 * 1024.0, _globalMaxSpeedRecorded);
            double ratio = Math.Clamp(totalDownSpeed / scale, 0.0, 1.0);
            double visualRatio = Math.Sqrt(ratio);
            barHeight = Math.Max(7.0, visualRatio * 38.0);
        }

        // Tüm indirmelerin hız geçmişini 500ms'lik ritmik saat gibi güncelle
        // İndirme durduysa veya tamamlandıysa da 2px taban akışını devam ettir (böylece tepe noktaları sola kayar)
        foreach (var d in _main.Downloads)
        {
            if (d.IsActive)
            {
                d.PushSpeedBar(d.SpeedBytesPerSecond);
            }
            else
            {
                d.PushSpeedBar(0);
            }
        }
        SpeedHistory.Add(barHeight);
        if (SpeedHistory.Count > 28)
        {
            SpeedHistory.RemoveAt(0);
        }
        _globalSpeedHistory.Add(barHeight);
        if (_globalSpeedHistory.Count > DownloadItemViewModel.MaxHistoryBars)
        {
            _globalSpeedHistory.RemoveAt(0);
        }
        RefreshSpeedGraph();
    }

    public void SetHistoryBarCount(int barCount)
    {
        if (barCount < 10 || barCount == DownloadItemViewModel.MaxHistoryBars) return;
        DownloadItemViewModel.MaxHistoryBars = barCount;

        while (_globalSpeedHistory.Count < barCount)
        {
            _globalSpeedHistory.Insert(0, 2.0);
        }
        while (_globalSpeedHistory.Count > barCount)
        {
            _globalSpeedHistory.RemoveAt(0);
        }

        foreach (var d in _main.Downloads)
        {
            while (d.SpeedHistory.Count < barCount)
            {
                d.SpeedHistory.Insert(0, 2.0);
            }
            while (d.SpeedHistory.Count > barCount)
            {
                d.SpeedHistory.RemoveAt(0);
            }
        }
    }

    public void ResetGlobalSpeedHistory()
    {
        for (int i = 0; i < _globalSpeedHistory.Count; i++)
        {
            _globalSpeedHistory[i] = 2.0;
        }
    }

    public void RefreshSpeedGraph()
    {
        // 1. Artık Downloads içinde yer almayan silinmiş öğeleri temizle
        if (_main.SelectedDownloads != null && _main.SelectedDownloads.Count > 0)
        {
            for (int i = _main.SelectedDownloads.Count - 1; i >= 0; i--)
            {
                if (!_main.Downloads.Contains(_main.SelectedDownloads[i]))
                {
                    _main.SelectedDownloads.RemoveAt(i);
                }
            }
        }
        if (_main.SelectedDownload != null && !_main.Downloads.Contains(_main.SelectedDownload))
        {
            _main.SelectedDownload = null;
        }
        DownloadItemViewModel? singleTarget = null;
        var selectedList = _main.SelectedDownloads != null && _main.SelectedDownloads.Count > 0
            ? _main.SelectedDownloads.Where(d => _main.Downloads.Contains(d)).ToList()
            : _main.Downloads.Where(d => d.IsSelected && _main.Downloads.Contains(d)).ToList();
        if (selectedList.Count == 1)
        {
            // Tek bir kayıt seçili
            singleTarget = selectedList[0];
        }
        else if (selectedList.Count > 1)
        {
            // Birden fazla kayıt seçili
            singleTarget = null;
        }
        else if (_main.SelectedDownload != null && _main.Downloads.Contains(_main.SelectedDownload))
        {
            // Doğrudan seçili olan tekil kayıt
            singleTarget = _main.SelectedDownload;
        }
        if (singleTarget != null)
        {
            // TEK SEÇİLİ ÖĞE: Bu indirmeye ait verileri göster
            GraphTitle = $"🎯 {singleTarget.FileName}";
            GraphCurrentSpeedText = singleTarget.SpeedDisplay;
            GraphMinSpeedText = singleTarget.MinSpeedDisplay;
            GraphMaxSpeedText = singleTarget.MaxSpeedDisplay;
            GraphDetailsText = $"%{singleTarget.ProgressPercent:F1} • {singleTarget.DownloadedBytesDisplay} / {singleTarget.TotalBytesDisplay} • {singleTarget.StatusDisplay}";
            if (DisplaySpeedHistory != singleTarget.SpeedHistory)
            {
                DisplaySpeedHistory = singleTarget.SpeedHistory;
            }
        }
        else
        {
            // HİÇ SEÇİLİ YOK VEYA BİRDEN FAZLA SEÇİLİ: Toplam indirme durumunu göster
            int count = selectedList.Count;
            if (_main.Downloads.Count == 0)
            {
                GraphTitle = string.Empty;
                GraphCurrentSpeedText = "0 B/s";
                GraphMinSpeedText = "0 B/s";
                GraphMaxSpeedText = "0 B/s";
                                GraphDetailsText = Loc["Status.EmptyList"];
                while (_globalSpeedHistory.Count < DownloadItemViewModel.MaxHistoryBars)
                {
                    _globalSpeedHistory.Insert(0, 2.0);
                }
                while (_globalSpeedHistory.Count > DownloadItemViewModel.MaxHistoryBars)
                {
                    _globalSpeedHistory.RemoveAt(0);
                }
                DisplaySpeedHistory = _globalSpeedHistory;
            }
            else
            {
                var activeList = count > 1 
                    ? selectedList.Where(d => d.IsActive).ToList() 
                    : _main.Downloads.Where(d => d.IsActive).ToList();
                var totalDownSpeed = activeList.Sum(d => d.SpeedBytesPerSecond);
                GraphTitle = count > 1 ? $"🌐 {count} Dosya" : string.Empty;
                GraphCurrentSpeedText = totalDownSpeed > 0 ? SpeedCalculator.FormatSpeed(totalDownSpeed) : "0 B/s";
                GraphMinSpeedText = _globalMinSpeedRecorded > 0 ? SpeedCalculator.FormatSpeed(_globalMinSpeedRecorded) : "0 B/s";
                GraphMaxSpeedText = _globalMaxSpeedRecorded > 0 ? SpeedCalculator.FormatSpeed(_globalMaxSpeedRecorded) : "0 B/s";
                GraphDetailsText = Loc.Get("Status.Overview", activeList.Count, _main.Downloads.Count(d => d.IsCompleted), _main.Downloads.Count);
                if (DisplaySpeedHistory != _globalSpeedHistory)
                {
                    DisplaySpeedHistory = _globalSpeedHistory;
                }
            }
        }
    }

    internal void UpdateDiskSpace()
    {
        DiskFreeSpaceText = DiskSpaceChecker.GetDriveInfoSummary(_main.Settings.SettingsDefaultSaveDirectory);
    }
}
