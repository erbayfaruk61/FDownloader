using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.App.Services;
using FDownloader.App.Views;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Uygulama güncellemesi: denetleme, sürüm notları, indirme ve uygulama (Velopack / GitHub Releases).
/// </summary>
public partial class UpdateViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly UpdateService _updateService;

    public UpdateViewModel(MainViewModel main, UpdateService updateService)
    {
        _main = main;
        _updateService = updateService;
    }

    [ObservableProperty] private bool _isUpdateAvailable = false;
    [ObservableProperty] private string _updateVersionText = string.Empty;
    [ObservableProperty] private bool _isUpdating = false;
    [ObservableProperty] private int _updateDownloadProgress = 0;
    [ObservableProperty] private string _updateStatusText = string.Empty;
    [ObservableProperty] private bool _isUpdateDialogOpen = false;
    [ObservableProperty] private string _updateChangelog = string.Empty;
    [ObservableProperty] private bool _isLoadingChangelog = false;
    [ObservableProperty] private string _updateTargetVersion = string.Empty;
    [ObservableProperty] private string _updateCurrentVersion = string.Empty;
    [ObservableProperty] private string _updateReleaseDate = string.Empty;
    [ObservableProperty] private string _updateReleaseTitle = string.Empty;
    private Velopack.UpdateInfo? _availableUpdateInfo;
    public bool IsUpdateAvailableAndNotUpdating => IsUpdateAvailable && !IsUpdating;
    public bool HasPendingUpdate => IsUpdateAvailable && !IsCurrentVersionUpToDate;

    public bool HasExtensionUpdate => HasPendingUpdate && 
        (!string.IsNullOrWhiteSpace(UpdateTargetVersion) && 
         (UpdateTargetVersion.Contains("2.0.1") || UpdateTargetVersion.Contains("2.0.2") || UpdateTargetVersion.Contains("2.1")));

    public bool IsCurrentVersionUpToDate =>
        !string.IsNullOrWhiteSpace(UpdateTargetVersion) &&
        !string.IsNullOrWhiteSpace(UpdateCurrentVersion) &&
        UpdateTargetVersion.TrimStart('v').Equals(UpdateCurrentVersion.TrimStart('v'), StringComparison.OrdinalIgnoreCase);

    public string UpdateDialogTitle => HasPendingUpdate 
        ? Loc["Update.DialogTitle"] 
        : Loc["Update.ChangelogTitle"];

    public string UpdateDialogCloseButtonText => HasPendingUpdate
        ? Loc["Update.Later"]
        : Loc["Common.Close"];

    public string UpdateHeaderIcon => HasPendingUpdate ? "🚀" : "📋";

    public string UpToDateBadgeText => string.Format(Loc["Update.LatestVersionInstalled"], UpdateCurrentVersion);

    public string AppVersionText
    {
        get
        {
            var v = typeof(MainViewModel).Assembly.GetName().Version;
            return v != null ? $"v{v.Major}.{v.Minor}.{v.Build}" : "v2.0.2";
        }
    }

    partial void OnIsUpdateAvailableChanged(bool value)
    {
        OnPropertyChanged(nameof(IsUpdateAvailableAndNotUpdating));
        NotifyUpdateStateProperties();
    }

    partial void OnUpdateTargetVersionChanged(string value)
    {
        NotifyUpdateStateProperties();
    }

    partial void OnUpdateCurrentVersionChanged(string value)
    {
        NotifyUpdateStateProperties();
    }

    private void NotifyUpdateStateProperties()
    {
        OnPropertyChanged(nameof(HasPendingUpdate));
        OnPropertyChanged(nameof(HasExtensionUpdate));
        OnPropertyChanged(nameof(IsCurrentVersionUpToDate));
        OnPropertyChanged(nameof(UpdateDialogTitle));
        OnPropertyChanged(nameof(UpdateDialogCloseButtonText));
        OnPropertyChanged(nameof(UpdateHeaderIcon));
        OnPropertyChanged(nameof(UpToDateBadgeText));
    }

    partial void OnIsUpdatingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsUpdateAvailableAndNotUpdating));
    }

    [RelayCommand]
    public async Task CheckForUpdatesManualAsync()
    {
        UpdateStatusText = "Güncellemeler denetleniyor...";
        try
        {
            var info = await _updateService.CheckForUpdatesAsync();
            if (info != null)
            {
                var targetVer = $"v{info.TargetFullRelease.Version}";
                if (!targetVer.TrimStart('v').Equals(AppVersionText.TrimStart('v'), StringComparison.OrdinalIgnoreCase))
                {
                    _availableUpdateInfo = info;
                    IsUpdateAvailable = true;
                    UpdateVersionText = targetVer;
                    UpdateTargetVersion = targetVer;
                    UpdateStatusText = $"Yeni sürüm mevcut ({UpdateVersionText}).";
                    await OpenUpdateDialogAsync();
                    return;
                }
            }

            // Canlı GitHub Releases kontrolü (Geliştirici modunda da çalışır)
            var latest = await _updateService.FetchLatestGitHubReleaseAsync();
            if (latest != null && !string.IsNullOrWhiteSpace(latest.TagName) &&
                !latest.TagName.TrimStart('v').Equals(AppVersionText.TrimStart('v'), StringComparison.OrdinalIgnoreCase))
            {
                IsUpdateAvailable = true;
                UpdateVersionText = latest.TagName;
                UpdateTargetVersion = latest.TagName;
                UpdateReleaseTitle = latest.Name;
                UpdateReleaseDate = latest.PublishedAt?.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "";
                UpdateChangelog = await _updateService.FetchReleaseNotesAsync(latest.TagName);
                UpdateStatusText = $"Yeni GitHub sürümü mevcut ({latest.TagName}).";
                await OpenUpdateDialogAsync();
            }
            else
            {
                IsUpdateAvailable = false;
                UpdateCurrentVersion = AppVersionText;
                UpdateTargetVersion = AppVersionText;
                UpdateStatusText = Loc["Update.UpToDate"];
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText = $"Güncelleme denetleme hatası: {ex.Message}";
        }
    }

    [RelayCommand]
    public async Task OpenUpdateDialogAsync()
    {
        UpdateCurrentVersion = AppVersionText;
        if (string.IsNullOrWhiteSpace(UpdateTargetVersion))
        {
            UpdateTargetVersion = !string.IsNullOrWhiteSpace(UpdateVersionText) ? UpdateVersionText : AppVersionText;
        }

        if (IsCurrentVersionUpToDate)
        {
            IsUpdateAvailable = false;
            UpdateStatusText = Loc["Update.UpToDate"];
        }
        else if (IsUpdateAvailable)
        {
            UpdateStatusText = $"Yeni sürüm mevcut ({UpdateTargetVersion}).";
        }

        IsUpdateDialogOpen = true;

        UpdateReleaseTitle = $"FDownloader {UpdateTargetVersion} Güncellemesi";
        UpdateReleaseDate = DateTime.Now.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        IsLoadingChangelog = true;
        UpdateChangelog = "Sürüm notları GitHub üzerinden alınıyor...";
        try
        {
            UpdateChangelog = await _updateService.FetchReleaseNotesAsync(UpdateTargetVersion);
        }
        catch (Exception ex)
        {
            UpdateChangelog = "Sürüm notları alınırken bir hata oluştu: " + ex.Message;
        }
        finally
        {
            IsLoadingChangelog = false;
        }
    }

    [RelayCommand]
    public void CloseUpdateDialog()
    {
        if (IsUpdating) return;
        IsUpdateDialogOpen = false;
    }

    [RelayCommand]
    public async Task PreviewUpdateDialogAsync()
    {
        UpdateCurrentVersion = AppVersionText;
        UpdateTargetVersion = AppVersionText;
        IsUpdateAvailable = false;
        UpdateStatusText = Loc["Update.UpToDate"];
        UpdateReleaseTitle = $"FDownloader {AppVersionText}";
        UpdateReleaseDate = DateTime.Now.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        UpdateChangelog = "### 🚀 FDownloader v2.0 Yenilikleri:\n\n" +
                          "• 🔒 Şifreli arşiv desteği (Şifre hafızası, tek tıkla silme ve otomatik çıkarma)\n" +
                          "• ⚡ Çok parçalı indirmede erken kopma ve 429 Rate Limit stabilizasyonu\n" +
                          "• 🥞 Bildirim (Toast) yığılması: Bildirimlerin dikey olarak sağ altta yığılması\n" +
                          "• 🛡️ Aynı kök domain/subdomain için güvenli çerez aktarımı (Gofile vb.)\n" +
                          "• 💤 Aktif indirmede Windows uyku modunu engelleme (PowerManagement)\n" +
                          "• 🔐 Dosya bütünlüğü doğrulama (MD5, SHA-1, SHA-256 Checksum)\n" +
                          "• 🎨 4K & Yüksek DPI ekran optimizasyonları ve tema iyileştirmeleri";
        await OpenUpdateDialogAsync();
    }

    [RelayCommand]
    public void PreviewUpdateToast()
    {
        UpdateCurrentVersion = AppVersionText;
        UpdateTargetVersion = "v2.0.13";
        IsUpdateAvailable = true;
        UpdateStatusText = "Yeni sürüm kullanılabilir.";
        UpdateReleaseTitle = "FDownloader v2.0.13";
        UpdateReleaseDate = DateTime.Now.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        UpdateChangelog = "• Güvenlik iyileştirmeleri ve yetki sınırlandırmaları yapıldı\n" +
                          "• Facebook, YouTube ve video indirme motoru hızlandırıldı\n" +
                          "• Torrent indirme sonrası indirme ekleme paneli sıfırlama sorunu giderildi\n" +
                          "• Masaüstü sağ alt köşe bildirim kartı arayüzü optimize edildi\n" +
                          "• Kararlılık geliştirmeleri ve bellek kullanım optimizasyonları";
        ShowUpdateToast();
    }

    public void ShowUpdateToast()
    {
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                if (string.IsNullOrWhiteSpace(UpdateChangelog))
                {
                    UpdateChangelog = "• Hata düzeltmeleri ve kararlılık geliştirmeleri\n" +
                                      "• Performans ve indirme hızı optimizasyonları\n" +
                                      "• Yeni özellikler ve kullanıcı arayüzü iyileştirmeleri";
                }
                UpdateToastNotificationWindow.ShowToast(_main);
            }
            catch { }
        });
    }

    [RelayCommand]
    public async Task ApplyUpdateAsync()
    {
        // Doğrudan güncellemek yerine onay ve sürüm notları modalını aç
        await OpenUpdateDialogAsync();
    }

    [RelayCommand]
    public async Task ConfirmApplyUpdateAsync()
    {
        if (IsUpdating) return;

        try
        {
            IsUpdating = true;
            UpdateStatusText = "Güncelleme indiriliyor...";
            UpdateDownloadProgress = 0;

            var info = _availableUpdateInfo ?? await _updateService.CheckForUpdatesAsync();

            if (info == null)
            {
                if (!_updateService.IsInstalledApp)
                {
                    for (int i = 0; i <= 100; i += 25)
                    {
                        UpdateDownloadProgress = i;
                        UpdateStatusText = $"Geliştirici modu simülasyonu: %{i}";
                        await Task.Delay(250);
                    }
                    UpdateStatusText = "Geliştirici modu: Velopack kurulumu olmadığından yeniden başlatma atlandı.";
                    await Task.Delay(1500);
                    IsUpdating = false;
                    IsUpdateDialogOpen = false;
                    return;
                }

                IsUpdating = false;
                UpdateStatusText = "Güncelleme paketi bulunamadı.";
                return;
            }

            await _updateService.DownloadUpdatesAsync(info, p =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    UpdateDownloadProgress = p;
                    UpdateStatusText = $"Güncelleme indiriliyor: %{p}";
                });
            });

            UpdateStatusText = "Güncelleme uygulanıyor ve yeniden başlatılıyor...";
            await Task.Delay(1000);
            _updateService.ApplyUpdatesAndRestart(info);
        }
        catch (Exception ex)
        {
            IsUpdating = false;
            UpdateStatusText = $"Güncelleme başarısız: {ex.Message}";
        }
    }

    internal async Task CheckForUpdatesSilentlyAsync()
    {
        try
        {
            // Pencerenin ve bileşenlerin sorunsuz yüklenmesi için başlangıçta 2.5 saniye bekle
            await Task.Delay(2500);

            var info = await _updateService.CheckForUpdatesAsync();
            if (info != null)
            {
                var targetVer = $"v{info.TargetFullRelease.Version}";
                if (!targetVer.TrimStart('v').Equals(AppVersionText.TrimStart('v'), StringComparison.OrdinalIgnoreCase))
                {
                    _availableUpdateInfo = info;
                    await Dispatcher.UIThread.InvokeAsync(async () =>
                    {
                        IsUpdateAvailable = true;
                        UpdateVersionText = targetVer;
                        UpdateTargetVersion = targetVer;
                        UpdateStatusText = $"Yeni sürüm mevcut ({UpdateVersionText}).";

                        UpdateChangelog = await _updateService.FetchReleaseNotesAsync(targetVer);
                        if (!_main.Wizard.IsFirstRunWizardOpen)
                        {
                            ShowUpdateToast();
                        }
                    });
                    return;
                }
            }
            else
            {
                // Canlı GitHub Releases kontrolü (Hem kurulu hem taşınabilir/geliştirici modları için)
                var latest = await _updateService.FetchLatestGitHubReleaseAsync();
                if (latest != null && !string.IsNullOrWhiteSpace(latest.TagName) &&
                    !latest.TagName.TrimStart('v').Equals(AppVersionText.TrimStart('v'), StringComparison.OrdinalIgnoreCase))
                {
                    await Dispatcher.UIThread.InvokeAsync(async () =>
                    {
                        IsUpdateAvailable = true;
                        UpdateVersionText = latest.TagName;
                        UpdateTargetVersion = latest.TagName;
                        UpdateReleaseTitle = latest.Name;
                        UpdateReleaseDate = latest.PublishedAt?.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "";
                        // Ham GitHub karşılaştırma linki yerine zengin kullanıcı sürüm notlarını al
                        UpdateChangelog = await _updateService.FetchReleaseNotesAsync(latest.TagName);
                        UpdateStatusText = $"Yeni GitHub sürümü mevcut ({latest.TagName}).";

                        if (!_main.Wizard.IsFirstRunWizardOpen)
                        {
                            ShowUpdateToast();
                        }
                    });
                }
            }
        }
        catch { }
    }
}
