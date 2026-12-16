using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Domain;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Hedef klasörde aynı adlı dosya varken gösterilen çakışma diyaloğu.
/// </summary>
public partial class FileConflictViewModel : ViewModelBase
{
    private readonly MainViewModel _main;

    public FileConflictViewModel(MainViewModel main)
    {
        _main = main;
    }

    [ObservableProperty] private bool _isFileConflictDialogOpen = false;
    [ObservableProperty] private string _conflictExistingFileName = string.Empty;
    [ObservableProperty] private string _conflictExistingFilePath = string.Empty;
    [ObservableProperty] private string _conflictExistingFileSizeDisplay = string.Empty;
    [ObservableProperty] private string _conflictExistingFileDateDisplay = string.Empty;
    [ObservableProperty] private string _conflictExistingFileTypeDisplay = string.Empty;
    [ObservableProperty] private string _conflictExistingFileCategoryIcon = "📄";
    [ObservableProperty] private string _conflictNewFileName = string.Empty;
    [ObservableProperty] private string _conflictNewUrl = string.Empty;
    [ObservableProperty] private string _conflictNewFileSizeDisplay = "Bilinmiyor";
    [ObservableProperty] private string _conflictNewFileTypeDisplay = string.Empty;
    [ObservableProperty] private string _conflictNewFileCategoryIcon = "📥";
    [ObservableProperty] private string _conflictSaveDirectory = string.Empty;
    private PendingDownloadRequest? _pendingDownloadRequest;

    internal bool CheckAndPromptFileConflict(PendingDownloadRequest request)
    {
        var targetPath = Path.Combine(request.SaveDir, request.FileName);
        if (File.Exists(targetPath))
        {
            var fi = new FileInfo(targetPath);
            ConflictExistingFileName = request.FileName;
            ConflictExistingFilePath = targetPath;
            ConflictExistingFileSizeDisplay = $"{SpeedCalculator.FormatBytes(fi.Length)} ({fi.Length:N0} bayt)";
            ConflictExistingFileDateDisplay = fi.LastWriteTime.ToString("dd.MM.yyyy HH:mm:ss");
            var cat = DownloadCategoryExtensions.FromFileName(request.FileName);
            ConflictExistingFileCategoryIcon = cat.ToCategoryIcon();
            ConflictExistingFileTypeDisplay = cat.ToCategoryDisplayName();
            ConflictNewUrl = request.Url;
            ConflictNewFileSizeDisplay = !string.IsNullOrWhiteSpace(_main.AddDownload.AddDialogTorrentSelectedSizeText) ? _main.AddDownload.AddDialogTorrentSelectedSizeText : "Bilinmiyor";
            ConflictNewFileCategoryIcon = cat.ToCategoryIcon();
            ConflictNewFileTypeDisplay = cat.ToCategoryDisplayName();
            ConflictSaveDirectory = request.SaveDir;
            // Önerilen otomatik yeniden adlandırma (örn: "dosya (1).ext")
            ConflictNewFileName = FileNameSanitizer.ResolveConflict(request.SaveDir, request.FileName);
            _pendingDownloadRequest = request;
            IsFileConflictDialogOpen = true;
            return true;
        }
        return false;
    }

    [RelayCommand]
    public async Task ConflictRenameAsync()
    {
        if (_pendingDownloadRequest == null)
        {
            IsFileConflictDialogOpen = false;
            return;
        }
        var newName = !string.IsNullOrWhiteSpace(ConflictNewFileName)
            ? FileNameSanitizer.Sanitize(ConflictNewFileName.Trim())
            : FileNameSanitizer.ResolveConflict(_pendingDownloadRequest.SaveDir, _pendingDownloadRequest.FileName);
        if (File.Exists(Path.Combine(_pendingDownloadRequest.SaveDir, newName)))
        {
            newName = FileNameSanitizer.ResolveConflict(_pendingDownloadRequest.SaveDir, newName);
        }
        _pendingDownloadRequest.FileName = newName;
        var req = _pendingDownloadRequest;
        _pendingDownloadRequest = null;
        IsFileConflictDialogOpen = false;
        await _main.AddDownload.ExecutePendingDownloadAsync(req, overwriteExisting: false);
    }

    [RelayCommand]
    public async Task ConflictOverwriteAsync()
    {
        if (_pendingDownloadRequest == null)
        {
            IsFileConflictDialogOpen = false;
            return;
        }
        var req = _pendingDownloadRequest;
        _pendingDownloadRequest = null;
        IsFileConflictDialogOpen = false;
        await _main.AddDownload.ExecutePendingDownloadAsync(req, overwriteExisting: true);
    }

    [RelayCommand]
    public void ConflictCancel()
    {
        _pendingDownloadRequest = null;
        IsFileConflictDialogOpen = false;
    }
}
