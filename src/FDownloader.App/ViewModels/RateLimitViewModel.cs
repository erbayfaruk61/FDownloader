using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Genel ve alternatif hız sınırları ile durum çubuğundaki göstergeleri.
/// </summary>
public partial class RateLimitViewModel : ViewModelBase
{
    private readonly DownloadManager _downloadManager;

    public RateLimitViewModel(DownloadManager downloadManager)
    {
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isAltRateLimitActive = false; // İbre butonu durumu
    [ObservableProperty] private string _altRateLimitTooltip = "Yüksek Hız (Sınırsız): Tıklayarak Yavaş Hız (Limitli) moduna geçin";
    [ObservableProperty] private long _globalDownloadLimitKiB = 0; // 0 = Sonsuz (∞)
    [ObservableProperty] private long _globalUploadLimitKiB = 0;
    [ObservableProperty] private long _altDownloadLimitKiB = 8000;  // 8.0 MiB/s
    [ObservableProperty] private long _altUploadLimitKiB = 3000;    // 3.0 MiB/s
    [ObservableProperty] private bool _isScheduleEnabled = false;
    [ObservableProperty] private string _scheduleStartTime = "08:00";
    [ObservableProperty] private string _scheduleEndTime = "20:00";
    public string RateLimitStatusIcon => IsAltRateLimitActive ? "⏱️" : "⚡";
    public string RateLimitStatusText => IsAltRateLimitActive ? Loc["Status.LowSpeed"] : Loc["Status.HighSpeed"];
    public string RateLimitStatusSubtext => IsAltRateLimitActive ? Loc["Status.Limited"] : Loc["Status.Unlimited"];
    public string RateLimitStatusColor => IsAltRateLimitActive ? "#EF4444" : "#10B981";
    public string RateLimitBadgeBackground => IsAltRateLimitActive ? "#30EF4444" : "#3010B981";
    public string RateLimitBadgeBorder => IsAltRateLimitActive ? "#EF4444" : "#10B981";
    [ObservableProperty] private string _downloadLimitDisplayText = "[∞]";
    [ObservableProperty] private string _uploadLimitDisplayText = "[∞]";

    [RelayCommand]
    public void ToggleAltRateLimit()
    {
        IsAltRateLimitActive = !IsAltRateLimitActive;
        _downloadManager.SetSetting(SettingKeys.IsAltRateLimitActive, IsAltRateLimitActive.ToString());
        UpdateLimitDisplays();
    }

    /// <summary>Kayıtlı hız sınırlarını yükler.</summary>
    public void LoadLimitSettings()
    {
        if (long.TryParse(_downloadManager.GetSetting(SettingKeys.GlobalDownloadLimitKiB), out var gdl))
            GlobalDownloadLimitKiB = gdl;
        if (long.TryParse(_downloadManager.GetSetting(SettingKeys.GlobalUploadLimitKiB), out var gul))
            GlobalUploadLimitKiB = gul;
        if (long.TryParse(_downloadManager.GetSetting(SettingKeys.AltDownloadLimitKiB), out var adl))
            AltDownloadLimitKiB = adl;

        if (long.TryParse(_downloadManager.GetSetting(SettingKeys.AltUploadLimitKiB), out var aul))
            AltUploadLimitKiB = aul;

        if (bool.TryParse(_downloadManager.GetSetting(SettingKeys.IsAltRateLimitActive), out var bArl))
            IsAltRateLimitActive = bArl;
    }

    public void SaveLimitSettings()
    {
        _downloadManager.SetSetting(SettingKeys.GlobalDownloadLimitKiB, GlobalDownloadLimitKiB.ToString());
        _downloadManager.SetSetting(SettingKeys.GlobalUploadLimitKiB, GlobalUploadLimitKiB.ToString());
        _downloadManager.SetSetting(SettingKeys.AltDownloadLimitKiB, AltDownloadLimitKiB.ToString());
        _downloadManager.SetSetting(SettingKeys.AltUploadLimitKiB, AltUploadLimitKiB.ToString());
        _downloadManager.SetSetting(SettingKeys.IsAltRateLimitActive, IsAltRateLimitActive.ToString());
    }

    public void UpdateLimitDisplays()
    {
        long effectiveDownloadLimit = 0;
        long effectiveUploadLimit = 0;
        if (IsAltRateLimitActive)
        {
            effectiveDownloadLimit = AltDownloadLimitKiB * 1024;
            effectiveUploadLimit = AltUploadLimitKiB * 1024;
            DownloadLimitDisplayText = $"[{SpeedCalculator.FormatSpeed(effectiveDownloadLimit)}]";
            UploadLimitDisplayText = $"[{SpeedCalculator.FormatSpeed(effectiveUploadLimit)}]";
            AltRateLimitTooltip = $"Yavaş Hız (Limitli): İndirme {AltDownloadLimitKiB} KiB/s, Gönderme {AltUploadLimitKiB} KiB/s • Sol Tık: Sınırsıza Geç • Sağ Tık: Hız Ayarları";
        }
        else
        {
            effectiveDownloadLimit = GlobalDownloadLimitKiB > 0 ? GlobalDownloadLimitKiB * 1024 : 0;
            effectiveUploadLimit = GlobalUploadLimitKiB > 0 ? GlobalUploadLimitKiB * 1024 : 0;
            DownloadLimitDisplayText = GlobalDownloadLimitKiB > 0
                ? $"[{SpeedCalculator.FormatSpeed(effectiveDownloadLimit)}]"
                : Loc["Status.Unlimited"];
            UploadLimitDisplayText = GlobalUploadLimitKiB > 0
                ? $"[{SpeedCalculator.FormatSpeed(effectiveUploadLimit)}]"
                : Loc["Status.Unlimited"];
            AltRateLimitTooltip = "Yüksek Hız (Sınırsız) • Sol Tık: Limitli Hıza Geç • Sağ Tık: Hız Ayarları";
        }
        // Motor hız limitlerini anında güncelle
        _downloadManager.SetSpeedLimits(effectiveDownloadLimit, effectiveUploadLimit);
        OnPropertyChanged(nameof(IsAltRateLimitActive));
        OnPropertyChanged(nameof(RateLimitStatusIcon));
        OnPropertyChanged(nameof(RateLimitStatusText));
        OnPropertyChanged(nameof(RateLimitStatusSubtext));
        OnPropertyChanged(nameof(RateLimitStatusColor));
        OnPropertyChanged(nameof(RateLimitBadgeBackground));
        OnPropertyChanged(nameof(RateLimitBadgeBorder));
    }

    partial void OnIsAltRateLimitActiveChanged(bool value) => UpdateLimitDisplays();
    partial void OnGlobalDownloadLimitKiBChanged(long value) => UpdateLimitDisplays();
    partial void OnGlobalUploadLimitKiBChanged(long value) => UpdateLimitDisplays();
    partial void OnAltDownloadLimitKiBChanged(long value) => UpdateLimitDisplays();
    partial void OnAltUploadLimitKiBChanged(long value) => UpdateLimitDisplays();
}
