using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Dosya bütünlüğü (MD5 / SHA-1 / SHA-256) hesaplama ve doğrulama diyaloğu.
/// </summary>
public partial class ChecksumViewModel : ViewModelBase
{
    private readonly MainViewModel _main;

    public ChecksumViewModel(MainViewModel main)
    {
        _main = main;
    }

    [ObservableProperty] private bool _isChecksumDialogOpen = false;
    [ObservableProperty] private string _checksumFileName = string.Empty;
    [ObservableProperty] private string _checksumFilePath = string.Empty;
    [ObservableProperty] private string _checksumMd5 = string.Empty;
    [ObservableProperty] private string _checksumSha1 = string.Empty;
    [ObservableProperty] private string _checksumSha256 = string.Empty;
    [ObservableProperty] private string _checksumExpectedHash = string.Empty;
    [ObservableProperty] private string _checksumMatchStatusText = string.Empty;
    [ObservableProperty] private string _checksumMatchStatusColor = "#10B981";
    [ObservableProperty] private double _checksumProgressPercent = 0;
    [ObservableProperty] private bool _isCalculatingChecksum = false;

    partial void OnChecksumExpectedHashChanged(string value)
    {
        VerifyExpectedHash();
    }

    [RelayCommand]
    public void CopyChecksumToClipboard(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        ClipboardWatcher.SetWindowsClipboardText(text);
        _main.ShowNotification("Kopyalandı", "Hash panoya kopyalandı.", null, "📋", CompletionSound.Notify);
    }

    [RelayCommand]
    public async Task OpenChecksumDialogAsync(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null || string.IsNullOrEmpty(target.SavePath) || !File.Exists(target.SavePath))
        {
            _main.ShowNotification("Dosya Bulunamadı", "Doğrulanacak dosya diskte bulunamadı.", null, "⚠️", CompletionSound.Notify);
            return;
        }

        ChecksumFileName = target.FileName;
        ChecksumFilePath = target.SavePath;
        ChecksumMd5 = "Hesaplanıyor...";
        ChecksumSha1 = "Hesaplanıyor...";
        ChecksumSha256 = "Hesaplanıyor...";
        ChecksumExpectedHash = string.Empty;
        ChecksumMatchStatusText = string.Empty;
        ChecksumProgressPercent = 0;
        IsCalculatingChecksum = true;
        IsChecksumDialogOpen = true;

        try
        {
            var progress = new Progress<double>(p => ChecksumProgressPercent = p);
            var hashes = await HashCalculator.ComputeHashesAsync(target.SavePath, progress);

            ChecksumMd5 = hashes.Md5;
            ChecksumSha1 = hashes.Sha1;
            ChecksumSha256 = hashes.Sha256;
        }
        catch (Exception ex)
        {
            ChecksumMd5 = $"Hata: {ex.Message}";
            ChecksumSha1 = "-";
            ChecksumSha256 = "-";
        }
        finally
        {
            IsCalculatingChecksum = false;
        }
    }

    [RelayCommand]
    public void VerifyExpectedHash()
    {
        if (string.IsNullOrWhiteSpace(ChecksumExpectedHash))
        {
            ChecksumMatchStatusText = string.Empty;
            return;
        }

        var cleanExpected = ChecksumExpectedHash.Trim().ToLowerInvariant();
        bool isMatch = cleanExpected == ChecksumMd5.ToLowerInvariant() ||
                       cleanExpected == ChecksumSha1.ToLowerInvariant() ||
                       cleanExpected == ChecksumSha256.ToLowerInvariant();

        if (isMatch)
        {
            ChecksumMatchStatusText = "✅ EŞLEŞTİ: Dosya orijinal ve bozulmamış!";
            ChecksumMatchStatusColor = "#10B981";
        }
        else
        {
            ChecksumMatchStatusText = "❌ UYUŞMADI: Hash eşleşmiyor, dosya bozuk veya farklı olabilir!";
            ChecksumMatchStatusColor = "#EF4444";
        }
    }

    [RelayCommand]
    public void CancelChecksumDialog()
    {
        IsChecksumDialogOpen = false;
    }
}
