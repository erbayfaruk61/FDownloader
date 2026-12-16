using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FDownloader.App.ViewModels;

using Avalonia.Platform.Storage;

namespace FDownloader.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);

        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
            {
                vm.AddDownload.RequestBrowseTorrentFile = BrowseTorrentFileAsync;
                vm.RequestBrowseFolder = BrowseFolderAsync;
                vm.Settings.RequestSaveSettingsFile = SaveSettingsFileAsync;
                vm.Settings.RequestOpenSettingsFile = OpenSettingsFileAsync;
                vm.RequestCloseWindow += () =>
                {
                    _isExplicitExit = true;
                    Close();
                };
                vm.RequestHideToTray += () =>
                {
                    Hide();
                };
            }
        };

        var speedBorder = this.FindControl<Border>("SpeedGraphBorder");
        if (speedBorder != null)
        {
            speedBorder.SizeChanged += (s, e) =>
            {
                if (DataContext is MainViewModel vm && e.NewSize.Width > 50)
                {
                    int barCount = Math.Max(20, (int)((e.NewSize.Width - 8) / 7));
                    vm.SpeedGraph.SetHistoryBarCount(barCount);
                }
            };
        }
    }

    private async Task<string?> BrowseFolderAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return null;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Kayıt Klasörü Seç",
            AllowMultiple = false
        });

        if (folders != null && folders.Count > 0)
        {
            return folders[0].Path.LocalPath;
        }

        return null;
    }

    private async Task<string?> BrowseTorrentFileAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "BitTorrent Dosyası Seç (.torrent)",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("BitTorrent Dosyaları (*.torrent)")
                {
                    Patterns = new[] { "*.torrent" }
                },
                new FilePickerFileType("Tüm Dosyalar (*.*)")
                {
                    Patterns = new[] { "*.*" }
                }
            }
        });

        if (files != null && files.Count > 0)
        {
            return files[0].Path.LocalPath;
        }

        return null;
    }

    private async Task<string?> SaveSettingsFileAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return null;

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Ayarları Dışa Aktar (.json)",
            DefaultExtension = "json",
            SuggestedFileName = $"fdownloader_settings_{DateTime.Now:yyyyMMdd_HHmm}.json",
            FileTypeChoices = new[]
            {
                new FilePickerFileType("JSON Ayar Dosyası (*.json)")
                {
                    Patterns = new[] { "*.json" }
                },
                new FilePickerFileType("Tüm Dosyalar (*.*)")
                {
                    Patterns = new[] { "*.*" }
                }
            }
        });

        return file?.Path.LocalPath;
    }

    private async Task<string?> OpenSettingsFileAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return null;

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Ayar Dosyasını İçe Aktar (.json)",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("JSON Ayar Dosyası (*.json)")
                {
                    Patterns = new[] { "*.json" }
                },
                new FilePickerFileType("Tüm Dosyalar (*.*)")
                {
                    Patterns = new[] { "*.*" }
                }
            }
        });

        if (files != null && files.Count > 0)
        {
            return files[0].Path.LocalPath;
        }

        return null;
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;

        try
        {
            if (e.DataTransfer == null) return;

            // 1. Sürüklenen dosyalar (.torrent veya diğer)
            var files = e.DataTransfer.TryGetFiles();
            if (files != null)
            {
                foreach (var file in files)
                {
                    var localPath = file.TryGetLocalPath() ?? file.Path.LocalPath;
                    if (!string.IsNullOrWhiteSpace(localPath))
                    {
                        await vm.AddDownload.HandleDroppedFileOrUrlAsync(localPath);
                    }
                }
                return;
            }

            // 2. Sürüklenen metin (magnet: veya http: bağlantıları)
            var text = e.DataTransfer.TryGetText();
            if (!string.IsNullOrWhiteSpace(text))
            {
                await vm.AddDownload.HandleDroppedFileOrUrlAsync(text.Trim());
            }
        }
        catch { }
    }

    public bool StartMinimized { get; set; }
    private bool _isExplicitExit;

    public void RequestExit()
    {
        if (DataContext is MainViewModel vm)
        {
            if (!vm.TryRequestAppExit())
            {
                BringToFront();
                return;
            }
        }
        _isExplicitExit = true;
        Close();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if (StartMinimized)
        {
            StartMinimized = false;
            Hide();
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_isExplicitExit && DataContext is MainViewModel vm)
        {
            if (vm.Settings.MinimizeToTrayOnClose)
            {
                e.Cancel = true;
                Hide();
                return;
            }

            // Doğrudan kapanış isteniyorsa aktif indirme kontrolü yap
            if (!vm.TryRequestAppExit())
            {
                e.Cancel = true;
                return;
            }
        }

        base.OnClosing(e);
    }

    public void BringToFront()
    {
        Dispatcher.UIThread.Post(() =>
        {
            Opacity = 1;
            ShowInTaskbar = true;
            IsVisible = true;
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Show();
            Activate();

            if (OperatingSystem.IsWindows())
            {
                try
                {
                    var handle = TryGetPlatformHandle()?.Handle;
                    if (handle.HasValue && handle.Value != IntPtr.Zero)
                    {
                        var hWnd = handle.Value;
                        ShowWindow(hWnd, SW_SHOW);
                        ShowWindow(hWnd, SW_RESTORE);
                        BringWindowToTop(hWnd);

                        var foregroundHwnd = GetForegroundWindow();
                        if (foregroundHwnd != hWnd)
                        {
                            uint foregroundThreadId = GetWindowThreadProcessId(foregroundHwnd, out _);
                            uint currentThreadId = GetCurrentThreadId();

                            if (foregroundThreadId != 0 && foregroundThreadId != currentThreadId)
                            {
                                AttachThreadInput(currentThreadId, foregroundThreadId, true);
                                SetForegroundWindow(hWnd);
                                BringWindowToTop(hWnd);
                                AttachThreadInput(currentThreadId, foregroundThreadId, false);
                            }
                            else
                            {
                                SetForegroundWindow(hWnd);
                            }

                            // Alt tuşu simülasyonu ile Windows'un foreground kilit mekanizmasını kesin aş
                            try
                            {
                                keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
                                keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                                SetForegroundWindow(hWnd);
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }

            Topmost = true;
            Topmost = false;
            Focus();
        });
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (DataContext is not MainViewModel vm) return;

        // Diyalog açıksa Escape ile kapatılabilsin
        if (vm.DeleteDialog.IsDeleteConfirmDialogOpen)
        {
            if (e.Key == Key.Escape)
            {
                vm.DeleteDialog.CancelDeleteDialog();
                e.Handled = true;
                return;
            }
            else if (e.Key == Key.Enter)
            {
                if (vm.DeleteDialog.DeleteMode == DeleteConfirmMode.ListOnlyPrompt)
                {
                    _ = vm.DeleteDialog.ConfirmDeleteListOnlyAsync();
                    e.Handled = true;
                    return;
                }
                else if (vm.DeleteDialog.DeleteMode == DeleteConfirmMode.DiskAndListPrompt)
                {
                    _ = vm.DeleteDialog.ConfirmDeleteWithFileAsync();
                    e.Handled = true;
                    return;
                }
                else if (vm.DeleteDialog.DeleteMode == DeleteConfirmMode.GeneralChoice)
                {
                    // Güvenli varsayılan: Yalnızca listeden kaldır, diskteki dosyayı asla silme!
                    _ = vm.DeleteDialog.ConfirmDeleteListOnlyAsync();
                    e.Handled = true;
                    return;
                }
            }
        }

        // Eğer kullanıcı bir metin kutusuna yazı yazıyorsa kısayolu tüketme
        if (FocusManager?.GetFocusedElement() is TextBox)
        {
            return;
        }

        // ✔️ Ctrl+A: Tümünü Seç
        if (e.Key == Key.A && (e.KeyModifiers & KeyModifiers.Control) == KeyModifiers.Control)
        {
            vm.SelectAll();
            e.Handled = true;
            return;
        }

        // 🗑️ Delete ve Shift+Delete Kısayolları
        if (e.Key == Key.Delete)
        {
            bool isShift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
            if (isShift)
            {
                // Shift + Delete: Diskten ve Listeden Kalıcı Olarak Silme Önerisi
                vm.DeleteDialog.RequestPermanentDelete();
                e.Handled = true;
            }
            else
            {
                // Delete: Yalnızca Listeden Kaldırma (Diskten Silmeden) Önerisi
                vm.DeleteDialog.RequestListOnlyDelete();
                e.Handled = true;
            }
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainViewModel vm)
        {
            vm.RequestSelectItem += item =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (DownloadsListBox != null)
                    {
                        DownloadsListBox.Selection.Clear();
                        DownloadsListBox.SelectedItems?.Add(item);
                        DownloadsListBox.ScrollIntoView(item);
                        DownloadsListBox.Focus();
                    }
                });
            };

            vm.RequestSelectAll += () =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (DownloadsListBox != null)
                    {
                        DownloadsListBox.Selection.Clear();
                        DownloadsListBox.Selection.SelectAll();
                        DownloadsListBox.Focus();
                    }
                });
            };
        }
    }

    private void OnDownloadsListBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.A && (e.KeyModifiers & KeyModifiers.Control) == KeyModifiers.Control)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.SelectAll();
                DownloadsListBox?.Selection.SelectAll();
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Delete)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.DeleteDialog.RequestDeleteItem(null);
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Space)
        {
            if (DataContext is MainViewModel vm && vm.Commands.ToggleStartPauseSelectedCommand.CanExecute(null))
            {
                vm.Commands.ToggleStartPauseSelectedCommand.Execute(null);
                e.Handled = true;
            }
        }
    }

    private void OnDownloadsListBoxPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
        {
            var source = e.Source as Visual;
            var listBoxItem = source?.FindAncestorOfType<ListBoxItem>();
            if (listBoxItem?.DataContext is DownloadItemViewModel clickedItem && DownloadsListBox != null)
            {
                var vm = DataContext as MainViewModel;
                var currentSelection = DownloadsListBox.SelectedItems?.OfType<DownloadItemViewModel>().ToList() 
                    ?? vm?.SelectedDownloads?.ToList() 
                    ?? new List<DownloadItemViewModel>();

                if (vm != null && currentSelection.Count <= 1 && vm.SelectedDownloads.Count > 1)
                {
                    currentSelection = vm.SelectedDownloads.ToList();
                }

                // Eğer sağ tıklanan öğe ZATEN çoklu seçimin bir parçasıysa, çoklu seçimi koru!
                if (currentSelection.Contains(clickedItem) && currentSelection.Count > 1)
                {
                    return;
                }

                // Aksi halde (sağ tıklanan öğe seçili grupta değil veya tek seçim varsa), seçimi bu tek öğeye odakla
                DownloadsListBox.Selection.Clear();
                DownloadsListBox.SelectedItems?.Add(clickedItem);
                DownloadsListBox.SelectedItem = clickedItem;
                if (vm != null)
                {
                    vm.SelectedDownload = clickedItem;
                    vm.SyncSelectedItems(new List<DownloadItemViewModel> { clickedItem });
                }
            }
        }
    }

    private void OnDownloadsListBoxSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel vm && DownloadsListBox?.SelectedItems != null)
        {
            vm.SyncSelectedItems(DownloadsListBox.SelectedItems);
        }
    }

    private void OnSpeedLimitButtonPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var point = e.GetCurrentPoint(sender as Visual ?? this);
        if (point.Properties.IsRightButtonPressed && !point.Properties.IsLeftButtonPressed)
        {
            if (DataContext is MainViewModel vm)
            {
                vm.Settings.OpenSpeedLimitSettings();
                e.Handled = true;
            }
        }
    }

    private void OnColumnThumbDragDelta(object? sender, VectorEventArgs e)
    {
        if (sender is Control thumb && thumb.Tag is string colName && DataContext is MainViewModel vm)
        {
            vm.Columns.AdjustColumnWidth(colName, e.Vector.X);
        }
    }

    private void OnColumnThumbDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Control thumb && thumb.Tag is string colName && DataContext is MainViewModel vm)
        {
            vm.Columns.ResetSingleColumnWidth(colName);
        }
    }

    private void OnThemeCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control c && c.Tag is string themeName && DataContext is MainViewModel vm)
        {
            vm.Appearance.SelectTheme(themeName);
        }
    }

    private void OnProgressCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control c && c.Tag is string styleName && DataContext is MainViewModel vm)
        {
            vm.Appearance.SelectProgressStyle(styleName);
        }
    }

    private DispatcherTimer? _progressPreviewTimer;
    private string? _activeHoveredProgressStyle;
    private double _hoverProgressValue;
    private int _pauseCounter;

    private void OnProgressCardPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Control c && c.Tag is string styleName && DataContext is MainViewModel vm)
        {
            _activeHoveredProgressStyle = styleName;
            _hoverProgressValue = 0;
            _pauseCounter = 0;

            if (_progressPreviewTimer == null)
            {
                _progressPreviewTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(20)
                };
                _progressPreviewTimer.Tick += OnProgressPreviewTimerTick;
            }
            _progressPreviewTimer.Start();
        }
    }

    private void OnProgressCardPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is Control c && c.Tag is string styleName && DataContext is MainViewModel vm)
        {
            if (_activeHoveredProgressStyle == styleName)
            {
                _activeHoveredProgressStyle = null;
                _progressPreviewTimer?.Stop();

                vm.Appearance.PreviewProgressKlasik = 65;
                vm.Appearance.PreviewProgressGradyan = 65;
                vm.Appearance.PreviewProgressNeon = 65;
                vm.Appearance.PreviewProgressInce = 65;
            }
        }
    }

    private void OnProgressPreviewTimerTick(object? sender, EventArgs e)
    {
        if (DataContext is not MainViewModel vm || _activeHoveredProgressStyle == null)
        {
            _progressPreviewTimer?.Stop();
            return;
        }

        if (_hoverProgressValue >= 100)
        {
            _pauseCounter++;
            if (_pauseCounter > 20) // 100%'de 400ms bekle ve baştan başla
            {
                _hoverProgressValue = 0;
                _pauseCounter = 0;
            }
        }
        else
        {
            _hoverProgressValue += 2.0; // ~1 saniyede %0'dan %100'e dolum
            if (_hoverProgressValue > 100) _hoverProgressValue = 100;
        }

        switch (_activeHoveredProgressStyle)
        {
            case "Klasik":
                vm.Appearance.PreviewProgressKlasik = _hoverProgressValue;
                break;
            case "Gradyan":
                vm.Appearance.PreviewProgressGradyan = _hoverProgressValue;
                break;
            case "Neon":
                vm.Appearance.PreviewProgressNeon = _hoverProgressValue;
                break;
            case "Ince":
                vm.Appearance.PreviewProgressInce = _hoverProgressValue;
                break;
        }
    }

    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;
    private const byte VK_MENU = 0x12;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
}