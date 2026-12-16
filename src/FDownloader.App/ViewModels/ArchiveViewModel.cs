using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;
using FDownloader.Core.Utilities;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Arşiv çıkarma, parola diyaloğu ve kayıtlı arşiv parolaları.
/// </summary>
public partial class ArchiveViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public ArchiveViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isArchivePasswordDialogOpen = false;
    [ObservableProperty] private string _archivePasswordFilePath = string.Empty;
    [ObservableProperty] private string _archivePasswordFileName = string.Empty;
    [ObservableProperty] private string _archivePasswordInput = string.Empty;
    [ObservableProperty] private string? _archivePasswordErrorMessage;
    [ObservableProperty] private bool _isArchiveExtracting = false;
    [ObservableProperty] private bool _isArchivePasswordVisible = false;
    public string ArchivePasswordChar => IsArchivePasswordVisible ? "" : "●";
    public string ArchivePasswordVisibilityIcon => IsArchivePasswordVisible ? "🙈" : "👁️";

    [RelayCommand]
    public void ToggleArchivePasswordVisibility()
    {
        IsArchivePasswordVisible = !IsArchivePasswordVisible;
        OnPropertyChanged(nameof(ArchivePasswordChar));
        OnPropertyChanged(nameof(ArchivePasswordVisibilityIcon));
    }

    public ObservableCollection<string> SavedArchivePasswords { get; } = new();
    [ObservableProperty] private bool _hasSavedArchivePasswords = false;
    [ObservableProperty] private bool _rememberArchivePassword = true;

    public void LoadSavedArchivePasswords()
    {
        try
        {
            SavedArchivePasswords.Clear();
            var json = _downloadManager.GetSetting(SettingKeys.ArchiveSavedPasswords);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json);
                if (list != null)
                {
                    foreach (var item in list.Where(s => !string.IsNullOrWhiteSpace(s)))
                    {
                        SavedArchivePasswords.Add(item);
                    }
                }
            }
        }
        catch { }
        HasSavedArchivePasswords = SavedArchivePasswords.Count > 0;
    }

    public void PersistArchivePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password)) return;
        try
        {
            var trimmed = password.Trim();
            var existing = SavedArchivePasswords.ToList();
            existing.RemoveAll(p => string.Equals(p, trimmed, StringComparison.Ordinal));
            existing.Insert(0, trimmed);
            if (existing.Count > 30) existing = existing.Take(30).ToList();

            SavedArchivePasswords.Clear();
            foreach (var p in existing) SavedArchivePasswords.Add(p);
            HasSavedArchivePasswords = SavedArchivePasswords.Count > 0;

            var json = System.Text.Json.JsonSerializer.Serialize(existing);
            _downloadManager.SetSetting(SettingKeys.ArchiveSavedPasswords, json);
        }
        catch { }
    }

    [RelayCommand]
    public void SelectSavedArchivePassword(string? pwd)
    {
        if (string.IsNullOrEmpty(pwd)) return;
        ArchivePasswordInput = pwd;
        ArchivePasswordErrorMessage = null;
    }

    [RelayCommand]
    public void DeleteSavedArchivePassword(string? pwd)
    {
        if (string.IsNullOrEmpty(pwd)) return;
        try
        {
            SavedArchivePasswords.Remove(pwd);
            HasSavedArchivePasswords = SavedArchivePasswords.Count > 0;
            var json = System.Text.Json.JsonSerializer.Serialize(SavedArchivePasswords.ToList());
            _downloadManager.SetSetting(SettingKeys.ArchiveSavedPasswords, json);
        }
        catch { }
    }

    [RelayCommand]
    public async Task ExtractArchive(DownloadItemViewModel? item)
    {
        var target = item ?? _main.SelectedDownload;
        if (target == null) return;
        var path = target.SavePath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || !ArchiveExtractorService.IsArchive(path))
        {
            _main.ShowNotification("📚 Arşiv Bulunamadı", "Belirtilen dosya mevcut değil veya desteklenen bir arşiv formatı değil.", path, "⚠️", CompletionSound.Sessiz, true);
            return;
        }
        try
        {
            var name = Path.GetFileName(path);
            _main.ShowNotification("📚 Arşiv Çıkarılıyor...", $"{name} hedef klasöre açılıyor...", path, "⏳", CompletionSound.Sessiz, true);
            var result = await _downloadManager.ArchiveExtractor.ExtractAsync(
                path,
                createSubfolder: _main.Settings.ExtractArchivesToSubfolder);

            string? autoMatchedPassword = null;
            if (!result.Success && result.IsPasswordProtected)
            {
                var savedPwds = SavedArchivePasswords.ToList();
                foreach (var pwd in savedPwds)
                {
                    var tryResult = await _downloadManager.ArchiveExtractor.ExtractAsync(
                        path,
                        createSubfolder: _main.Settings.ExtractArchivesToSubfolder,
                        password: pwd);

                    if (tryResult.Success)
                    {
                        result = tryResult;
                        autoMatchedPassword = pwd;
                        break;
                    }
                }
            }

            if (result.Success)
            {
                var notifMsg = autoMatchedPassword != null
                    ? $"{result.ExtractedFilesCount} dosya kayıtlı parola ('{autoMatchedPassword}') ile açıldı."
                    : $"{result.ExtractedFilesCount} dosya klasöre çıkarıldı.";
                _main.ShowNotification("📚 Arşiv Başarıyla Çıkarıldı", notifMsg, result.ExtractedDirectory, "📚", _main.Sound.CurrentSound, true);
            }
            else if (result.IsPasswordProtected)
            {
                PromptArchivePassword(path);
            }
            else
            {
                _main.ShowNotification("⚠️ Arşiv Hatası", result.ErrorMessage ?? "Arşiv açılırken bir hata oluştu.", path, "⚠️", CompletionSound.Sessiz, true);
            }
        }
        catch (Exception ex)
        {
            _main.ShowNotification("⚠️ Arşiv Hatası", ex.Message, path, "⚠️", CompletionSound.Sessiz, true);
        }
    }

    /// <summary>
    /// İndirilen arşivi arka planda çıkarır; şifreliyse önce kayıtlı parolaları dener.
    /// </summary>
    internal void StartAutoExtract(string filePath)
    {
        _ = Task.Run(async () =>
        {
            var result = await _downloadManager.ArchiveExtractor.ExtractAsync(
                filePath,
                createSubfolder: _main.Settings.ExtractArchivesToSubfolder);

            string? autoMatchedPassword = null;
            if (!result.Success && result.IsPasswordProtected)
            {
                var savedPwds = SavedArchivePasswords.ToList();
                foreach (var pwd in savedPwds)
                {
                    var tryResult = await _downloadManager.ArchiveExtractor.ExtractAsync(
                        filePath,
                        createSubfolder: _main.Settings.ExtractArchivesToSubfolder,
                        password: pwd);

                    if (tryResult.Success)
                    {
                        result = tryResult;
                        autoMatchedPassword = pwd;
                        break;
                    }
                }
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (result.Success)
                {
                    var notifMsg = autoMatchedPassword != null
                        ? $"{result.ExtractedFilesCount} dosya kayıtlı parola ('{autoMatchedPassword}') ile otomatik açıldı."
                        : $"{result.ExtractedFilesCount} dosya klasöre başarıyla açıldı.";

                    _main.ShowNotification("📚 Arşiv Çıkarıldı", notifMsg, result.ExtractedDirectory, "📚", _main.Sound.CurrentSound, true);

                    if (autoMatchedPassword != null)
                    {
                        FDownloader.Core.Logging.AppFileLoggerProvider.AppendLog(
                            Microsoft.Extensions.Logging.LogLevel.Information,
                            "Archive",
                            $"Arşiv kayıtlı parola ('{autoMatchedPassword}') ile otomatik olarak başarıyla çıkarıldı: {Path.GetFileName(filePath)}");
                    }

                    if (_main.Settings.DeleteArchiveAfterExtract && File.Exists(filePath))
                    {
                        try
                        {
                            File.Delete(filePath);
                            FDownloader.Core.Logging.AppFileLoggerProvider.AppendLog(
                                Microsoft.Extensions.Logging.LogLevel.Information,
                                "Archive",
                                $"Arşiv başarıyla çıkarıldıktan sonra orijinal dosya silindi: {Path.GetFileName(filePath)}");
                        }
                        catch (Exception delEx)
                        {
                            FDownloader.Core.Logging.AppFileLoggerProvider.AppendLog(
                                Microsoft.Extensions.Logging.LogLevel.Warning,
                                "Archive",
                                $"Arşiv çıkarıldı fakat orijinal dosya silinemedi: {Path.GetFileName(filePath)}",
                                delEx);
                        }
                    }
                }
                else if (result.IsPasswordProtected)
                {
                    _main.ShowNotification("🔒 Şifreli Arşiv", "Arşivi klasöre çıkartabilmek için parola gerekiyor.", filePath, "🔒", CompletionSound.Sessiz, true);
                    PromptArchivePassword(filePath);
                }
                else
                {
                    _main.ShowNotification("⚠️ Arşiv Hatası", result.ErrorMessage ?? "Arşiv açılırken bir hata oluştu.", filePath, "⚠️", CompletionSound.Sessiz, true);
                }
            });
        });
    }

    public void PromptArchivePassword(string filePath)
    {
        ArchivePasswordFilePath = filePath;
        ArchivePasswordFileName = Path.GetFileName(filePath);
        ArchivePasswordInput = string.Empty;
        ArchivePasswordErrorMessage = null;
        IsArchiveExtracting = false;
        IsArchivePasswordVisible = false;
        OnPropertyChanged(nameof(ArchivePasswordChar));
        OnPropertyChanged(nameof(ArchivePasswordVisibilityIcon));
        IsArchivePasswordDialogOpen = true;
        _main.BringToFront();
    }

    [RelayCommand]
    public void CancelArchivePasswordDialog()
    {
        IsArchivePasswordDialogOpen = false;
        ArchivePasswordFilePath = string.Empty;
        ArchivePasswordInput = string.Empty;
        ArchivePasswordErrorMessage = null;
        IsArchivePasswordVisible = false;
    }

    [RelayCommand]
    public async Task ConfirmArchivePassword()
    {
        if (string.IsNullOrEmpty(ArchivePasswordFilePath) || !File.Exists(ArchivePasswordFilePath))
        {
            IsArchivePasswordDialogOpen = false;
            return;
        }
        if (string.IsNullOrEmpty(ArchivePasswordInput))
        {
            ArchivePasswordErrorMessage = "Lütfen arşiv parolasını girin.";
            return;
        }
        IsArchiveExtracting = true;
        ArchivePasswordErrorMessage = null;
        var path = ArchivePasswordFilePath;
        var pwd = ArchivePasswordInput;
        var result = await _downloadManager.ArchiveExtractor.ExtractAsync(
            path,
            createSubfolder: _main.Settings.ExtractArchivesToSubfolder,
            password: pwd);
        IsArchiveExtracting = false;
        if (result.Success)
        {
            if (RememberArchivePassword && !string.IsNullOrWhiteSpace(pwd))
            {
                PersistArchivePassword(pwd);
            }

            IsArchivePasswordDialogOpen = false;

            _main.ShowNotification("📚 Arşiv Başarıyla Çıkarıldı", $"{result.ExtractedFilesCount} dosya klasöre çıkarıldı.", result.ExtractedDirectory, "📚", _main.Sound.CurrentSound, true);

            if (_main.Settings.DeleteArchiveAfterExtract && File.Exists(path))
            {
                try
                {
                    File.Delete(path);
                    FDownloader.Core.Logging.AppFileLoggerProvider.AppendLog(
                        Microsoft.Extensions.Logging.LogLevel.Information,
                        "Archive",
                        $"Arşiv başarıyla çıkarıldıktan sonra orijinal dosya silindi: {Path.GetFileName(path)}");
                }
                catch (Exception delEx)
                {
                    FDownloader.Core.Logging.AppFileLoggerProvider.AppendLog(
                        Microsoft.Extensions.Logging.LogLevel.Warning,
                        "Archive",
                        $"Arşiv çıkarıldı fakat orijinal dosya silinemedi: {Path.GetFileName(path)}",
                        delEx);
                }
            }
        }
        else if (result.IsPasswordProtected)
        {
            ArchivePasswordErrorMessage = result.ErrorMessage ?? "Girilen parola hatalı veya geçersiz. Lütfen tekrar deneyin.";
        }
        else
        {
            ArchivePasswordErrorMessage = result.ErrorMessage ?? "Arşiv açılırken bir hata oluştu.";
        }
    }
}
