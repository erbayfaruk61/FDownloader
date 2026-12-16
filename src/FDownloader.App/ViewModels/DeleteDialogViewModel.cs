using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Silme onayı: yalnızca listeden veya diskten de kaldırma.
/// </summary>
public partial class DeleteDialogViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public DeleteDialogViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isDeleteConfirmDialogOpen = false;
    [ObservableProperty] private string _deleteConfirmTitle = "Dosyayı Sil / Kaldır";
    [ObservableProperty] private string _deleteConfirmMessage = string.Empty;
    [ObservableProperty] private DeleteConfirmMode _deleteMode = DeleteConfirmMode.GeneralChoice;
    [ObservableProperty] private bool _isListOnlyMode = false;
    [ObservableProperty] private bool _isDiskAndListMode = false;
    [ObservableProperty] private bool _isGeneralChoiceMode = true;

    partial void OnDeleteModeChanged(DeleteConfirmMode value)
    {
        IsListOnlyMode = value == DeleteConfirmMode.ListOnlyPrompt;
        IsDiskAndListMode = value == DeleteConfirmMode.DiskAndListPrompt;
        IsGeneralChoiceMode = value == DeleteConfirmMode.GeneralChoice;
    }

    private List<DownloadItemViewModel> _pendingDeleteItems = new();

    /// <summary>
    /// Delete Tuşu: Listeden kaldırmayı önerir (Dosya diskten silinmez, onay sorar).
    /// </summary>
    [RelayCommand]
    public void RequestListOnlyDelete()
    {
        var selectedList = _main.GetEffectiveSelectedList();
        if (selectedList.Count == 0) return;
        _pendingDeleteItems = selectedList;
        DeleteMode = DeleteConfirmMode.ListOnlyPrompt;
        DeleteConfirmTitle = selectedList.Count == 1 ? "Listeden Kaldır" : $"⚠️ {selectedList.Count} İndirmeyi Listeden Kaldır";
        DeleteConfirmMessage = selectedList.Count == 1
            ? $"'{selectedList[0].FileName}' indirme listesinden kaldırılsın mı?\n\n(Dosya bilgisayarınızdan silinmez)"
            : $"DİKKAT: Seçilen {selectedList.Count} adet indirme listeden kaldırılacak:\n\n• {string.Join("\n• ", selectedList.Take(4).Select(x => x.FileName))}{(selectedList.Count > 4 ? $"\n... ve {selectedList.Count - 4} dosya daha" : "")}\n\nBu dosyalar listeden kaldırılsın mı? (Bilgisayarınızdan silinmez)";
        IsDeleteConfirmDialogOpen = true;
    }

    /// <summary>
    /// Shift + Delete Tuşu: Hem diskten hem listeden kalıcı olarak silmeyi önerir (Onay sorar).
    /// </summary>
    [RelayCommand]
    public void RequestPermanentDelete()
    {
        var selectedList = _main.GetEffectiveSelectedList();
        if (selectedList.Count == 0) return;
        _pendingDeleteItems = selectedList;
        DeleteMode = DeleteConfirmMode.DiskAndListPrompt;
        DeleteConfirmTitle = selectedList.Count == 1 ? "Kalıcı Olarak Sil (Diskten ve Listeden)" : $"⚠️ {selectedList.Count} Dosyayı Kalıcı Olarak Sil";
        DeleteConfirmMessage = selectedList.Count == 1
            ? $"DİKKAT: '{selectedList[0].FileName}' dosyası hem indirme listesinden hem de bilgisayarınızdan (diskten) kalıcı olarak silinsin mi?\n\nBu işlem geri alınamaz!"
            : $"DİKKAT: Seçilen {selectedList.Count} adet dosya hem indirme listesinden hem de bilgisayarınızdan (diskten) kalıcı olarak silinecek:\n\n• {string.Join("\n• ", selectedList.Take(4).Select(x => x.FileName))}{(selectedList.Count > 4 ? $"\n... ve {selectedList.Count - 4} dosya daha" : "")}\n\nBu işlem geri alınamaz!";
        IsDeleteConfirmDialogOpen = true;
    }

    [RelayCommand]
    public void RequestDeleteSelected()
    {
        var selectedList = _main.GetEffectiveSelectedList();
        if (selectedList.Count == 0) return;
        _pendingDeleteItems = selectedList;
        DeleteMode = DeleteConfirmMode.GeneralChoice;
        DeleteConfirmTitle = selectedList.Count == 1 ? "Dosyayı Sil / Kaldır" : $"⚠️ {selectedList.Count} Dosyayı Sil / Kaldır";
        DeleteConfirmMessage = selectedList.Count == 1
            ? $"'{selectedList[0].FileName}' indirme listesinden kaldırılacak.\n\nBu dosya diskten (bilgisayarınızdan) da kalıcı olarak silinsin mi?"
            : $"DİKKAT: Seçilen {selectedList.Count} adet indirme listeden kaldırılacak:\n\n• {string.Join("\n• ", selectedList.Take(4).Select(x => x.FileName))}{(selectedList.Count > 4 ? $"\n... ve {selectedList.Count - 4} dosya daha" : "")}\n\nBu dosyalar diskten (bilgisayarınızdan) da kalıcı olarak silinsin mi?";
        IsDeleteConfirmDialogOpen = true;
    }

    [RelayCommand]
    public void RequestDeleteItem(DownloadItemViewModel? item)
    {
        var effectiveList = _main.GetEffectiveSelectedList();
        // 1. Çoklu seçim durumu: Eğer sağ tıklanan öğe çoklu seçimin içindeyse VEYA item parametresi yoksa
        if ((item != null && effectiveList.Contains(item) && effectiveList.Count > 1) ||
            (item == null && effectiveList.Count > 1))
        {
            RequestDeleteSelected();
            return;
        }

        // 2. Tekil seçim durumu: Yalnızca tek bir öğe silinecek
        var target = item ?? _main.SelectedDownload ?? effectiveList.FirstOrDefault();
        if (target == null) return;

        _pendingDeleteItems = new List<DownloadItemViewModel> { target };
        DeleteMode = DeleteConfirmMode.GeneralChoice;
        DeleteConfirmTitle = "Dosyayı Sil / Kaldır";
        DeleteConfirmMessage = $"'{target.FileName}' indirme listesinden kaldırılacak.\n\nBu dosya diskten (bilgisayarınızdan) da kalıcı olarak silinsin mi?";
        IsDeleteConfirmDialogOpen = true;
    }

    [RelayCommand]
    public void RequestDeleteAll()
    {
        var allList = _main.FilteredDownloads.ToList();
        if (allList.Count == 0) return;
        _pendingDeleteItems = allList;
        DeleteMode = DeleteConfirmMode.GeneralChoice;
        DeleteConfirmTitle = $"{allList.Count} Dosyayı Sil / Kaldır";
        DeleteConfirmMessage = $"Listedeki TÜM {allList.Count} adet indirme kaldırılacak.\n\nBu dosyalar diskten (bilgisayarınızdan) da kalıcı olarak silinsin mi?";
        IsDeleteConfirmDialogOpen = true;
    }

    // Geriye dönük uyumluluk için eski komutları da diyaloğa yönlendiriyoruz
    [RelayCommand]
    public void RemoveSelected() => RequestDeleteSelected();

    [RelayCommand]
    public void RemoveItem(DownloadItemViewModel? item) => RequestDeleteItem(item);

    [RelayCommand]
    public void DeleteWithFile(DownloadItemViewModel? item) => RequestDeleteItem(item);

    [RelayCommand]
    public async Task ConfirmDeleteWithFileAsync()
    {
        await ExecuteDeleteAsync(deleteFromDisk: true);
    }

    [RelayCommand]
    public async Task ConfirmDeleteListOnlyAsync()
    {
        await ExecuteDeleteAsync(deleteFromDisk: false);
    }

    [RelayCommand]
    public void CancelDeleteDialog()
    {
        IsDeleteConfirmDialogOpen = false;
        _pendingDeleteItems.Clear();
    }

    private async Task ExecuteDeleteAsync(bool deleteFromDisk)
    {
        IsDeleteConfirmDialogOpen = false;
        var items = _pendingDeleteItems.ToList();
        _pendingDeleteItems.Clear();

        // 1. Arayüzden anında kaldır (Kullanıcı hiçbir bekleme veya donma hissetmesin)
        foreach (var target in items)
        {
            _main.Downloads.Remove(target);
            _main.SelectedDownloads.Remove(target);
        }

        if (_main.SelectedDownload != null && (items.Contains(_main.SelectedDownload) || !_main.Downloads.Contains(_main.SelectedDownload)))
        {
            _main.SelectedDownload = null;
        }

        // 2. Arka plan motor, veritabanı ve dosya temizliğini async yürüt
        _ = Task.Run(async () =>
        {
            foreach (var target in items)
            {
                try
                {
                    await _downloadManager.RemoveTaskAsync(target.Id, deleteFile: deleteFromDisk);
                }
                catch { }

                if (deleteFromDisk)
                {
                    try
                    {
                        DeleteLocalFilesForDownload(target);
                    }
                    catch { }
                }
            }
        });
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
        _main.Commands.UpdateHybridState();
    }

    private static void DeleteLocalFilesForDownload(DownloadItemViewModel target)
    {
        try
        {
            var path = target.SavePath;
            // 1. Eğer SavePath doğrudan geçerli bir dosyayı gösteriyorsa güvenli sil
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                PathSafetyHelper.SafeDeleteFile(path);
            }
            // 2. Geçici indirme uzantıları (.fdown, .fdtmp, .part, .ytdl, .tmp)
            if (!string.IsNullOrWhiteSpace(path))
            {
                string[] tempExtensions = [".fdown", ".fdtmp", ".part", ".ytdl", ".tmp"];
                foreach (var ext in tempExtensions)
                {
                    var tempPath = path + ext;
                    PathSafetyHelper.SafeDeleteFile(tempPath);
                }
                // Klasör içi isim ve akış eşleşmeli geçici artıklar (.part, .ytdl, yt-dlp .f*.mp4 vb.)
                var dir = Path.GetDirectoryName(path);
                var fileName = Path.GetFileName(path);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && !string.IsNullOrEmpty(fileName))
                {
                    try
                    {
                        var baseName = Path.GetFileNameWithoutExtension(fileName);
                        if (!string.IsNullOrWhiteSpace(baseName) && baseName.Length >= 3)
                        {
                            var candidateFiles = Directory.GetFiles(dir, $"{baseName}*");
                            foreach (var f in candidateFiles)
                            {
                                var fName = Path.GetFileName(f);
                                if (fName.StartsWith(baseName + ".", StringComparison.OrdinalIgnoreCase) ||
                                    fName.StartsWith(baseName + "-", StringComparison.OrdinalIgnoreCase) ||
                                    fName.Equals(fileName, StringComparison.OrdinalIgnoreCase))
                                {
                                    PathSafetyHelper.SafeDeleteFile(f);
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            // 3. Dosya henüz tamamlanmamışsa standart indirme klasörü altındaki akışları ve dosyaları temizle
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile) && !string.IsNullOrWhiteSpace(target.FileName))
            {
                var standardDirs = new[]
                {
                    Path.Combine(userProfile, "Downloads"),
                    Path.Combine(userProfile, "İndirilenler")
                };
                var baseName = Path.GetFileNameWithoutExtension(target.FileName);
                foreach (var sDir in standardDirs)
                {
                    if (!Directory.Exists(sDir)) continue;
                    var singleFile = Path.Combine(sDir, target.FileName);
                    PathSafetyHelper.SafeDeleteFile(singleFile);
                    if (!string.IsNullOrWhiteSpace(baseName) && baseName.Length >= 3)
                    {
                        try
                        {
                            var matches = Directory.GetFiles(sDir, $"{baseName}*");
                            foreach (var f in matches)
                            {
                                var fName = Path.GetFileName(f);
                                if (fName.StartsWith(baseName + ".", StringComparison.OrdinalIgnoreCase) ||
                                    fName.StartsWith(baseName + "-", StringComparison.OrdinalIgnoreCase) ||
                                    fName.Equals(target.FileName, StringComparison.OrdinalIgnoreCase))
                                {
                                    PathSafetyHelper.SafeDeleteFile(f);
                                }
                            }
                        }
                        catch { }
                    }
                }
            }
        }
        catch { }
    }
}
