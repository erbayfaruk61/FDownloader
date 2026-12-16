namespace FDownloader.App.ViewModels;

public sealed class PendingDownloadRequest
{
    public string Url { get; set; } = string.Empty;
    public string SaveDir { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public bool IsMedia { get; set; }
    public bool IsTorrent { get; set; }
    public bool IsMp3 { get; set; }
    public bool IsPlaylist { get; set; }
    public string? Referrer { get; set; }
    public string? Cookies { get; set; }
    public string? UserAgent { get; set; }
    public string? FileBase64 { get; set; }
    public List<TorrentFileSelection>? TorrentFiles { get; set; }
    public string? FormatSpecifier { get; set; }
    public bool StopSeedingImmediately { get; set; }
    public double? SeedRatioLimit { get; set; }
}
