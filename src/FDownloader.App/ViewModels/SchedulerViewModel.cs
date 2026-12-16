using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;

namespace FDownloader.App.ViewModels;

/// <summary>
/// İndirme zamanlayıcısı: saat aralığı, gün seçimi ve zamanı gelince çalışan eylemler.
/// </summary>
public partial class SchedulerViewModel : ViewModelBase, IDisposable
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public SchedulerViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isSchedulerDialogOpen = false;
    [ObservableProperty] private bool _isSchedulerEnabled = false;
    [ObservableProperty] private string _schedulerStartTime = "02:00";
    [ObservableProperty] private string _schedulerEndTime = "07:00";
    [ObservableProperty] private int _schedulerStartActionIndex = 0; // 0: Tümünü Başlat, 1: Hız Limitini Kaldır
    [ObservableProperty] private int _schedulerEndActionIndex = 0;   // 0: Tümünü Duraklat, 1: Hız Limiti Uygula, 2: Bilgisayarı Kapat
    [ObservableProperty] private bool _schedulerMonday = true;
    [ObservableProperty] private bool _schedulerTuesday = true;
    [ObservableProperty] private bool _schedulerWednesday = true;
    [ObservableProperty] private bool _schedulerThursday = true;
    [ObservableProperty] private bool _schedulerFriday = true;
    [ObservableProperty] private bool _schedulerSaturday = true;
    [ObservableProperty] private bool _schedulerSunday = true;
    [ObservableProperty] private string _schedulerStatusSummary = "Zamanlayıcı Kapalı";
    private System.Timers.Timer? _schedulerTimer;

    internal void InitializeScheduler()
    {
        var enabledStr = _downloadManager.GetSetting("Scheduler_Enabled");
        if (bool.TryParse(enabledStr, out var en)) IsSchedulerEnabled = en;

        var startStr = _downloadManager.GetSetting("Scheduler_StartTime");
        if (!string.IsNullOrWhiteSpace(startStr)) SchedulerStartTime = startStr;

        var endStr = _downloadManager.GetSetting("Scheduler_EndTime");
        if (!string.IsNullOrWhiteSpace(endStr)) SchedulerEndTime = endStr;

        UpdateSchedulerSummary();

        _schedulerTimer = new System.Timers.Timer(25000); // 25 saniyede bir kontrol et
        _schedulerTimer.Elapsed += (_, _) => CheckSchedulerTick();
        _schedulerTimer.Start();
    }

    private void CheckSchedulerTick()
    {
        if (!IsSchedulerEnabled) return;

        var now = DateTime.Now;
        if (!IsDayActiveForScheduler(now.DayOfWeek)) return;

        var timeStr = now.ToString("HH:mm");

        if (timeStr == SchedulerStartTime && now.Second < 30)
        {
            Dispatcher.UIThread.Post(async () =>
            {
                if (SchedulerStartActionIndex == 0)
                {
                    await _main.Commands.StartAllAsync();
                }
                _main.ShowNotification("⏰ Zamanlayıcı", "İndirme zamanlayıcısı devreye girdi ve indirmeler başlatıldı.", null, "⏰", CompletionSound.Notify);
            });
        }
        else if (timeStr == SchedulerEndTime && now.Second < 30)
        {
            Dispatcher.UIThread.Post(async () =>
            {
                if (SchedulerEndActionIndex == 0)
                {
                    await _main.Commands.PauseAllAsync();
                }
                else if (SchedulerEndActionIndex == 2)
                {
                    try { System.Diagnostics.Process.Start("shutdown", "/s /t 60"); } catch { }
                }
                _main.ShowNotification("⏰ Zamanlayıcı", "Zamanlayıcı süresi doldu ve indirmeler duraklatıldı.", null, "⏰", CompletionSound.Notify);
            });
        }
    }

    private bool IsDayActiveForScheduler(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => SchedulerMonday,
        DayOfWeek.Tuesday => SchedulerTuesday,
        DayOfWeek.Wednesday => SchedulerWednesday,
        DayOfWeek.Thursday => SchedulerThursday,
        DayOfWeek.Friday => SchedulerFriday,
        DayOfWeek.Saturday => SchedulerSaturday,
        DayOfWeek.Sunday => SchedulerSunday,
        _ => false
    };

    private void UpdateSchedulerSummary()
    {
        if (!IsSchedulerEnabled)
        {
            SchedulerStatusSummary = "Zamanlayıcı Kapalı";
        }
        else
        {
            SchedulerStatusSummary = $"Aktif: {SchedulerStartTime} - {SchedulerEndTime}";
        }
    }

    public void OpenSchedulerDialog()
    {
        IsSchedulerDialogOpen = true;
    }

    [RelayCommand]
    public void SaveSchedulerSettings()
    {
        _downloadManager.SetSetting("Scheduler_Enabled", IsSchedulerEnabled.ToString());
        _downloadManager.SetSetting("Scheduler_StartTime", SchedulerStartTime);
        _downloadManager.SetSetting("Scheduler_EndTime", SchedulerEndTime);
        UpdateSchedulerSummary();
        IsSchedulerDialogOpen = false;
        // ShowNotification sessize alındı
    }

    [RelayCommand]
    public void CancelSchedulerDialog()
    {
        IsSchedulerDialogOpen = false;
    }

    public void Dispose()
    {
        _schedulerTimer?.Stop();
        _schedulerTimer?.Dispose();
        _schedulerTimer = null;
        GC.SuppressFinalize(this);
    }
}
