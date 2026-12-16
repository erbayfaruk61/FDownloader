using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FDownloader.App.ViewModels;

/// <summary>
/// İndirme listesi sütunlarının görünürlüğü ve genişlikleri.
/// </summary>
public partial class ColumnsViewModel : ViewModelBase
{
    [ObservableProperty] private bool _showColCategory = true;
    [ObservableProperty] private bool _showColSize = true;
    [ObservableProperty] private bool _showColProgress = true;
    [ObservableProperty] private bool _showColSpeed = true;
    [ObservableProperty] private bool _showColMaxSpeed = true;
    [ObservableProperty] private bool _showColEta = true;
    [ObservableProperty] private bool _showColPeers = true;
    [ObservableProperty] private bool _showColStatus = true;
    [ObservableProperty] private double _colNameWidth = 220;
    [ObservableProperty] private double _colSizeWidth = 85;
    [ObservableProperty] private double _colProgressWidth = 110;
    [ObservableProperty] private double _colSpeedWidth = 95;
    [ObservableProperty] private double _colMaxSpeedWidth = 80;
    [ObservableProperty] private double _colEtaWidth = 100;
    [ObservableProperty] private double _colPeersWidth = 150;
    [ObservableProperty] private double _colStatusWidth = 120;

    public void AdjustColumnWidth(string columnName, double deltaX)
    {
        switch (columnName)
        {
            case "Name":
                ColNameWidth = Math.Max(100, ColNameWidth + deltaX);
                break;
            case "Size":
                ColSizeWidth = Math.Max(50, ColSizeWidth + deltaX);
                break;
            case "Progress":
                ColProgressWidth = Math.Max(70, ColProgressWidth + deltaX);
                break;
            case "Speed":
                ColSpeedWidth = Math.Max(50, ColSpeedWidth + deltaX);
                break;
            case "MaxSpeed":
                ColMaxSpeedWidth = Math.Max(50, ColMaxSpeedWidth + deltaX);
                break;
            case "Eta":
                ColEtaWidth = Math.Max(60, ColEtaWidth + deltaX);
                break;
            case "Peers":
                ColPeersWidth = Math.Max(50, ColPeersWidth + deltaX);
                break;
            case "Status":
                ColStatusWidth = Math.Max(50, ColStatusWidth + deltaX);
                break;
        }
    }

    public void ResetSingleColumnWidth(string columnName)
    {
        switch (columnName)
        {
            case "Name": ColNameWidth = 260; break;
            case "Size": ColSizeWidth = 95; break;
            case "Progress": ColProgressWidth = 130; break;
            case "Speed": ColSpeedWidth = 95; break;
            case "MaxSpeed": ColMaxSpeedWidth = 90; break;
            case "Eta": ColEtaWidth = 100; break;
            case "Peers": ColPeersWidth = 150; break;
            case "Status": ColStatusWidth = 120; break;
        }
    }

    [RelayCommand]
    public void ResetColumnWidths()
    {
        ColNameWidth = 260;
        ColSizeWidth = 95;
        ColProgressWidth = 130;
        ColSpeedWidth = 95;
        ColMaxSpeedWidth = 90;
        ColEtaWidth = 100;
        ColPeersWidth = 150;
        ColStatusWidth = 120;
        ShowColCategory = true;
        ShowColSize = true;
        ShowColProgress = true;
        ShowColSpeed = true;
        ShowColMaxSpeed = true;
        ShowColEta = true;
        ShowColPeers = true;
        ShowColStatus = true;
    }
}
