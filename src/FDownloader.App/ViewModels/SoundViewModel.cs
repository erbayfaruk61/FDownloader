using CommunityToolkit.Mvvm.Input;
using FDownloader.App.Services;
using FDownloader.Core.Config;
using FDownloader.Core.Manager;

namespace FDownloader.App.ViewModels;

/// <summary>
/// İndirme tamamlanma sesi seçimi.
/// </summary>
public partial class SoundViewModel : ViewModelBase
{
    private readonly DownloadManager _downloadManager;

    public SoundViewModel(DownloadManager downloadManager)
    {
        _downloadManager = downloadManager;
    }

    private CompletionSound _currentCompletionSound = CompletionSound.Notify;

    public bool IsSoundNotify
    {
        get => _currentCompletionSound == CompletionSound.Notify;
        set { if (value) SetCompletionSound(CompletionSound.Notify); }
    }

    public bool IsSoundChimes
    {
        get => _currentCompletionSound == CompletionSound.Chimes;
        set { if (value) SetCompletionSound(CompletionSound.Chimes); }
    }

    public bool IsSoundDing
    {
        get => _currentCompletionSound == CompletionSound.Ding;
        set { if (value) SetCompletionSound(CompletionSound.Ding); }
    }

    public bool IsSoundTada
    {
        get => _currentCompletionSound == CompletionSound.Tada;
        set { if (value) SetCompletionSound(CompletionSound.Tada); }
    }

    public bool IsSoundChord
    {
        get => _currentCompletionSound == CompletionSound.Chord;
        set { if (value) SetCompletionSound(CompletionSound.Chord); }
    }

    public bool IsSoundSessiz
    {
        get => _currentCompletionSound == CompletionSound.Sessiz;
        set { if (value) SetCompletionSound(CompletionSound.Sessiz); }
    }

    public CompletionSound CurrentSound => _currentCompletionSound;

    public void LoadSoundSettings()
    {
        var savedSoundStr = _downloadManager.GetSetting(SettingKeys.CompletionSound);
        if (int.TryParse(savedSoundStr, out var savedSoundInt) && Enum.IsDefined(typeof(CompletionSound), savedSoundInt))
        {
            _currentCompletionSound = (CompletionSound)savedSoundInt;
        }
    }

    public void SaveSoundSettings()
    {
        _downloadManager.SetSetting(SettingKeys.CompletionSound, ((int)_currentCompletionSound).ToString());
    }

    public void SetCompletionSound(CompletionSound sound)
    {
        _currentCompletionSound = sound;
        OnPropertyChanged(nameof(IsSoundNotify));
        OnPropertyChanged(nameof(IsSoundChimes));
        OnPropertyChanged(nameof(IsSoundDing));
        OnPropertyChanged(nameof(IsSoundTada));
        OnPropertyChanged(nameof(IsSoundChord));
        OnPropertyChanged(nameof(IsSoundSessiz));
        _downloadManager.SetSetting(SettingKeys.CompletionSound, ((int)sound).ToString());
    }

    [RelayCommand]
    public void PlayTestCurrentSound()
    {
        SoundPlayerService.Play(_currentCompletionSound);
    }

    [RelayCommand]
    public void PlaySpecificSound(string soundName)
    {
        if (Enum.TryParse<CompletionSound>(soundName, out var sound))
        {
            SetCompletionSound(sound);
            SoundPlayerService.Play(sound);
        }
    }
}
