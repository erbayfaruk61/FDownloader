namespace FDownloader.App.ViewModels;

public class TempFileInfoItem : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public string FullPath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string FileSizeDisplay { get; set; } = string.Empty;
    public string LastModifiedDisplay { get; set; } = string.Empty;
    private bool _isSelected = true;
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
}
