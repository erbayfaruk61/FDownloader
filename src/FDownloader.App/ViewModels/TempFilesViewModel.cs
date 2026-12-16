using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Artık / geçici dosya temizleyici diyaloğu.
/// </summary>
public partial class TempFilesViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public TempFilesViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isCleanTempFilesDialogOpen = false;
    [ObservableProperty] private ObservableCollection<TempFileInfoItem> _orphanTempFiles = new();
    [ObservableProperty] private string _totalOrphanSizeText = "0 B";
    [ObservableProperty] private string _cleanTempFilesStatusText = string.Empty;

    [RelayCommand]
    public void OpenCleanTempFilesDialog()
    {
        OrphanTempFiles.Clear();
        CleanTempFilesStatusText = "Artık dosyalar taranıyor...";
        IsCleanTempFilesDialogOpen = true;

        var saveDir = _main.Settings.SettingsDefaultSaveDirectory;
        var files = _downloadManager.ScanOrphanTempFiles(saveDir);

        long totalSize = 0;
        foreach (var fi in files)
        {
            totalSize += fi.Length;
            OrphanTempFiles.Add(new TempFileInfoItem
            {
                FullPath = fi.FullName,
                FileName = fi.Name,
                FileSizeBytes = fi.Length,
                FileSizeDisplay = SpeedCalculator.FormatBytes(fi.Length),
                LastModifiedDisplay = fi.LastWriteTime.ToString("dd.MM.yyyy HH:mm")
            });
        }

        TotalOrphanSizeText = SpeedCalculator.FormatBytes(totalSize);
        CleanTempFilesStatusText = files.Count > 0
            ? $"Toplam {files.Count} adet yetim geçici dosya ({TotalOrphanSizeText}) tespit edildi."
            : "Klasörünüz temiz! Hiçbir artık geçici dosya bulunamadı.";
    }

    [RelayCommand]
    public void ConfirmCleanTempFiles()
    {
        var selected = OrphanTempFiles.Where(f => f.IsSelected).Select(f => f.FullPath).ToList();
        if (selected.Count == 0)
        {
            IsCleanTempFilesDialogOpen = false;
            return;
        }

        var freed = _downloadManager.CleanOrphanTempFiles(selected);
        IsCleanTempFilesDialogOpen = false;
        _main.ShowNotification("🧹 Temizlik Tamamlandı", $"{SpeedCalculator.FormatBytes(freed)} disk alanı başarıyla geri kazanıldı.", null, "🧹", CompletionSound.Notify);
    }

    [RelayCommand]
    public void SelectAllOrphanTempFiles()
    {
        foreach (var item in OrphanTempFiles)
        {
            item.IsSelected = true;
        }
    }

    [RelayCommand]
    public void DeselectAllOrphanTempFiles()
    {
        foreach (var item in OrphanTempFiles)
        {
            item.IsSelected = false;
        }
    }

    [RelayCommand]
    public void CancelCleanTempFilesDialog()
    {
        IsCleanTempFilesDialogOpen = false;
    }
}
