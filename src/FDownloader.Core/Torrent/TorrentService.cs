using System.Collections.Concurrent;
using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;
using MonoTorrent;
using MonoTorrent.Client;
using MonoTorrent.Connections;
using MonoTorrent.PiecePicking;
using Microsoft.Extensions.Logging;
using FDownloader.Core.Domain;
using FDownloader.Core.Events;
using FDownloader.Core.Network;
using FDownloader.Core.Utilities;

namespace FDownloader.Core.Torrent;

/// <summary>
/// BitTorrent protokolü üzerinden dosya/klasör indirmelerini yönetir.
/// MonoTorrent kütüphanesini kullanarak gelişmiş torrent yönetimi sağlar.
/// </summary>
public sealed class TorrentService : IAsyncDisposable
{
    private readonly ClientEngine _engine;
    private readonly DownloadEventBus _eventBus;
    private readonly ILogger<TorrentService> _logger;
    private readonly Dictionary<long, TorrentManager> _activeManagers = new();
    private readonly Dictionary<long, TorrentDetails> _lastKnownDetails = new();
    private readonly HashSet<long> _metadataNotifiedTasks = new();
    private readonly HashSet<long> _completedNotifiedTasks = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<long, bool> _errorNotifiedTasks = new();
    private readonly ConcurrentDictionary<long, bool> _sequentialTasks = new();
    private readonly Dictionary<long, List<(int Index, Priority Priority)>> _pendingFilePriorities = new();
    private readonly string _downloadDirectory;
    private readonly string _cacheDirectory;
    private readonly CancellationTokenSource _cts = new();
    private TorrentSettings _settings;

    /// <summary>
    /// Tracker içermeyen saf magnet linkleri veya az tracker'lı torrentler için global açık tracker havuzu.
    /// Ubuntu, Linux dağıtımları ve genel torrentler için yüksek hızlı eş bulma sağlar.
    /// </summary>
    public static readonly string[] DefaultFallbackTrackers = new[]
    {
        "udp://tracker.opentrackr.org:1337/announce",
        "udp://open.demonii.com:1337/announce",
        "udp://open.stealth.si:80/announce",
        "udp://tracker.torrent.eu.org:451/announce",
        "udp://explodie.org:6969/announce",
        "udp://tracker.openbittorrent.com:6969/announce",
        "http://tracker.openbittorrent.com:80/announce",
        "udp://opentracker.i2p.rocks:6969/announce",
        "udp://tracker.internetwarriors.net:1337/announce",
        "udp://p4p.arenabg.com:1337/announce",
        "http://torrent.ubuntu.com:6969/announce",
        "https://torrent.ubuntu.com/announce"
    };

    public TorrentSettings Settings => _settings;

    public TorrentService(
        DownloadEventBus eventBus,
        ILogger<TorrentService> logger,
        string? downloadDirectory = null,
        TorrentSettings? settings = null,
        string? cacheDirectory = null)
    {
        _eventBus = eventBus;
        _logger = logger;
        _settings = settings ?? new TorrentSettings();
        _downloadDirectory = downloadDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        _cacheDirectory = cacheDirectory ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "torrent_cache");
        Directory.CreateDirectory(_cacheDirectory);

