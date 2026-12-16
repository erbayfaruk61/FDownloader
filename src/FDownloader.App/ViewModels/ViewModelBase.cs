using CommunityToolkit.Mvvm.ComponentModel;
using FDownloader.Core.Localization;

namespace FDownloader.App.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    /// <summary>Arayüz metinleri (çoklu dil).</summary>
    public LocalizationService Loc => LocalizationService.Instance;

    /// <summary>Tüm bağlamaları yeniler (ör. dil değiştiğinde).</summary>
    public virtual void RefreshAllBindings() => OnPropertyChanged(string.Empty);
}
