using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;

namespace FDownloader.App.ViewModels;

/// <summary>
/// İlk açılış sihirbazı.
/// </summary>
public partial class FirstRunWizardViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly DownloadManager _downloadManager;

    public FirstRunWizardViewModel(MainViewModel main, DownloadManager downloadManager)
    {
        _main = main;
        _downloadManager = downloadManager;
    }

    [ObservableProperty] private bool _isFirstRunWizardOpen;
    [ObservableProperty] private int _firstRunWizardStep = 1; // 1: Karşılama, 2: Klasör & Başlangıç, 3: Tarayıcı Eklentisi
    [ObservableProperty] private bool _isFirstRunWizardCompleted;

    public bool IsFirstRunWizardStep1 => FirstRunWizardStep == 1;
    public bool IsFirstRunWizardStep2 => FirstRunWizardStep == 2;
    public bool IsFirstRunWizardStep3 => FirstRunWizardStep == 3;
    public bool CanGoBackFirstRunWizard => FirstRunWizardStep > 1;
    public string FirstRunWizardStepIndicatorText => Loc.IsEnglish ? $"Step {FirstRunWizardStep} / 3" : $"Adım {FirstRunWizardStep} / 3";

    public string FirstRunWizardNextButtonText => FirstRunWizardStep >= 3 
        ? Loc["Wizard.Complete"] 
        : Loc["Wizard.Next"];

    partial void OnFirstRunWizardStepChanged(int value)
    {
        OnPropertyChanged(nameof(IsFirstRunWizardStep1));
        OnPropertyChanged(nameof(IsFirstRunWizardStep2));
        OnPropertyChanged(nameof(IsFirstRunWizardStep3));
        OnPropertyChanged(nameof(CanGoBackFirstRunWizard));
        OnPropertyChanged(nameof(FirstRunWizardStepIndicatorText));
        OnPropertyChanged(nameof(FirstRunWizardNextButtonText));
    }

    /// <summary>Sihirbaz daha önce tamamlanmadıysa ilk açılışta gösterir.</summary>
    public void LoadFirstRunWizardState()
    {
        var firstRunCompletedStr = _downloadManager.GetSetting(SettingKeys.FirstRunCompleted);
        if (bool.TryParse(firstRunCompletedStr, out var frc) && frc)
        {
            IsFirstRunWizardCompleted = true;
            IsFirstRunWizardOpen = false;
        }
        else
        {
            IsFirstRunWizardCompleted = false;
            IsFirstRunWizardOpen = true;
            FirstRunWizardStep = 1;
        }
    }

    [RelayCommand]
    public void OpenFirstRunWizard()
    {
        FirstRunWizardStep = 1;
        IsFirstRunWizardOpen = true;
    }

    [RelayCommand]
    public void NextFirstRunWizardStep()
    {
        if (FirstRunWizardStep < 3)
        {
            FirstRunWizardStep++;
        }
        else
        {
            CompleteFirstRunWizard();
        }
    }

    [RelayCommand]
    public void PreviousFirstRunWizardStep()
    {
        if (FirstRunWizardStep > 1)
        {
            FirstRunWizardStep--;
        }
    }

    [RelayCommand]
    public void CompleteFirstRunWizard()
    {
        IsFirstRunWizardOpen = false;
        IsFirstRunWizardCompleted = true;

        // Ayarları kalıcı kaydet
        _downloadManager.SetSetting(SettingKeys.FirstRunCompleted, "True");
        _main.Settings.SaveSettings();

        _main.ShowNotification(
            "🎉 Hoş Geldiniz!",
            "FDownloader kurulum ve başlangıç ayarlarınız tamamlandı. Keyifli indirmeler dileriz!",
            null,
            "🚀",
            CompletionSound.Notify);
    }

    [RelayCommand]
    public void SkipFirstRunWizard()
    {
        CompleteFirstRunWizard();
    }
}
