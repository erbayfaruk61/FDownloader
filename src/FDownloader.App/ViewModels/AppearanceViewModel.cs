using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;

namespace FDownloader.App.ViewModels;

/// <summary>
/// Görünüm: tema paletleri, ilerleme çubuğu stili ve dil seçimi.
/// </summary>
public partial class AppearanceViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public AppearanceViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private double _previewProgressKlasik = 65;
    [ObservableProperty] private double _previewProgressGradyan = 65;
    [ObservableProperty] private double _previewProgressNeon = 65;
    [ObservableProperty] private double _previewProgressInce = 65;
    private ProgressBarStyleKey _progressBarStyleKey = ProgressBarStyleKey.Klasik;

    public bool IsProgressStyleKlasik
    {
        get => _progressBarStyleKey == ProgressBarStyleKey.Klasik;
        set { if (value) SetProgressBarStyle(ProgressBarStyleKey.Klasik); }
    }

    public bool IsProgressStyleGradyan
    {
        get => _progressBarStyleKey == ProgressBarStyleKey.Gradyan;
        set { if (value) SetProgressBarStyle(ProgressBarStyleKey.Gradyan); }
    }

    public bool IsProgressStyleNeon
    {
        get => _progressBarStyleKey == ProgressBarStyleKey.Neon;
        set { if (value) SetProgressBarStyle(ProgressBarStyleKey.Neon); }
    }

    public bool IsProgressStyleInce
    {
        get => _progressBarStyleKey == ProgressBarStyleKey.Ince;
        set { if (value) SetProgressBarStyle(ProgressBarStyleKey.Ince); }
    }

    // 1. Okyanus Mavisi (Varsayılan)
    private const string OceanBlueWindowBg = "#06121E";

    private const string OceanBlueToolbarBg = "#0C2238";
    private const string OceanBlueSidebarBg = "#091B2E";
    private const string OceanBlueCardBg = "#102F4E";
    private const string OceanBlueTableHeaderBg = "#0E2741";
    private const string OceanBlueDetailBg = "#081726";
    private const string OceanBlueStatusBarBg = "#0C2238";
    private const string OceanBlueBorderColor = "#0284C7";
    private const string OceanBlueForeground = "#E0F2FE";
    private const string OceanBlueTextSecondary = "#7DD3FC";
    private const string OceanBlueAccent = "#0EA5E9";
    private const string OceanBlueAccentFg = "#FFFFFF";
    private const string OceanBlueSpeedGraphPanelBg = "#0A1C2E";
    private const string OceanBlueSpeedGraphInnerBg = "#05101C";

    // 2. Siber Mor
    private const string CyberPurpleWindowBg = "#12071C";

    private const string CyberPurpleToolbarBg = "#210E36";
    private const string CyberPurpleSidebarBg = "#19092B";
    private const string CyberPurpleCardBg = "#2D1449";
    private const string CyberPurpleTableHeaderBg = "#240F3D";
    private const string CyberPurpleDetailBg = "#150824";
    private const string CyberPurpleStatusBarBg = "#210E36";
    private const string CyberPurpleBorderColor = "#8B5CF6";
    private const string CyberPurpleForeground = "#F5EEFD";
    private const string CyberPurpleTextSecondary = "#D8B4FE";
    private const string CyberPurpleAccent = "#A855F7";
    private const string CyberPurpleAccentFg = "#FFFFFF";
    private const string CyberPurpleSpeedGraphPanelBg = "#1B0A2E";
    private const string CyberPurpleSpeedGraphInnerBg = "#0D0317";

    // 3. Platin Gri (Aydınlık gibi ama daha mat/gri tonlar)
    private const string PlatinumGrayWindowBg = "#D8DCE3";

    private const string PlatinumGrayToolbarBg = "#E5E9F0";
    private const string PlatinumGraySidebarBg = "#CED4DE";
    private const string PlatinumGrayCardBg = "#EAEFF5";
    private const string PlatinumGrayTableHeaderBg = "#C5CBD6";
    private const string PlatinumGrayDetailBg = "#D8DCE3";
    private const string PlatinumGrayStatusBarBg = "#E5E9F0";
    private const string PlatinumGrayBorderColor = "#9CA3AF";
    private const string PlatinumGrayForeground = "#111827";
    private const string PlatinumGrayTextSecondary = "#4B5563";
    private const string PlatinumGrayAccent = "#0284C7";
    private const string PlatinumGrayAccentFg = "#FFFFFF";
    private const string PlatinumGraySpeedGraphPanelBg = "#C5CBD6";
    private const string PlatinumGraySpeedGraphInnerBg = "#EAEFF5";

    // 4. Aydınlık (Ferah & Temiz)
    private const string LightCleanWindowBg = "#F8FAFC";

    private const string LightCleanToolbarBg = "#FFFFFF";
    private const string LightCleanSidebarBg = "#F1F5F9";
    private const string LightCleanCardBg = "#FFFFFF";
    private const string LightCleanTableHeaderBg = "#E2E8F0";
    private const string LightCleanDetailBg = "#F8FAFC";
    private const string LightCleanStatusBarBg = "#FFFFFF";
    private const string LightCleanBorderColor = "#CBD5E1";
    private const string LightCleanForeground = "#0F172A";
    private const string LightCleanTextSecondary = "#64748B";
    private const string LightCleanAccent = "#0284C7";
    private const string LightCleanAccentFg = "#FFFFFF";
    private const string LightCleanSpeedGraphPanelBg = "#E2E8F0";
    private const string LightCleanSpeedGraphInnerBg = "#FFFFFF";

    // Canlı Tema Özellikleri (UI Bindingleri - Varsayılan: Okyanus)
    [ObservableProperty] private string _themeWindowBg = OceanBlueWindowBg;

    [ObservableProperty] private string _themeToolbarBg = OceanBlueToolbarBg;
    [ObservableProperty] private string _themeSidebarBg = OceanBlueSidebarBg;
    [ObservableProperty] private string _themeCardBg = OceanBlueCardBg;
    [ObservableProperty] private string _themeTableHeaderBg = OceanBlueTableHeaderBg;
    [ObservableProperty] private string _themeDetailBg = OceanBlueDetailBg;
    [ObservableProperty] private string _themeStatusBarBg = OceanBlueStatusBarBg;
    [ObservableProperty] private string _themeBorderColor = OceanBlueBorderColor;
    [ObservableProperty] private string _themeForeground = OceanBlueForeground;
    [ObservableProperty] private string _themeTextSecondary = OceanBlueTextSecondary;
    [ObservableProperty] private string _themeAccentBg = OceanBlueAccent;
    [ObservableProperty] private string _themeAccentFg = OceanBlueAccentFg;
    [ObservableProperty] private string _themeSpeedGraphPanelBg = OceanBlueSpeedGraphPanelBg;
    [ObservableProperty] private string _themeSpeedGraphInnerBg = OceanBlueSpeedGraphInnerBg;
    [ObservableProperty] private string _themeSpeedCurrentBadgeBg = "#1A10B981";
    [ObservableProperty] private string _themeSpeedCurrentBadgeBorder = "#10B981";
    [ObservableProperty] private string _themeSpeedCurrentLabelFg = "#6EE7B7";
    [ObservableProperty] private string _themeSpeedCurrentValueFg = "#10B981";
    [ObservableProperty] private string _themeSpeedMaxBadgeBg = "#1A8B5CF6";
    [ObservableProperty] private string _themeSpeedMaxBadgeBorder = "#8B5CF6";
    [ObservableProperty] private string _themeSpeedMaxLabelFg = "#C4B5FD";
    [ObservableProperty] private string _themeSpeedMaxValueFg = "#A78BFA";
    [ObservableProperty] private string _themeSpeedMaxColFg = "#6EE7B7";
    private AppThemeMode _currentThemeMode = AppThemeMode.OceanBlue;
    private AppThemeMode _savedThemeMode = AppThemeMode.OceanBlue;

    public bool IsThemeOceanBlue
    {
        get => _currentThemeMode == AppThemeMode.OceanBlue;
        set { if (value) SetThemeMode(AppThemeMode.OceanBlue); }
    }

    public bool IsThemeCyberPurple
    {
        get => _currentThemeMode == AppThemeMode.CyberPurple;
        set { if (value) SetThemeMode(AppThemeMode.CyberPurple); }
    }

    public bool IsThemePlatinumGray
    {
        get => _currentThemeMode == AppThemeMode.PlatinumGray;
        set { if (value) SetThemeMode(AppThemeMode.PlatinumGray); }
    }

    public bool IsThemeLightClean
    {
        get => _currentThemeMode == AppThemeMode.LightClean;
        set { if (value) SetThemeMode(AppThemeMode.LightClean); }
    }

    public bool IsThemeHighContrast
    {
        get => _currentThemeMode == AppThemeMode.HighContrast;
        set { if (value) SetThemeMode(AppThemeMode.HighContrast); }
    }

    public bool IsLanguageTurkish
    {
        get => Loc.IsTurkish;
        set
        {
            if (value)
            {
                _main.SetAppLanguage(FDownloader.Core.Localization.LocalizationService.DefaultLanguage);
            }
        }
    }

    public bool IsLanguageEnglish
    {
        get => Loc.IsEnglish;
        set
        {
            if (value)
            {
                _main.SetAppLanguage(FDownloader.Core.Localization.LocalizationService.EnglishLanguage);
            }
        }
    }

    internal void SetProgressBarStyle(ProgressBarStyleKey style)
    {
        _progressBarStyleKey = style;
        OnPropertyChanged(nameof(IsProgressStyleKlasik));
        OnPropertyChanged(nameof(IsProgressStyleGradyan));
        OnPropertyChanged(nameof(IsProgressStyleNeon));
        OnPropertyChanged(nameof(IsProgressStyleInce));
        _downloadManager.SetSetting(SettingKeys.ProgressBarStyle, ((int)style).ToString());
    }

    [RelayCommand]
    public void SelectProgressStyle(string styleName)
    {
        if (Enum.TryParse<ProgressBarStyleKey>(styleName, true, out var style))
        {
            SetProgressBarStyle(style);
        }
    }

    [RelayCommand]
    public void SelectTheme(string themeName)
    {
        if (Enum.TryParse<AppThemeMode>(themeName, true, out var mode))
        {
            SetThemeMode(mode);
        }
    }

    public void SetThemeMode(AppThemeMode mode)
    {
        _currentThemeMode = mode;
        OnPropertyChanged(nameof(IsThemeOceanBlue));
        OnPropertyChanged(nameof(IsThemeCyberPurple));
        OnPropertyChanged(nameof(IsThemePlatinumGray));
        OnPropertyChanged(nameof(IsThemeLightClean));
        OnPropertyChanged(nameof(IsThemeHighContrast));
        ApplyThemeMode(mode);
    }

    /// <summary>Ayar penceresinde iptal edilirse geri dönülecek temayı saklar.</summary>
    public void RememberCurrentTheme() => _savedThemeMode = _currentThemeMode;

    public void ReapplyTheme() => ApplyThemeMode(_currentThemeMode);

    /// <summary>Kaydedilmemiş tema önizlemesini geri alır.</summary>
    public void RestoreRememberedTheme()
    {
        if (_currentThemeMode != _savedThemeMode)
        {
            SetThemeMode(_savedThemeMode);
        }
    }

    public void LoadAppearanceSettings()
    {
        var savedStyleStr = _downloadManager.GetSetting(SettingKeys.ProgressBarStyle);
        if (int.TryParse(savedStyleStr, out var savedStyleInt) && Enum.IsDefined(typeof(ProgressBarStyleKey), savedStyleInt))
        {
            _progressBarStyleKey = (ProgressBarStyleKey)savedStyleInt;
        }
        var savedThemeStr = _downloadManager.GetSetting(SettingKeys.ThemeMode);
        if (int.TryParse(savedThemeStr, out var savedThemeInt) && Enum.IsDefined(typeof(AppThemeMode), savedThemeInt))
        {
            _currentThemeMode = (AppThemeMode)savedThemeInt;
        }
        RememberCurrentTheme();
        ApplyThemeMode(_currentThemeMode);
    }

    public void SaveAppearanceSettings()
    {
        _downloadManager.SetSetting(SettingKeys.ProgressBarStyle, ((int)_progressBarStyleKey).ToString());
        _downloadManager.SetSetting(SettingKeys.ThemeMode, ((int)_currentThemeMode).ToString());
    }

    private void ApplyThemeMode(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.OceanBlue:
                ThemeWindowBg = OceanBlueWindowBg;
                ThemeToolbarBg = OceanBlueToolbarBg;
                ThemeSidebarBg = OceanBlueSidebarBg;
                ThemeCardBg = OceanBlueCardBg;
                ThemeTableHeaderBg = OceanBlueTableHeaderBg;
                ThemeDetailBg = OceanBlueDetailBg;
                ThemeStatusBarBg = OceanBlueStatusBarBg;
                ThemeBorderColor = OceanBlueBorderColor;
                ThemeForeground = OceanBlueForeground;
                ThemeTextSecondary = OceanBlueTextSecondary;
                ThemeAccentBg = OceanBlueAccent;
                ThemeAccentFg = OceanBlueAccentFg;
                ThemeSpeedGraphPanelBg = OceanBlueSpeedGraphPanelBg;
                ThemeSpeedGraphInnerBg = OceanBlueSpeedGraphInnerBg;
                ThemeSpeedCurrentBadgeBg = "#1A10B981";
                ThemeSpeedCurrentBadgeBorder = "#10B981";
                ThemeSpeedCurrentLabelFg = "#6EE7B7";
                ThemeSpeedCurrentValueFg = "#10B981";
                ThemeSpeedMaxBadgeBg = "#1A8B5CF6";
                ThemeSpeedMaxBadgeBorder = "#8B5CF6";
                ThemeSpeedMaxLabelFg = "#C4B5FD";
                ThemeSpeedMaxValueFg = "#A78BFA";
                ThemeSpeedMaxColFg = "#6EE7B7";
                break;
            case AppThemeMode.CyberPurple:
                ThemeWindowBg = CyberPurpleWindowBg;
                ThemeToolbarBg = CyberPurpleToolbarBg;
                ThemeSidebarBg = CyberPurpleSidebarBg;
                ThemeCardBg = CyberPurpleCardBg;
                ThemeTableHeaderBg = CyberPurpleTableHeaderBg;
                ThemeDetailBg = CyberPurpleDetailBg;
                ThemeStatusBarBg = CyberPurpleStatusBarBg;
                ThemeBorderColor = CyberPurpleBorderColor;
                ThemeForeground = CyberPurpleForeground;
                ThemeTextSecondary = CyberPurpleTextSecondary;
                ThemeAccentBg = CyberPurpleAccent;
                ThemeAccentFg = CyberPurpleAccentFg;
                ThemeSpeedGraphPanelBg = CyberPurpleSpeedGraphPanelBg;
                ThemeSpeedGraphInnerBg = CyberPurpleSpeedGraphInnerBg;
                ThemeSpeedCurrentBadgeBg = "#1A10B981";
                ThemeSpeedCurrentBadgeBorder = "#10B981";
                ThemeSpeedCurrentLabelFg = "#6EE7B7";
                ThemeSpeedCurrentValueFg = "#10B981";
                ThemeSpeedMaxBadgeBg = "#1A8B5CF6";
                ThemeSpeedMaxBadgeBorder = "#8B5CF6";
                ThemeSpeedMaxLabelFg = "#C4B5FD";
                ThemeSpeedMaxValueFg = "#A78BFA";
                ThemeSpeedMaxColFg = "#6EE7B7";
                break;
            case AppThemeMode.PlatinumGray:
                ThemeWindowBg = PlatinumGrayWindowBg;
                ThemeToolbarBg = PlatinumGrayToolbarBg;
                ThemeSidebarBg = PlatinumGraySidebarBg;
                ThemeCardBg = PlatinumGrayCardBg;
                ThemeTableHeaderBg = PlatinumGrayTableHeaderBg;
                ThemeDetailBg = PlatinumGrayDetailBg;
                ThemeStatusBarBg = PlatinumGrayStatusBarBg;
                ThemeBorderColor = PlatinumGrayBorderColor;
                ThemeForeground = PlatinumGrayForeground;
                ThemeTextSecondary = PlatinumGrayTextSecondary;
                ThemeAccentBg = PlatinumGrayAccent;
                ThemeAccentFg = PlatinumGrayAccentFg;
                ThemeSpeedGraphPanelBg = PlatinumGraySpeedGraphPanelBg;
                ThemeSpeedGraphInnerBg = PlatinumGraySpeedGraphInnerBg;
                ThemeSpeedCurrentBadgeBg = "#D1FAE5";
                ThemeSpeedCurrentBadgeBorder = "#059669";
                ThemeSpeedCurrentLabelFg = "#065F46";
                ThemeSpeedCurrentValueFg = "#047857";
                ThemeSpeedMaxBadgeBg = "#EDE9FE";
                ThemeSpeedMaxBadgeBorder = "#7C3AED";
                ThemeSpeedMaxLabelFg = "#5B21B6";
                ThemeSpeedMaxValueFg = "#6D28D9";
                ThemeSpeedMaxColFg = "#047857";
                break;
            case AppThemeMode.LightClean:
                ThemeWindowBg = LightCleanWindowBg;
                ThemeToolbarBg = LightCleanToolbarBg;
                ThemeSidebarBg = LightCleanSidebarBg;
                ThemeCardBg = LightCleanCardBg;
                ThemeTableHeaderBg = LightCleanTableHeaderBg;
                ThemeDetailBg = LightCleanDetailBg;
                ThemeStatusBarBg = LightCleanStatusBarBg;
                ThemeBorderColor = LightCleanBorderColor;
                ThemeForeground = LightCleanForeground;
                ThemeTextSecondary = LightCleanTextSecondary;
                ThemeAccentBg = LightCleanAccent;
                ThemeAccentFg = LightCleanAccentFg;
                ThemeSpeedGraphPanelBg = LightCleanSpeedGraphPanelBg;
                ThemeSpeedGraphInnerBg = LightCleanSpeedGraphInnerBg;
                ThemeSpeedCurrentBadgeBg = "#ECFDF5";
                ThemeSpeedCurrentBadgeBorder = "#10B981";
                ThemeSpeedCurrentLabelFg = "#065F46";
                ThemeSpeedCurrentValueFg = "#047857";
                ThemeSpeedMaxBadgeBg = "#F5F3FF";
                ThemeSpeedMaxBadgeBorder = "#8B5CF6";
                ThemeSpeedMaxLabelFg = "#5B21B6";
                ThemeSpeedMaxValueFg = "#6D28D9";
                ThemeSpeedMaxColFg = "#059669";
                break;
            default:
                ThemeWindowBg = OceanBlueWindowBg;
                ThemeToolbarBg = OceanBlueToolbarBg;
                ThemeSidebarBg = OceanBlueSidebarBg;
                ThemeCardBg = OceanBlueCardBg;
                ThemeTableHeaderBg = OceanBlueTableHeaderBg;
                ThemeDetailBg = OceanBlueDetailBg;
                ThemeStatusBarBg = OceanBlueStatusBarBg;
                ThemeBorderColor = OceanBlueBorderColor;
                ThemeForeground = OceanBlueForeground;
                ThemeTextSecondary = OceanBlueTextSecondary;
                ThemeAccentBg = OceanBlueAccent;
                ThemeAccentFg = OceanBlueAccentFg;
                ThemeSpeedGraphPanelBg = OceanBlueSpeedGraphPanelBg;
                ThemeSpeedGraphInnerBg = OceanBlueSpeedGraphInnerBg;
                ThemeSpeedCurrentBadgeBg = "#1A10B981";
                ThemeSpeedCurrentBadgeBorder = "#10B981";
                ThemeSpeedCurrentLabelFg = "#6EE7B7";
                ThemeSpeedCurrentValueFg = "#10B981";
                ThemeSpeedMaxBadgeBg = "#1A8B5CF6";
                ThemeSpeedMaxBadgeBorder = "#8B5CF6";
                ThemeSpeedMaxLabelFg = "#C4B5FD";
                ThemeSpeedMaxValueFg = "#A78BFA";
                ThemeSpeedMaxColFg = "#6EE7B7";
                break;
            case AppThemeMode.HighContrast:
                ThemeWindowBg = "#000000";
                ThemeToolbarBg = "#000000";
                ThemeSidebarBg = "#000000";
                ThemeCardBg = "#000000";
                ThemeTableHeaderBg = "#000000";
                ThemeDetailBg = "#000000";
                ThemeStatusBarBg = "#000000";
                ThemeBorderColor = "#FFFFFF";
                ThemeForeground = "#FFFFFF";
                ThemeTextSecondary = "#FFFF00";
                ThemeAccentBg = "#FFFF00";
                ThemeAccentFg = "#000000";
                ThemeSpeedGraphPanelBg = "#000000";
                ThemeSpeedGraphInnerBg = "#000000";
                ThemeSpeedCurrentBadgeBg = "#000000";
                ThemeSpeedCurrentBadgeBorder = "#00FF00";
                ThemeSpeedCurrentLabelFg = "#00FF00";
                ThemeSpeedCurrentValueFg = "#00FF00";
                ThemeSpeedMaxBadgeBg = "#000000";
                ThemeSpeedMaxBadgeBorder = "#00FFFF";
                ThemeSpeedMaxLabelFg = "#00FFFF";
                ThemeSpeedMaxValueFg = "#00FFFF";
                ThemeSpeedMaxColFg = "#00FF00";
                break;
        }
        try
        {
            if (Avalonia.Application.Current is Avalonia.Application app)
            {
                app.RequestedThemeVariant = (mode is AppThemeMode.LightClean or AppThemeMode.PlatinumGray) 
                    ? Avalonia.Styling.ThemeVariant.Light 
                    : Avalonia.Styling.ThemeVariant.Dark;
            }
        }
        catch { }
    }
}