        var engineSettings = CreateEngineSettings(_settings);
        _engine = new ClientEngine(engineSettings);
        _ = MonitorTorrentsLoopAsync(_cts.Token);
    }

    private MonoTorrent.Client.TorrentSettings CreateTorrentSettings()
    {
        var dlLimit = _currentDlLimit > 0 ? (int)Math.Min(int.MaxValue, _currentDlLimit) : 0;
        var ulLimit = _currentUlLimit > 0 ? (int)Math.Min(int.MaxValue, _currentUlLimit) : 0;

        return new MonoTorrent.Client.TorrentSettingsBuilder
        {
            MaximumConnections = Math.Max(100, _settings.MaxConnectionsPerTorrent),
            MaximumDownloadRate = dlLimit,
            MaximumUploadRate = ulLimit
        }.ToSettings();
    }

    private EngineSettings CreateEngineSettings(TorrentSettings settings)
    {
        var builder = new EngineSettingsBuilder
        {
            AllowPortForwarding = settings.EnableUpnp,
            AllowLocalPeerDiscovery = settings.EnableLsd,
            AutoSaveLoadFastResume = true,
            CacheDirectory = _cacheDirectory,
            MaximumConnections = Math.Max(250, settings.MaxConnectionsTotal),
            MaximumHalfOpenConnections = 60,
            DiskCacheBytes = 64 * 1024 * 1024
        };

        // Ağ Adaptörü Bağlama & VPN Kill-Switch Mantığı
        var (bindIp, isKillSwitchActive) = TorrentSecurityValidator.EvaluateNetworkBinding(settings.NetworkInterfaceId, _logger);
        if (isKillSwitchActive)
        {
            _logger.LogWarning("VPN Kill-Switch devreye alındı. Torrent trafiği Loopback arayüzüne kilitlendi.");
        }

        if (settings.ListeningPort > 0)
        {
            builder.ListenEndPoints = new Dictionary<string, IPEndPoint>
            {
                { "ipv4", new IPEndPoint(bindIp, settings.ListeningPort) }
            };

            if (settings.EnableDht)
            {
                builder.DhtEndPoint = new IPEndPoint(bindIp, settings.ListeningPort);
                builder.AutoSaveLoadDhtCache = true;
            }
        }

        var encList = settings.EncryptionMode switch
        {
            1 => new List<EncryptionType> { EncryptionType.RC4Full, EncryptionType.RC4Header },
            2 => new List<EncryptionType> { EncryptionType.PlainText },
            _ => new List<EncryptionType> { EncryptionType.RC4Full, EncryptionType.RC4Header, EncryptionType.PlainText }
        };
        builder.AllowedEncryption = encList;

        return builder.ToSettings();
    }

    /// <summary>
    /// BitTorrent motorunun çalışma parametrelerini (Port, UPnP, DHT, Şifreleme vb.) dinamik olarak günceller.
    /// </summary>
    public async Task ApplySettingsAsync(TorrentSettings settings)
    {
        _settings = settings;
        try
        {
            var newEngineSettings = CreateEngineSettings(settings);
            await _engine.UpdateSettingsAsync(newEngineSettings);
            _logger.LogInformation("BitTorrent motor ayarları güncellendi. Port: {Port}, UPnP: {Upnp}, DHT: {Dht}, EncryptionMode: {Enc}",
                settings.ListeningPort, settings.EnableUpnp, settings.EnableDht, settings.EncryptionMode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BitTorrent motor ayarları güncellenirken hata alındı.");
        }
    }

    /// <summary>
    /// Magnet linkinden veya .torrent dosyasından torrent görevi ekler ve başlatır.
    /// </summary>
    public async Task<TorrentManager> AddAndStartTorrentAsync(
        long taskId,
        string sourceUrlOrPath,
        string? saveDirectory = null,
        string? cookies = null,
        string? referrer = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        return await SetupTorrentInternalAsync(taskId, sourceUrlOrPath, saveDirectory, startImmediately: true, cookies, referrer, userAgent, cancellationToken);
    }

    /// <summary>
    /// Program açıldığında veya görev duraklatılmışken torrenti motora restore eder.
    /// </summary>
    public async Task<TorrentManager?> RestoreTorrentTaskAsync(
        long taskId,
        string sourceUrlOrPath,
        string? saveDirectory = null,
        bool startImmediately = false,
        bool isAlreadyCompleted = false)
    {
        try
        {
            if (isAlreadyCompleted)
            {
                lock (_activeManagers)
                {
                    _completedNotifiedTasks.Add(taskId);
                }
            }

            return await SetupTorrentInternalAsync(taskId, sourceUrlOrPath, saveDirectory, startImmediately, null, null, null, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Torrent görevi #{TaskId} geri yüklenemedi", taskId);
            return null;
        }
    }

    private async Task<TorrentManager> SetupTorrentInternalAsync(
        long taskId,
        string sourceUrlOrPath,
        string? saveDirectory,
        bool startImmediately,
        string? cookies = null,
        string? referrer = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        saveDirectory ??= _downloadDirectory;
        Directory.CreateDirectory(saveDirectory);

        lock (_activeManagers)
        {
            if (_activeManagers.TryGetValue(taskId, out var existing))
            {
                if (startImmediately && existing.State == TorrentState.Paused)
                {
                    _ = existing.StartAsync();
                }
                return existing;
            }
        }

        string cleanSource = sourceUrlOrPath.Trim().Trim('\"', '\'');
        if (cleanSource.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                cleanSource = new Uri(cleanSource).LocalPath;
            }
            catch { }
        }

        var localCachePath = Path.Combine(_cacheDirectory, $"{taskId}.torrent");
        var urlHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(cleanSource)));
        var urlCachedFile = Path.Combine(_cacheDirectory, $"url_{urlHash}.torrent");
        TorrentManager manager;

        if (File.Exists(localCachePath))
        {
            var torrent = await MonoTorrent.Torrent.LoadAsync(localCachePath);
            var existing = _engine.Torrents.FirstOrDefault(m => m.InfoHashes == torrent.InfoHashes);
            manager = existing ?? await _engine.AddAsync(torrent, saveDirectory, CreateTorrentSettings());
        }
        else if (File.Exists(urlCachedFile))
        {
            var torrent = await MonoTorrent.Torrent.LoadAsync(urlCachedFile);
            try { File.Copy(urlCachedFile, localCachePath, overwrite: true); } catch { }
            var existing = _engine.Torrents.FirstOrDefault(m => m.InfoHashes == torrent.InfoHashes);
            manager = existing ?? await _engine.AddAsync(torrent, saveDirectory, CreateTorrentSettings());
        }
        else if (cleanSource.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
        {
            string enrichedMagnet = cleanSource;
            // Magnet linkine global açık izleyicileri (fallback trackers) eksiksiz ekle
            if (_settings.EnableFallbackTrackers)
            {
                var sb = new System.Text.StringBuilder(enrichedMagnet);
                foreach (var tracker in DefaultFallbackTrackers)
                {
                    var escaped = Uri.EscapeDataString(tracker);
                    if (!enrichedMagnet.Contains(escaped, StringComparison.OrdinalIgnoreCase) &&
                        !enrichedMagnet.Contains(tracker, StringComparison.OrdinalIgnoreCase))
                    {
                        sb.Append("&tr=").Append(escaped);
                    }
                }
                enrichedMagnet = sb.ToString();
                _logger.LogInformation("Magnet linki global izleyicilerle (trackers) zenginleştirildi: Task #{TaskId}", taskId);
            }

            var magnetLink = MagnetLink.Parse(enrichedMagnet);

            // Motor içinde bu InfoHash zaten kayıtlıysa yeniden AddAsync çağırmak yerine mevcut olanı güvenle yeniden kullan
            var existing = _engine.Torrents.FirstOrDefault(m => m.InfoHashes == magnetLink.InfoHashes);
            if (existing != null)
            {
                if (existing.State == TorrentState.Stopping)
                {
                    _logger.LogInformation("Torrent yöneticisi Stopping durumunda, Stopped olması bekleniyor: {InfoHash}", magnetLink.InfoHashes.V1OrV2.ToHex());
                    while (existing.State == TorrentState.Stopping)
                    {
                        await Task.Delay(50, cancellationToken);
                    }
                }

                if (!_engine.Torrents.Contains(existing))
                {
                    manager = await _engine.AddAsync(magnetLink, saveDirectory, CreateTorrentSettings());
                }
                else
                {
                    _logger.LogInformation("Torrent motorunda mevcut yönetici güvenle yeniden kullanılıyor: {InfoHash}", magnetLink.InfoHashes.V1OrV2.ToHex());
                    manager = existing;
                }
            }
            else
            {
                manager = await _engine.AddAsync(magnetLink, saveDirectory, CreateTorrentSettings());
            }
        }
        else if (File.Exists(cleanSource))
        {
            var torrent = await MonoTorrent.Torrent.LoadAsync(cleanSource);
            try { File.Copy(cleanSource, localCachePath, overwrite: true); } catch { }
            var existing = _engine.Torrents.FirstOrDefault(m => m.InfoHashes == torrent.InfoHashes);
            if (existing != null)
            {
                if (existing.State == TorrentState.Stopping)
                {
                    while (existing.State == TorrentState.Stopping)
                    {
                        await Task.Delay(50, cancellationToken);
                    }
                }
                manager = _engine.Torrents.Contains(existing) ? existing : await _engine.AddAsync(torrent, saveDirectory, CreateTorrentSettings());
            }
            else
            {
                manager = await _engine.AddAsync(torrent, saveDirectory, CreateTorrentSettings());
            }
        }
        else if (cleanSource.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                 cleanSource.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation("Uzak .torrent dosyası indiriliyor: {Url}", cleanSource);
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = System.Net.DecompressionMethods.All
            };
            using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            var ua = !string.IsNullOrWhiteSpace(userAgent) ? userAgent : Network.NetworkConstants.DefaultUserAgent;
            httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", ua);
            httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/x-bittorrent, */*");
            if (!string.IsNullOrWhiteSpace(referrer))
            {
                httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Referer", referrer);
            }
            if (!string.IsNullOrWhiteSpace(cookies))
            {
                httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", cookies);
            }

            var torrentBytes = await httpClient.GetByteArrayAsync(cleanSource, cancellationToken);
            if (torrentBytes == null || torrentBytes.Length == 0 || torrentBytes[0] != (byte)'d')
            {
                throw new InvalidOperationException("Sunucudan indirilen yanıt geçerli bir .torrent dosyası değil (HTML oturum/hata sayfası döndü).");
            }

            var torrent = await MonoTorrent.Torrent.LoadAsync(torrentBytes);

            try
            {
                await File.WriteAllBytesAsync(localCachePath, torrentBytes, cancellationToken);
                await File.WriteAllBytesAsync(urlCachedFile, torrentBytes, cancellationToken);
            }
            catch { }

            manager = await _engine.AddAsync(torrent, saveDirectory, CreateTorrentSettings());
        }
        else
        {
            throw new ArgumentException("Geçerli bir magnet linki, indirilebilir .torrent URL'si veya var olan bir .torrent dosya yolu gereklidir.", nameof(sourceUrlOrPath));
        }

        lock (_activeManagers)
        {
            _activeManagers[taskId] = manager;
        }

        // Tüm torrentler (.torrent ve magnet) için zengin açık izleyici havuzunu bağla
        if (_settings.EnableFallbackTrackers && (cleanSource.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase) || (manager.Torrent != null && (manager.Torrent.AnnounceUrls == null || manager.Torrent.AnnounceUrls.Count == 0))))
        {
            _ = AddTrackersAsync(taskId, DefaultFallbackTrackers);
        }

        if (manager.Torrent != null && !_metadataNotifiedTasks.Contains(taskId))
        {
            NotifyMetadataLoaded(taskId, manager.Torrent, localCachePath);
        }

        if (_settings.EnableAutoSequentialForVideo && manager.Torrent != null && manager.Torrent.Files != null &&
            manager.Torrent.Files.Any(f => f.Path.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) || f.Path.EndsWith(".mkv", StringComparison.OrdinalIgnoreCase) || f.Path.EndsWith(".avi", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                await manager.ChangePickerAsync(new StreamingPieceRequester());
                _sequentialTasks[taskId] = true;
            }
            catch { }
        }

        if (startImmediately)
        {
            if (manager.State == TorrentState.Stopping)
            {
                while (manager.State == TorrentState.Stopping)
                {
                    await Task.Delay(50, cancellationToken);
                }
            }

            if (manager.State == TorrentState.Stopped || manager.State == TorrentState.Paused)
            {
                await manager.StartAsync();
            }

            if (manager.TrackerManager != null)
            {
                try { _ = manager.TrackerManager.AnnounceAsync(CancellationToken.None); } catch { }
            }
            if (_settings.EnableDht)
            {
                try { _ = manager.DhtAnnounceAsync(); } catch { }
            }
            _eventBus.Publish(new TaskStartedEvent(taskId));
            _logger.LogInformation("Torrent başlatıldı: Task #{TaskId}, İsim: {Name}", taskId, manager.Torrent?.Name ?? "Magnet");
        }
        else
        {
            _logger.LogInformation("Torrent yüklendi (beklemede): Task #{TaskId}", taskId);
        }

        return manager;
    }

    private void NotifyMetadataLoaded(long taskId, MonoTorrent.Torrent torrent, string localCachePath)
    {
        // Torrent Path Traversal güvenlik denetimi (P3-07)
        if (torrent.Files != null)
        {
            var relativePaths = torrent.Files.Select(f => f.Path);
            if (!TorrentSecurityValidator.ValidateTorrentFilePaths(_downloadDirectory, relativePaths, out var unsafePath))
            {
                _logger.LogError("GÜVENLİK İHLALİ: Torrent içinde geçersiz veya dizin dışına taşan dosya yolu tespit edildi ({Path})! Görev #{TaskId} durduruluyor.", unsafePath, taskId);
                _eventBus.Publish(new TaskFailedEvent(taskId, $"Güvenlik Uyarısı: Torrent içinde tehlikeli dosya yolu ({unsafePath}) engellendi.", false));
                _ = PauseTorrentAsync(taskId);
                return;
            }
        }

        _metadataNotifiedTasks.Add(taskId);
        _logger.LogInformation("Torrent meta verisi hazır: Task #{TaskId}, {Name}, {Size} Byte", taskId, torrent.Name, torrent.Size);
        _eventBus.Publish(new TorrentMetadataLoadedEvent(taskId, torrent.Name, torrent.Size, localCachePath));

        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        List<(int Index, Priority Priority)>? pending = null;
        lock (_pendingFilePriorities)
        {
            if (_pendingFilePriorities.Remove(taskId, out var list))
            {
                pending = list;
            }
        }

        if (pending != null && manager != null && manager.Files != null)
        {
            _ = Task.Run(async () =>
            {
                foreach (var (index, prio) in pending)
                {
                    if (index >= 0 && index < manager.Files.Count)
                    {
                        try
                        {
                            await manager.SetFilePriorityAsync(manager.Files[index], prio);
                        }
                        catch { }
                    }
                }
            });
        }
    }

    /// <summary>
    /// Torrent indirmesini duraklatır.
    /// </summary>
    public async Task PauseTorrentAsync(long taskId)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var pauseTask = manager.PauseAsync();
                await System.Threading.Tasks.Task.WhenAny(pauseTask, System.Threading.Tasks.Task.Delay(3000, cts.Token));

                var totalSize = manager.Torrent?.Size ?? 0;
                var downloaded = (long)(totalSize * (manager.Progress / 100.0));

                _eventBus.Publish(new ProgressUpdatedEvent(
                    taskId,
                    downloaded,
                    totalSize,
                    manager.Progress,
                    0,
                    null,
                    Array.Empty<SegmentProgressInfo>()
                ));
                _eventBus.Publish(new TaskPausedEvent(taskId));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Torrent duraklatılırken hata alındı: Görev #{TaskId}", taskId);
            }
        }
    }

    /// <summary>
    /// Torrent indirmesini devam ettirir.
    /// </summary>
    public async Task<bool> ResumeTorrentAsync(long taskId)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null)
        {
            try
            {
                if (manager.State == TorrentState.Stopping)
                {
                    while (manager.State == TorrentState.Stopping)
                    {
                        await Task.Delay(50);
                    }
                }
                if (manager.State == TorrentState.Stopped || manager.State == TorrentState.Paused)
                {
                    await manager.StartAsync();
                }
                _eventBus.Publish(new TaskResumedEvent(taskId));
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Torrent devam ettirilirken hata alındı: Görev #{TaskId}", taskId);
                return false;
            }
        }
        return false;
    }

    /// <summary>
    /// Torrent indirmesini durdurur ve motor listesinden çıkarır.
    /// deleteFiles true ise indirilen dosyaları ve .torrent önbelleğini güvenli bir şekilde siler.
    /// </summary>
    public async Task RemoveTorrentAsync(long taskId, bool deleteFiles = false)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.Remove(taskId, out manager);
            _lastKnownDetails.Remove(taskId);
            _metadataNotifiedTasks.Remove(taskId);
            _completedNotifiedTasks.Remove(taskId);
        }

        if (manager != null)
        {
            var savePath = manager.SavePath;
            var torrentName = manager.Torrent?.Name;
            var filePaths = new List<string>();

            if (manager.Files != null)
            {
                foreach (var f in manager.Files)
                {
                    try
                    {
                        var full = Path.GetFullPath(Path.Combine(savePath, f.Path));
                        filePaths.Add(full);
                    }
                    catch { }
                }
            }

            try
            {
                if (manager.State != TorrentState.Stopped)
                {
                    await manager.StopAsync();
                    var stopTimeout = DateTimeOffset.UtcNow.AddSeconds(1);
                    while (manager.State != TorrentState.Stopped && DateTimeOffset.UtcNow < stopTimeout)
                    {
                        await Task.Delay(50);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Torrent durdurulurken istisna alındı: Görev #{TaskId}", taskId);
            }

            try
            {
                if (manager.State == TorrentState.Stopped)
                {
                    await _engine.RemoveAsync(manager);
                }
                else
                {
                    _ = Task.Run(async () =>
                    {
                        var stopTimeout = DateTimeOffset.UtcNow.AddSeconds(10);
                        while (manager.State != TorrentState.Stopped && DateTimeOffset.UtcNow < stopTimeout)
                        {
                            await Task.Delay(100);
                        }
                        if (manager.State == TorrentState.Stopped)
                        {
                            try { await _engine.RemoveAsync(manager); } catch { }
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Torrent motordan kaldırılırken hata alındı: Görev #{TaskId}", taskId);
            }

            if (deleteFiles)
            {
                // 1. Torrent'e ait dosyaları sil
                foreach (var fp in filePaths)
                {
                    PathSafetyHelper.SafeDeleteFile(fp);
                }

                // 2. Çoklu dosyalı torrent ise ve SavePath altında özel bir klasör açılmışsa,
                // sadece bu torrent'e ait alt klasörü sil (Downloads ana klasörüne asla dokunma!)
                if (!string.IsNullOrWhiteSpace(torrentName) && !string.IsNullOrWhiteSpace(savePath) && manager.Files != null && manager.Files.Count > 1)
                {
                    var specificTorrentFolder = Path.Combine(savePath, torrentName);
                    if (Directory.Exists(specificTorrentFolder))
                    {
                        PathSafetyHelper.SafeDeleteDirectory(specificTorrentFolder, savePath);
                    }
                }
            }
        }

        // 3. Yerel .torrent önbelleğini temizle
        var localCachePath = Path.Combine(_cacheDirectory, $"{taskId}.torrent");
        PathSafetyHelper.SafeDeleteFile(localCachePath);

        _eventBus.Publish(new TaskCancelledEvent(taskId));
    }

    /// <summary>
    /// Aktif görevlere bağlanmamış (örneğin dosya ön inceleme aşamasında eklenip iptal edilmiş)
    /// motor yöneticilerini temizler.
    /// </summary>
    public async Task CleanUnattachedManagersAsync()
    {
        List<TorrentManager> unattached;
        lock (_activeManagers)
        {
            var activeSet = new HashSet<TorrentManager>(_activeManagers.Values);
            unattached = _engine.Torrents.Where(m => !activeSet.Contains(m)).ToList();
        }

        foreach (var mgr in unattached)
        {
            try
            {
                if (mgr.State != TorrentState.Stopped && mgr.State != TorrentState.Stopping)
                {
                    await mgr.StopAsync();
                }
                while (mgr.State == TorrentState.Stopping)
                {
                    await Task.Delay(50);
                }
                if (_engine.Torrents.Contains(mgr))
                {
                    await _engine.RemoveAsync(mgr);
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// Torrent için sıralı indirmeyi (Streaming/Sequential) açar veya kapatır.
    /// Açıkken parçalar baştan sona sırayla indirilir, böylece video indirilirken medya oynatıcıda izlenebilir.
    /// </summary>
    public async Task<bool> ToggleSequentialDownloadAsync(long taskId)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager == null) return false;

        var isCurrentlySequential = _sequentialTasks.TryGetValue(taskId, out var seq) && seq;
        var newSequentialState = !isCurrentlySequential;

        try
        {
            var previousState = manager.State;
            var wasRunning = previousState is TorrentState.Starting or TorrentState.Downloading or TorrentState.Seeding or TorrentState.Metadata;

            IPieceRequester requester = newSequentialState
                ? new StreamingPieceRequester()
                : new StandardPieceRequester(new PieceRequesterSettings());

            var pickerTimeout = DateTime.UtcNow.AddSeconds(10);
            var pickerChanged = false;

            while (!pickerChanged && DateTime.UtcNow < pickerTimeout)
            {
                try
                {
                    if (manager.State != TorrentState.Stopped)
                    {
                        try
                        {
                            await manager.StopAsync();
                        }
                        catch
                        {
                            // Geçici durdurma hatası yoksayılabilir
                        }

                        var stopTimeout = DateTime.UtcNow.AddSeconds(3);
                        while (manager.State != TorrentState.Stopped && DateTime.UtcNow < stopTimeout)
                        {
                            await Task.Delay(25);
                        }
                    }

                    await manager.ChangePickerAsync(requester);
                    pickerChanged = true;
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(50);
                }
            }

            if (!pickerChanged)
            {
                _logger.LogWarning("Zaman aşımı: Torrent #{TaskId} için ChangePickerAsync uygulanamadı.", taskId);
                return isCurrentlySequential;
            }

            _sequentialTasks[taskId] = newSequentialState;

            if (wasRunning)
            {
                await manager.StartAsync();
            }

            _logger.LogInformation("Torrent #{TaskId} için sıralı indirme (Streaming/Sequential): {State}", taskId, newSequentialState);
            return newSequentialState;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sıralı indirme modu değiştirilirken hata alındı (#{TaskId})", taskId);
            return isCurrentlySequential;
        }
    }

    /// <summary>
    /// Görevin sıralı indirme modunda olup olmadığını döner.
    /// </summary>
    public bool IsSequentialDownload(long taskId)
    {
        return _sequentialTasks.TryGetValue(taskId, out var seq) && seq;
    }

    /// <summary>
    /// Torrent dosyalarını diskten baştan sona hash kontrolüne tabi tutar (Zorla Yeniden Doğrula).
    /// </summary>
    public async Task ForceRecheckAsync(long taskId)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null)
        {
            try
            {
                _logger.LogInformation("Torrent #{TaskId} için zorla hash doğrulaması başlatılıyor.", taskId);
                lock (_activeManagers)
        {
            _completedNotifiedTasks.Remove(taskId);
        }
        await manager.HashCheckAsync(autoStart: true);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Hash doğrulaması başlatılamadı (#{TaskId})", taskId);
            }
        }
    }

    /// <summary>
    /// Torrente yeni izleyiciler (tracker) ekler ve duyuru yapar.
    /// </summary>
    public async Task<int> AddTrackersAsync(long taskId, IEnumerable<string> trackerUrls)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager == null) return 0;

        int addedCount = 0;
        foreach (var rawUrl in trackerUrls)
        {
            var url = rawUrl.Trim();
            if (string.IsNullOrWhiteSpace(url)) continue;

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                try
                {
                    await manager.TrackerManager.AddTrackerAsync(uri);
                    addedCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Tracker eklenemedi: {Url}", url);
                }
            }
        }

        if (addedCount > 0)
        {
            try
            {
                await manager.TrackerManager.AnnounceAsync(CancellationToken.None);
            }
            catch { }
        }

        return addedCount;
    }

    /// <summary>
    /// Tüm izleyicilere zorla bildirim gönderip yeni eşler (peers) sorgular.
    /// </summary>
    public async Task ForceReannounceAsync(long taskId)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null)
        {
            try
            {
                _logger.LogInformation("Torrent #{TaskId} için izleyiciler yeniden uyarılıyor (Force Reannounce).", taskId);
                await manager.TrackerManager.AnnounceAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "İzleyici duyurusu başarısız (#{TaskId})", taskId);
            }
        }
    }

    /// <summary>
    /// Torrent içerisindeki tek bir dosyanın indirme önceliğini ayarlar (Düşük, Normal, Yüksek, İndirme).
    /// </summary>
    public async Task SetFilePriorityAsync(long taskId, int fileIndex, Priority priority)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null && manager.Files != null && fileIndex >= 0 && fileIndex < manager.Files.Count)
        {
            var file = manager.Files[fileIndex];
            await manager.SetFilePriorityAsync(file, priority);
            _logger.LogDebug("Torrent dosya önceliği güncellendi: Task #{TaskId}, Dosya #{Index} -> {Priority}", taskId, fileIndex, priority);
        }
        else
        {
            lock (_pendingFilePriorities)
            {
                if (!_pendingFilePriorities.TryGetValue(taskId, out var list))
                {
                    list = new List<(int Index, Priority Priority)>();
                    _pendingFilePriorities[taskId] = list;
                }
                list.RemoveAll(x => x.Index == fileIndex);
                list.Add((fileIndex, priority));
            }
        }
    }

    /// <summary>
    /// Torrent içerisindeki tek bir dosyanın indirme önceliğini ayarlar (İndir / İndirme).
    /// </summary>
    public Task SetFilePriorityAsync(long taskId, int fileIndex, bool download)
    {
        return SetFilePriorityAsync(taskId, fileIndex, download ? Priority.Normal : Priority.DoNotDownload);
    }

    /// <summary>
    /// Torrent içerisindeki tüm dosyaların indirme durumunu topluca ayarlar.
    /// </summary>
    public async Task SetAllFilesPriorityAsync(long taskId, bool downloadAll)
    {
        TorrentManager? manager;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null && manager.Files != null)
        {
            var priority = downloadAll ? Priority.Normal : Priority.DoNotDownload;
            foreach (var file in manager.Files)
            {
                await manager.SetFilePriorityAsync(file, priority);
            }
        }
    }

    /// <summary>
    /// İndirme başlatılmadan önce bir .torrent dosyasının veya URL'sinin içindeki dosyaları listeler.
    /// Torrent dosya seçimi için kullanılır.
    /// </summary>
    public async Task<List<TorrentFileInfo>> InspectTorrentFilesAsync(
        string sourceUrlOrPath,
        string? cookies = null,
        string? referrer = null,
        string? userAgent = null)
    {
        var result = new List<TorrentFileInfo>();
        try
        {
            var clean = sourceUrlOrPath.Trim().Trim('\"', '\'');
            if (clean.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    clean = new Uri(clean).LocalPath;
                }
                catch { }
            }

            MonoTorrent.Torrent? torrent = null;
            var urlHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(clean)));
            var cachedFile = Path.Combine(_cacheDirectory, $"url_{urlHash}.torrent");

            if (File.Exists(clean))
            {
                torrent = await MonoTorrent.Torrent.LoadAsync(clean);
            }
            else if (File.Exists(cachedFile))
            {
                torrent = await MonoTorrent.Torrent.LoadAsync(cachedFile);
            }
            else if (clean.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
            {
                string enrichedMagnet = clean;
                if (_settings.EnableFallbackTrackers)
                {
                    var sb = new System.Text.StringBuilder(enrichedMagnet);
                    foreach (var tracker in DefaultFallbackTrackers)
                    {
                        var escaped = Uri.EscapeDataString(tracker);
                        if (!enrichedMagnet.Contains(escaped, StringComparison.OrdinalIgnoreCase) &&
                            !enrichedMagnet.Contains(tracker, StringComparison.OrdinalIgnoreCase))
                        {
                            sb.Append("&tr=").Append(escaped);
                        }
                    }
                    enrichedMagnet = sb.ToString();
                }

                try
                {
                    var magnet = MagnetLink.Parse(enrichedMagnet);
                    TorrentManager? mgr = null;
                    lock (_activeManagers)
                    {
                        mgr = _activeManagers.Values.FirstOrDefault(m => m.InfoHashes == magnet.InfoHashes);
                    }
                    if (mgr == null)
                    {
                        mgr = _engine.Torrents.FirstOrDefault(m => m.InfoHashes == magnet.InfoHashes);
                    }

                    if (mgr != null && mgr.Torrent != null)
                    {
                        torrent = mgr.Torrent;
                    }
                    else
                    {
                        var hex = magnet.InfoHashes.V1OrV2.ToHex();
                        var cachedTorrent = Path.Combine(_cacheDirectory, $"{hex}.torrent");
                        var engineMetaTorrent = Path.Combine(_cacheDirectory, "metadata", $"{hex}.torrent");
                        if (File.Exists(cachedTorrent))
                        {
                            torrent = await MonoTorrent.Torrent.LoadAsync(cachedTorrent);
                        }
                        else if (File.Exists(engineMetaTorrent))
                        {
                            torrent = await MonoTorrent.Torrent.LoadAsync(engineMetaTorrent);
                        }
                        else
                        {
                            // Eşlerden (DHT ve Trackers) meta verisini ön inceleme için çek
                            if (mgr == null)
                            {
                                mgr = await _engine.AddAsync(magnet, _downloadDirectory, CreateTorrentSettings());
                            }

                            if (_settings.EnableFallbackTrackers)
                            {
                                foreach (var tracker in DefaultFallbackTrackers)
                                {
                                    if (Uri.TryCreate(tracker, UriKind.Absolute, out var uri))
                                    {
                                        try { await mgr.TrackerManager.AddTrackerAsync(uri); } catch { }
                                    }
                                }
                            }

                            if (mgr.State == TorrentState.Stopping)
                            {
                                while (mgr.State == TorrentState.Stopping)
                                {
                                    await Task.Delay(50);
                                }
                            }

                            if (mgr.State == TorrentState.Stopped)
                            {
                                await mgr.StartAsync();
                            }

                            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                            try
                            {
                                await mgr.WaitForMetadataAsync(cts.Token);
                                if (mgr.Torrent != null)
                                {
                                    torrent = mgr.Torrent;
                                }
                            }
                            catch (OperationCanceledException) { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Magnet linki incelenirken hata: {Clean}", clean);
                }
            }
            else if (clean.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                     clean.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                var handler = new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    AutomaticDecompression = System.Net.DecompressionMethods.All
                };
                using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
                var ua = !string.IsNullOrWhiteSpace(userAgent) ? userAgent : Network.NetworkConstants.DefaultUserAgent;
                httpClient.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", ua);
                httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/x-bittorrent, */*");
                if (!string.IsNullOrWhiteSpace(referrer))
                {
                    httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Referer", referrer);
                }
                if (!string.IsNullOrWhiteSpace(cookies))
                {
                    httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", cookies);
                }

                var bytes = await httpClient.GetByteArrayAsync(clean);
                if (bytes != null && bytes.Length > 0 && bytes[0] == (byte)'d')
                {
                    torrent = await MonoTorrent.Torrent.LoadAsync(bytes);
                    try
                    {
                        Directory.CreateDirectory(_cacheDirectory);
                        await File.WriteAllBytesAsync(cachedFile, bytes);
                    }
                    catch { }
                }
            }

            if (torrent != null && torrent.Files != null)
            {
                for (int i = 0; i < torrent.Files.Count; i++)
                {
                    var f = torrent.Files[i];
                    result.Add(new TorrentFileInfo
                    {
                        Index = i,
                        Path = f.Path,
                        Length = f.Length,
                        BytesDownloaded = 0,
                        Priority = "Normal",
                        IsSelected = true
                    });
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Torrent dosyaları ön inceleme sırasında okunamadı: {Source}", sourceUrlOrPath);
        }
        return result;
    }

    /// <summary>
    /// UI için anlık veya önbellekten BitTorrent detaylarını döner.
    /// </summary>
    public TorrentDetails? GetTorrentDetails(long taskId)
    {
        lock (_activeManagers)
        {
            if (_lastKnownDetails.TryGetValue(taskId, out var cached))
            {
                return cached;
            }
            if (_activeManagers.TryGetValue(taskId, out var manager))
            {
                return BuildTorrentDetailsSync(manager);
            }
        }
        return null;
    }

    private static TorrentDetails BuildTorrentDetailsSync(TorrentManager manager)
    {
        var files = new List<TorrentFileInfo>();
        if (manager.Files != null)
        {
            for (int i = 0; i < manager.Files.Count; i++)
            {
                var f = manager.Files[i];
                files.Add(new TorrentFileInfo
                {
                    Index = i,
                    Path = f.Path,
                    Length = f.Length,
                    BytesDownloaded = f.BytesDownloaded(),
                    Priority = f.Priority.ToString(),
                    IsSelected = f.Priority != Priority.DoNotDownload
                });
            }
        }

        var trackers = new List<TorrentTrackerInfo>();
        try
        {
            if (manager.TrackerManager != null)
            {
                foreach (var tier in manager.TrackerManager.Tiers)
                {
                    foreach (var tracker in tier.Trackers)
                    {
                        trackers.Add(new TorrentTrackerInfo(
                            Uri: tracker.Uri.ToString(),
                            Status: tracker.Status.ToString(),
                            Seeds: 0,
                            Leeches: 0
                        ));
                    }
                }
            }
        }
        catch { }

        long totalSize = 0;
        long downloaded = 0;
        double calculatedProgress = manager.Progress;

        if (manager.Files != null && manager.Files.Count > 0)
        {
            var selectedFiles = manager.Files.Where(f => f.Priority != Priority.DoNotDownload).ToList();
            if (selectedFiles.Count > 0 && selectedFiles.Count < manager.Files.Count)
            {
                totalSize = selectedFiles.Sum(f => f.Length);
                downloaded = selectedFiles.Sum(f => f.BytesDownloaded());
                calculatedProgress = totalSize > 0 ? Math.Min(100.0, downloaded * 100.0 / totalSize) : 0;
            }
            else
            {
                totalSize = manager.Torrent?.Size ?? 0;
                downloaded = (long)(totalSize * (manager.Progress / 100.0));
            }
        }
        else
        {
            totalSize = manager.Torrent?.Size ?? 0;
            downloaded = (long)(totalSize * (manager.Progress / 100.0));
        }
        long uploaded = manager.Monitor.DataBytesSent;
        double ratio = downloaded > 0 ? (double)uploaded / downloaded : 0.0;

        TimeSpan? eta = null;
        if (manager.Monitor.DownloadRate > 0 && totalSize > downloaded)
        {
            eta = TimeSpan.FromSeconds((totalSize - downloaded) / (double)manager.Monitor.DownloadRate);
        }

        return new TorrentDetails
        {
            Name = manager.Torrent?.Name ?? "Meta verisi indiriliyor...",
            ProgressPercent = calculatedProgress,
            DownloadSpeed = manager.Monitor.DownloadRate,
            UploadSpeed = manager.Monitor.UploadRate,
            TotalBytes = totalSize,
            DownloadedBytes = downloaded,
            UploadedBytes = uploaded,
            ShareRatio = Math.Round(ratio, 2),
            OpenConnections = manager.OpenConnections,
            Seeds = manager.Peers.Seeds,
            Leeches = manager.Peers.Leechs,
            State = TranslateState(manager.State),
            InfoHash = manager.InfoHashes.V1OrV2.ToHex(),
            SavePath = manager.SavePath,
            Eta = eta,
            Files = files,
            Peers = new List<TorrentPeerInfo>(),
            Trackers = trackers
        };
    }

    private static string TranslateState(TorrentState state) => state switch
    {
        TorrentState.Stopped => "Durduruldu",
        TorrentState.Paused => "Duraklatıldı",
        TorrentState.Starting => "Başlatılıyor",
        TorrentState.Downloading => "İndiriliyor",
        TorrentState.Seeding => "Gönderiliyor (Seed)",
        TorrentState.Hashing => "Dosyalar Doğrulanıyor",
        TorrentState.Metadata => "Meta Verisi Alınıyor",
        TorrentState.Error => "Hata",
        _ => state.ToString()
    };

    private async Task MonitorTorrentsLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(500, cancellationToken);

                List<KeyValuePair<long, TorrentManager>> list;
                lock (_activeManagers)
                {
                    list = _activeManagers.ToList();
                }

                foreach (var (taskId, manager) in list)
                {
                    // Metadata kontrolü: manager.Torrent dolduysa ve henüz bildirilmediyse
                    if (manager.Torrent != null && !_metadataNotifiedTasks.Contains(taskId))
                    {
                        var localCachePath = Path.Combine(_cacheDirectory, $"{taskId}.torrent");
                        try
                        {
                            if (!File.Exists(localCachePath))
                            {
                                // Metadata dosyasını engine fastresume önbelleğinden veya mevcut yoldan koru
                                _ = manager.SaveFastResumeAsync();
                            }
                        }
                        catch { }
                        NotifyMetadataLoaded(taskId, manager.Torrent, localCachePath);
                    }

                    // Ayrıntıları arka planda güncelle (Eşler ve Dosyalar dahil)
                    var details = await BuildDetailedStatsAsync(manager);
                    lock (_activeManagers)
                    {
                        _lastKnownDetails[taskId] = details;
                    }

                    if (manager.State == TorrentState.Error)
                    {
                        if (_errorNotifiedTasks.TryAdd(taskId, true))
                        {
                            var cause = manager.Error?.Exception is { } torrentEx
                                ? Engine.Exceptions.DownloadErrorClassifier.Describe(torrentEx)
                                : "neden bildirilmedi";
                            _logger.LogError(manager.Error?.Exception, "Torrent hata durumuna geçti: #{TaskId}", taskId);
                            _eventBus.Publish(new TaskFailedEvent(taskId, $"Torrent hatası: {cause}", false));
                        }
                        continue;
                    }
                    _errorNotifiedTasks.TryRemove(taskId, out _);

                    var isPausedOrStopped = manager.State is TorrentState.Paused or TorrentState.Stopped;
                    long totalSize = 0;
                    long downloaded = 0;
                    double effectiveProgress = manager.Progress;

                    if (manager.Files != null && manager.Files.Count > 0)
                    {
                        var selectedFiles = manager.Files.Where(f => f.Priority != Priority.DoNotDownload).ToList();
                        if (selectedFiles.Count > 0 && selectedFiles.Count < manager.Files.Count)
                        {
                            totalSize = selectedFiles.Sum(f => f.Length);
                            downloaded = selectedFiles.Sum(f => f.BytesDownloaded());
                            effectiveProgress = totalSize > 0 ? Math.Min(100.0, downloaded * 100.0 / totalSize) : 0;
                        }
                        else
                        {
                            totalSize = manager.Torrent?.Size ?? 0;
                            downloaded = (long)(totalSize * (manager.Progress / 100.0));
                        }
                    }
                    else
                    {
                        totalSize = manager.Torrent?.Size ?? 0;
                        downloaded = (long)(totalSize * (manager.Progress / 100.0));
                    }

                    var speed = isPausedOrStopped ? 0 : (double)manager.Monitor.DownloadRate;

                    TimeSpan? eta = null;
                    if (!isPausedOrStopped && speed > 0 && totalSize > downloaded)
                    {
                        eta = TimeSpan.FromSeconds((totalSize - downloaded) / speed);
                    }

                    if (!isPausedOrStopped)
                    {
                        _eventBus.Publish(new ProgressUpdatedEvent(
                            taskId,
                            downloaded,
                            totalSize,
                            effectiveProgress,
                            speed,
                            eta,
                            Array.Empty<SegmentProgressInfo>()
                        ));
                    }

                    bool shouldNotifyCompleted = false;
                    if (manager.Complete)
                    {
                        lock (_activeManagers)
                        {
                            if (!_completedNotifiedTasks.Contains(taskId))
                            {
                                _completedNotifiedTasks.Add(taskId);
                                shouldNotifyCompleted = true;
                            }
                        }

                        var ratio = (manager.Torrent?.Size > 0) ? (double)manager.Monitor.DataBytesSent / manager.Torrent.Size : 0;
                        if (manager.State == TorrentState.Seeding)
                        {
                            if (_settings.StopSeedingImmediately)
                            {
                                try
                                {
                                    await manager.PauseAsync();
                                    _logger.LogInformation("Torrent #{TaskId} indirme tamamlandığı için (0 Seed kuralı) anında durduruldu.", taskId);
                                }
                                catch { }
                            }
                            else if (_settings.StopSeedingWhenRatioReached && _settings.SeedRatioLimit > 0 && ratio >= _settings.SeedRatioLimit)
                            {
                                try
                                {
                                    await manager.PauseAsync();
                                    _logger.LogInformation("Torrent #{TaskId} hedeflenen paylaşım oranına ({TargetRatio:F2}) ulaştığı için durduruldu: {Ratio:F2}", taskId, _settings.SeedRatioLimit, ratio);
                                }
                                catch { }
                            }
                        }

                        string finalTorrentPath = manager.SavePath;
                        if (manager.Torrent != null && !string.IsNullOrWhiteSpace(manager.Torrent.Name))
                        {
                            finalTorrentPath = Path.Combine(manager.SavePath, manager.Torrent.Name);
                        }
                        else if (manager.Files != null && manager.Files.Count == 1)
                        {
                            finalTorrentPath = Path.Combine(manager.SavePath, manager.Files[0].Path);
                        }

                        if (shouldNotifyCompleted)
                        {
                            _eventBus.Publish(new TaskCompletedEvent(
                                taskId,
                                finalTorrentPath,
                                totalSize,
                                TimeSpan.Zero
                            ));
                            _logger.LogInformation("Torrent indirmesi tamamlandı bildirildi: Task #{TaskId}, Yol: {Path}", taskId, finalTorrentPath);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Torrent izleme döngüsünde hata");
            }
        }
    }

    private async Task<TorrentDetails> BuildDetailedStatsAsync(TorrentManager manager)
    {
        var details = BuildTorrentDetailsSync(manager);

        // Asenkron eş listesini topla
        try
        {
            var peerList = await manager.GetPeersAsync();
            if (peerList != null)
            {
                var peers = new List<TorrentPeerInfo>();
                foreach (var p in peerList)
                {
                    var clientName = p.ClientApp.ToString();
                    peers.Add(new TorrentPeerInfo(
                        Address: p.Uri?.ToString() ?? "Bilinmiyor",
                        Client: string.IsNullOrWhiteSpace(clientName) ? "Bilinmeyen İstemci" : clientName,
                        DownloadSpeed: p.Monitor.DownloadRate,
                        UploadSpeed: p.Monitor.UploadRate,
                        ProgressPercent: 0
                    ));
                }
                details.Peers = peers;
            }
        }
        catch { }

        return details;
    }

    /// <summary>
    /// Seeding durumundaki bir torrentin gönderme işlemini anında sonlandırır ve durdurur.
    /// </summary>
    public async Task StopSeedingAsync(long taskId)
    {
        TorrentManager? manager = null;
        lock (_activeManagers)
        {
            _activeManagers.TryGetValue(taskId, out manager);
        }

        if (manager != null)
        {
            try
            {
                await manager.PauseAsync();
                _logger.LogInformation("Torrent #{TaskId} kullanıcı isteğiyle Seeding modundan çıkartılarak durduruldu.", taskId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Torrent #{TaskId} seeding durdurulurken hata oluştu.", taskId);
            }
        }
    }

    private long _currentDlLimit;
    private long _currentUlLimit;

    public void SetRateLimits(long downloadBytesPerSec, long uploadBytesPerSec)
    {
        try
        {
            _currentDlLimit = downloadBytesPerSec;
            _currentUlLimit = uploadBytesPerSec;

            var dlLimit = downloadBytesPerSec > 0 ? (int)Math.Min(int.MaxValue, downloadBytesPerSec) : 0;
            var ulLimit = uploadBytesPerSec > 0 ? (int)Math.Min(int.MaxValue, uploadBytesPerSec) : 0;

            var builder = new EngineSettingsBuilder(_engine.Settings)
            {
                MaximumDownloadRate = dlLimit,
                MaximumUploadRate = ulLimit
            };
            _ = _engine.UpdateSettingsAsync(builder.ToSettings());

            lock (_activeManagers)
            {
                foreach (var manager in _activeManagers.Values)
                {
                    try
                    {
                        var tsb = new MonoTorrent.Client.TorrentSettingsBuilder(manager.Settings)
                        {
                            MaximumDownloadRate = dlLimit,
                            MaximumUploadRate = ulLimit
                        };
                        _ = manager.UpdateSettingsAsync(tsb.ToSettings());
                    }
                    catch { }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Torrent hız sınırı güncellenemedi");
        }
    }

    private bool _isDisposed;

    public async ValueTask DisposeAsync()
    {
        if (_isDisposed) return;
        _isDisposed = true;

        try
        {
            if (!_cts.IsCancellationRequested)
            {
                _cts.Cancel();
            }
        }
        catch { }

        try { _cts.Dispose(); } catch { }

        try
        {
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await _engine.StopAllAsync().WaitAsync(timeoutCts.Token);
            _engine.Dispose();
        }
        catch { }
    }
}

public class TorrentDetails
{
    public string Name { get; set; } = string.Empty;
    public double ProgressPercent { get; set; }
    public long DownloadSpeed { get; set; }
    public long UploadSpeed { get; set; }
    public long TotalBytes { get; set; }
    public long DownloadedBytes { get; set; }
    public long UploadedBytes { get; set; }
    public double ShareRatio { get; set; }
    public int OpenConnections { get; set; }
    public int Seeds { get; set; }
    public int Leeches { get; set; }
    public string State { get; set; } = string.Empty;
    public string InfoHash { get; set; } = string.Empty;
    public string SavePath { get; set; } = string.Empty;
    public TimeSpan? Eta { get; set; }
    public List<TorrentFileInfo> Files { get; set; } = new();
    public List<TorrentPeerInfo> Peers { get; set; } = new();
    public List<TorrentTrackerInfo> Trackers { get; set; } = new();
}

public class TorrentFileInfo : INotifyPropertyChanged
{
    private bool _isSelected = true;
    private string _priority = "Normal";
    private long _bytesDownloaded;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public int Index { get; set; }
    public string Path { get; set; } = string.Empty;
    public long Length { get; set; }

    public long BytesDownloaded
    {
        get => _bytesDownloaded;
        set
        {
            if (_bytesDownloaded != value)
            {
                _bytesDownloaded = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressPercent));
            }
        }
    }

    public double ProgressPercent => Length > 0 ? Math.Min(100.0, BytesDownloaded * 100.0 / Length) : 0;

    public string Priority
    {
        get => _priority;
        set
        {
            if (_priority != value)
            {
                _priority = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public string LengthDisplay
    {
        get
        {
            if (Length < 1024) return $"{Length} B";
            if (Length < 1024 * 1024) return $"{Length / 1024.0:F1} KB";
            if (Length < 1024 * 1024 * 1024) return $"{Length / (1024.0 * 1024):F1} MB";
            return $"{Length / (1024.0 * 1024 * 1024):F2} GB";
        }
    }
}

public record TorrentPeerInfo(string Address, string Client, long DownloadSpeed, long UploadSpeed, double ProgressPercent);
public record TorrentTrackerInfo(string Uri, string Status, int Seeds, int Leeches);
