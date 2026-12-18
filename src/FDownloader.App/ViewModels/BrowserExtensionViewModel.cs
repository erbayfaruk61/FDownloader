using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Events;
using FDownloader.Core.Network;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Tarayıcı eklentisi: bağlantı durumu, sürüm denetimi ve kurulum yardımcıları.
/// </summary>
public partial class BrowserExtensionViewModel : ViewModelBase
{
    private readonly MainViewModel _main;

    public BrowserExtensionViewModel(MainViewModel main)
    {
        _main = main;
    }

    public string DisplayConnectedExtensionVersion =>
        IsExtensionConnected && !string.IsNullOrWhiteSpace(ConnectedExtensionVersion)
            ? $"v{ConnectedExtensionVersion.TrimStart('v')}"
            : "Kurulu Değil / Bağlı Değil";

    public string DisplayConnectedExtensionBadgeBackground =>
        IsExtensionConnected && !string.IsNullOrWhiteSpace(ConnectedExtensionVersion)
            ? "#334155"
            : "#EF4444";

    public string DisplayExpectedExtensionVersion =>
        string.IsNullOrWhiteSpace(ExpectedExtensionVersion) ? $"v{TargetExtensionVersion}" : $"v{ExpectedExtensionVersion.TrimStart('v')}";

    [ObservableProperty] private bool _isExtensionUpdateRequiredModalOpen = false;
    public const string TargetExtensionVersion = "2.0.33";
    public const double ExtensionHeartbeatTimeoutSeconds = 65.0;
    public const string ExtensionStatusColorWaiting = "#334155";      // Slate koyu mavi/gri (Tarayıcı bekleniyor)
    public const string ExtensionStatusColorOutdated = "#F59E0B";     // Turuncu (Güncelleme gerekli)
    public const string ExtensionStatusColorActive = "#10B981";       // Yeşil (Aktif & Güncel)
    [ObservableProperty] private string _extensionStatusBadgeText = "";
    [ObservableProperty] private string _extensionStatusBadgeBackground = ExtensionStatusColorWaiting;
    [ObservableProperty] private string _extensionStatusBadgeForeground = "#CBD5E1";
    [ObservableProperty] private string _extensionStatusBadgeToolTip = "FDownloader yerel köprüsü (127.0.0.1:9666) hazır ve dinliyor. Tarayıcınızı açtığınızda eklenti otomatik bağlanacaktır.";

    // Üst Başlık Eklenti Rozeti (v2.0.5 sağı)
    [ObservableProperty] private string _headerExtensionVersionText = "v2.0.5";

    [ObservableProperty] private string _headerExtensionBadgeBackground = "#15F59E0B";
    [ObservableProperty] private string _headerExtensionBadgeForeground = "#F59E0B";
    [ObservableProperty] private string _headerExtensionBadgeBorder = "#30F59E0B";
    [ObservableProperty] private string _headerExtensionBadgeTooltip = "Tarayıcı Eklentisi: v2.0.5 (Tıklayarak arka planda yenileyebilirsiniz)";
    private bool _extensionBlinkState = false;
    [ObservableProperty] private bool _isExtensionConnected = false;
    [ObservableProperty] private bool _isExtensionUpdateAvailable = false;
    [ObservableProperty] private string _connectedExtensionVersion = string.Empty;
    [ObservableProperty] private string _expectedExtensionVersion = TargetExtensionVersion;

    private DateTime? _lastExtensionHeartbeat;
    private bool _hasAutoPromptedExtensionUpdate = false;

    public string? GetBrowserExtensionFolder()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "browser-extension"),
            Path.Combine(Directory.GetCurrentDirectory(), "tools", "browser-extension"),
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "tools", "browser-extension"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FDownloader", "current", "tools", "browser-extension"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FDownloader", "browser-extension"),
            @"C:\FDownloader\tools\browser-extension"
        };
        var found = candidates.FirstOrDefault(Directory.Exists);
        if (found != null) return Path.GetFullPath(found);
        var localFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FDownloader", "browser-extension");
        try
        {
            if (!Directory.Exists(localFolder)) Directory.CreateDirectory(localFolder);

            return localFolder;
        }
        catch { }

        return null;
    }

    [RelayCommand]
    public void OpenBrowserExtensionFolder()
    {
        var folder = GetBrowserExtensionFolder();
        if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
        {
            try
            {
                var cleanFolder = Path.GetFullPath(folder).TrimEnd('\\', '/');
                var manifestPath = Path.Combine(cleanFolder, "manifest.json");

                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = File.Exists(manifestPath)
                        ? $"/select,\"{manifestPath}\""
                        : $"\"{cleanFolder}\"",
                    UseShellExecute = true
                });
                return;
            }
            catch (Exception ex)
            {
                FDownloader.Core.Logging.AppFileLoggerProvider.AppendLog(
                    Microsoft.Extensions.Logging.LogLevel.Warning,
                    "BrowserExtension",
                    $"Klasör gezginde açılamadı: {ex.Message}",
                    ex);
            }
        }

        // Klasör henüz yoksa oluştur ve aç
        try
        {
            var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FDownloader", "browser-extension");
            Directory.CreateDirectory(fallback);
            Process.Start(new ProcessStartInfo { FileName = fallback, UseShellExecute = true });
        }
        catch { }
    }

    [RelayCommand]
    public void CopyBrowserExtensionPath()
    {
        var folder = GetBrowserExtensionFolder();
        if (!string.IsNullOrEmpty(folder))
        {
            ClipboardWatcher.SetWindowsClipboardText(folder);
            _main.ShowNotification("📋 Pano", "Eklenti klasör yolu panoya kopyalandı! 'Paketlenmemiş Öğe Yükle' penceresine yapıştırabilirsiniz.", folder, "📋", CompletionSound.Notify);
        }
    }

    [RelayCommand]
    public void ReloadBrowserExtension()
    {
        BrowserBridgeService.RequestExtensionReload();
        _main.ShowNotification(
            "🔄 Tarayıcı Eklentisi",
            "Eklentiye anında yenileme sinyali iletildi! Açık olan tarayıcılarda eklenti dosyaları diskten otomatik olarak yenilenir.",
            null,
            "🔄",
            CompletionSound.Notify);
    }

    [RelayCommand]
    public void OpenBrowserExtensionsPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c start chrome://extensions || start edge://extensions",
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }
        catch { }
    }

    [RelayCommand]
    public void CopyChromeExtensionsUrl()
    {
        const string url = "chrome://extensions";
        ClipboardWatcher.SetWindowsClipboardText(url);
        _main.ShowNotification("🌐 Tarayıcı Adresi", "chrome://extensions panoya kopyalandı! Tarayıcınızın adres çubuğuna yapıştırıp Enter'a basın.", null, "🌐", CompletionSound.Notify);
    }

    [RelayCommand]
    public void CopyEdgeExtensionsUrl()
    {
        const string url = "edge://extensions";
        ClipboardWatcher.SetWindowsClipboardText(url);
        _main.ShowNotification("🌐 Tarayıcı Adresi", "edge://extensions panoya kopyalandı! Edge adres çubuğuna yapıştırıp Enter'a basın.", null, "🌐", CompletionSound.Notify);
    }

    [RelayCommand]
    public void OpenChromeExtensionsPage()
    {
        // 1. Eklenti yolunu panoya kopyala
        CopyBrowserExtensionPath();

        // 2. Eklenti klasörünü aç
        OpenBrowserExtensionFolder();

        // 3. Tarayıcı eklentiler sayfasını aç
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "chrome.exe",
                Arguments = "chrome://extensions",
                UseShellExecute = true
            });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "msedge.exe",
                    Arguments = "edge://extensions",
                    UseShellExecute = true
                });
            }
            catch { }
        }

        // 4. Kolay sürükle-bırak rehber bildirimi
        _main.ShowNotification(
            "🧩 Kolay Kurulum (Sürükle-Bırak)",
            "Açılan eklenti klasörünü tarayıcınızdaki Eklentiler sayfasına sürükleyip bırakmanız yeterlidir.",
            null,
            "🚀",
            CompletionSound.Notify);
    }

    [RelayCommand]
    public void OpenExtensionSetup()
    {
        _main.Appearance.RememberCurrentTheme();
        _main.Settings.SettingsTabIndex = SettingsViewModel.SettingsTabBrowser; // SEKME 7: 🧩 Tarayıcı (Index 6)
        _main.Settings.IsSettingsDialogOpen = true;
    }

    internal void OnExtensionHeartbeat(BrowserExtensionHeartbeatEvent e)
    {
        _lastExtensionHeartbeat = e.Timestamp;
        ConnectedExtensionVersion = e.Version;
        UpdateExtensionStatus();
    }

    public string GetExpectedExtensionVersion()
    {
        try
        {
            var folder = GetBrowserExtensionFolder();
            if (!string.IsNullOrWhiteSpace(folder))
            {
                var manifestPath = Path.Combine(folder, "manifest.json");
                if (File.Exists(manifestPath))
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifestPath));
                    if (doc.RootElement.TryGetProperty("version", out var vProp))
                    {
                        var vStr = vProp.GetString();
                        if (!string.IsNullOrWhiteSpace(vStr)) return vStr.Trim();
                    }
                }
            }
        }
        catch { }
        return TargetExtensionVersion;
    }

    public void UpdateExtensionStatus()
    {
        var now = DateTime.UtcNow;
        var isAlive = _lastExtensionHeartbeat.HasValue &&
                      (now - _lastExtensionHeartbeat.Value).TotalSeconds <= ExtensionHeartbeatTimeoutSeconds;
        var targetVersion = GetExpectedExtensionVersion();
        ExpectedExtensionVersion = targetVersion;
        HeaderExtensionVersionText = $"v{targetVersion.TrimStart('v')}";

        if (!isAlive)
        {
            IsExtensionConnected = false;
            IsExtensionUpdateAvailable = false;
            ExtensionStatusBadgeText = Loc["Extension.Waiting"];
            ExtensionStatusBadgeBackground = ExtensionStatusColorWaiting;
            ExtensionStatusBadgeForeground = "#CBD5E1";
            ExtensionStatusBadgeToolTip = Loc["Extension.WaitingTooltip"];

            // Tarayıcı eklentisi hiç bağlı değil / kurulu değil
            HeaderExtensionBadgeBackground = "#18F59E0B";
            HeaderExtensionBadgeForeground = "#F59E0B";
            HeaderExtensionBadgeBorder = "#40F59E0B";
            HeaderExtensionBadgeTooltip = $"Tarayıcı eklentisi henüz bağlı değil (Hedef Sürüm: v{targetVersion}) - Tıklayarak kurulum rehberini açın";
            OnPropertyChanged(nameof(DisplayConnectedExtensionVersion));
            OnPropertyChanged(nameof(DisplayConnectedExtensionBadgeBackground));
            OnPropertyChanged(nameof(DisplayExpectedExtensionVersion));
            return;
        }

        IsExtensionConnected = true;

        var version = string.IsNullOrWhiteSpace(ConnectedExtensionVersion) ? TargetExtensionVersion : ConnectedExtensionVersion.Trim();

        if (IsVersionOlder(version, targetVersion))
        {
            IsExtensionUpdateAvailable = true;

            // Sonsuz döngüyü önlemek için otomatik yenileme sinyali sadece ilk tespitte 1 kez gönderilir
            if (!_hasAutoPromptedExtensionUpdate)
            {
                _hasAutoPromptedExtensionUpdate = true;
                BrowserBridgeService.RequestExtensionReload();
                _main.ShowNotification(
                    "🔄 Tarayıcı Eklentisi",
                    $"Tarayıcı eklentisi en güncel sürüme (v{targetVersion}) arka planda otomatik güncellendi.",
                    null,
                    "🧩",
                    CompletionSound.Notify);
            }

            ExtensionStatusBadgeText = Loc.Get("Extension.Connected", targetVersion);
            ExtensionStatusBadgeBackground = ExtensionStatusColorActive;
            ExtensionStatusBadgeForeground = "#FFFFFF";
            ExtensionStatusBadgeToolTip = Loc.Get("Extension.ConnectedTooltip", targetVersion);

            // Sürüm eski: Kırmızı yanıp sönme efekti (Blink)
            _extensionBlinkState = !_extensionBlinkState;
            if (_extensionBlinkState)
            {
                HeaderExtensionBadgeBackground = "#EF4444";
                HeaderExtensionBadgeForeground = "#FFFFFF";
                HeaderExtensionBadgeBorder = "#EF4444";
            }
            else
            {
                HeaderExtensionBadgeBackground = "#20EF4444";
                HeaderExtensionBadgeForeground = "#EF4444";
                HeaderExtensionBadgeBorder = "#60EF4444";
            }
            HeaderExtensionBadgeTooltip = $"⚠️ Eklenti Sürümü Eski! (Kurulu: v{version}, Güncel: v{targetVersion}) - Tıklayarak anında güncelleyin";
        }
        else
        {
            IsExtensionUpdateAvailable = false;
            IsExtensionUpdateRequiredModalOpen = false;

            ExtensionStatusBadgeText = Loc.Get("Extension.Connected", version);
            ExtensionStatusBadgeBackground = ExtensionStatusColorActive;
            ExtensionStatusBadgeForeground = "#FFFFFF";
            ExtensionStatusBadgeToolTip = Loc.Get("Extension.ConnectedTooltip", version);

            // Eklenti güncel ve bağlı: Şık turuncu sabit rozet
            HeaderExtensionBadgeBackground = "#18F59E0B";
            HeaderExtensionBadgeForeground = "#F59E0B";
            HeaderExtensionBadgeBorder = "#40F59E0B";
            HeaderExtensionBadgeTooltip = $"FDownloader Eklentisi: v{version} (Bağlı & Güncel - Tıklayarak arka planda yenileyebilirsiniz)";
        }

        OnPropertyChanged(nameof(DisplayConnectedExtensionVersion));
        OnPropertyChanged(nameof(DisplayConnectedExtensionBadgeBackground));
        OnPropertyChanged(nameof(DisplayExpectedExtensionVersion));
    }

    [RelayCommand]
    public void ClickHeaderExtensionBadge()
    {
        var targetVersion = GetExpectedExtensionVersion();
        var now = DateTime.UtcNow;
        var isAlive = _lastExtensionHeartbeat.HasValue &&
                      (now - _lastExtensionHeartbeat.Value).TotalSeconds <= ExtensionHeartbeatTimeoutSeconds;

        if (!isAlive)
        {
            // Eklenti tarayıcıda henüz kurulu veya aktif değil!
            _main.ShowNotification(
                "🧩 Eklenti Henüz Bağlı Değil",
                $"Tarayıcınızda kurulu FDownloader eklentisi algılanamadı. Kurulum adımlarını tamamlayabilmeniz için Tarayıcı Ayarları açılıyor...",
                null,
                "⚠️",
                CompletionSound.Notify);

            OpenExtensionSetup();
            return;
        }

        var version = string.IsNullOrWhiteSpace(ConnectedExtensionVersion) ? TargetExtensionVersion : ConnectedExtensionVersion.Trim();
        BrowserBridgeService.RequestExtensionReload();
        UpdateExtensionStatus();

        if (IsVersionOlder(version, targetVersion))
        {
            _main.ShowNotification(
                "⚡ Eklenti Güncellendi",
                $"Eski sürüm (v{version}) tespit edildi ve eklenti v{targetVersion} sürümüne arka planda yenilendi.",
                null,
                "🔄",
                CompletionSound.Notify);
        }
        else
        {
            _main.ShowNotification(
                "✓ Eklenti Zaten Güncel",
                $"Tarayıcı eklentiniz (v{version}) en son sürümde çalışıyor ve bağlantısı tazelendi.",
                null,
                "✓",
                CompletionSound.Notify);
        }
    }

    [RelayCommand]
    public void UpdateExtensionGuide()
    {
        OpenBrowserExtensionFolder();
        CopyBrowserExtensionPath();
        _main.ShowNotification(
            "🧩 Eklenti Güncelleme Kılavuzu",
            "Güncel eklenti klasörü açıldı ve yolu panoya kopyalandı. Tarayıcınızda 'chrome://extensions' (veya 'edge://extensions') sayfasına gidip FDownloader kartındaki Döngü (Yenile) simgesine basmanız yeterlidir.",
            null,
            "💡"
        );
    }

    private static bool IsVersionOlder(string currentVersion, string targetVersion)
    {
        if (Version.TryParse(currentVersion, out var curr) && Version.TryParse(targetVersion, out var target))
        {
            return curr < target;
        }
        return string.Compare(currentVersion, targetVersion, StringComparison.OrdinalIgnoreCase) < 0;
    }

    [RelayCommand]
    public void ConfirmExtensionUpdate()
    {
        BrowserBridgeService.RequestExtensionReload();
        IsExtensionUpdateRequiredModalOpen = false;
        _main.ShowNotification(
            "🔄 Eklenti Güncellendi",
            "Tarayıcı eklentinize güncelleme komutu iletildi ve diskteki güncel sürüm etkinleştirildi.",
            null,
            "✔️",
            CompletionSound.Notify);
    }
}
