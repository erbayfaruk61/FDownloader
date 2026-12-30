using FDownloader.Core.Utilities;

using Microsoft.Extensions.Logging;



namespace FDownloader.Core.Engine.Probe;



/// <summary>

/// Bir URL hakkında bilgi toplar: dosya boyutu, range desteği, dosya adı, ETag.

/// İndirmeye başlamadan önce her zaman çalıştırılır.

/// </summary>

public sealed class DownloadProber

{

    private readonly HttpClient _http;

    private readonly ILogger<DownloadProber> _logger;



    public DownloadProber(HttpClient http, ILogger<DownloadProber> logger)

    {

        _http = http;

        _logger = logger;

    }



    private const int MaxRedirects = 10;



    /// <summary>

    /// Verilen URL'yi probe eder ve dosya hakkında bilgi döner.

    /// </summary>

    /// <param name="url">İndirilecek URL.</param>

    /// <param name="referer">İstek Referer başlığı (opsiyonel).</param>

    /// <param name="cookies">Cookie dizgesi (opsiyonel).</param>

    /// <param name="userAgent">Özel User-Agent (opsiyonel).</param>

    /// <param name="ct">İptal jetonu.</param>

    public async Task<Network.ProbeResult> ProbeAsync(

        string url,

        string? referer = null,

        string? cookies = null,

        string? userAgent = null,

        CancellationToken ct = default,

        string? expectedFileName = null)

    {

        _logger.LogInformation("Probe başladı: {Url}", url);



        try

        {

            // 1. Önce doğrudan Range probe (GET bytes=0-0) dene (IDM tarzı anında başlama).
            // Çoğu modern sunucu ve dosya barındırıcı (Google Drive, MediaFire vb.) HEAD isteklerini kısıtlar.
            // GET Range isteği ise 206 Partial Content ile boyut ve dosya adını döner.
            using var fastProbeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            fastProbeCts.CancelAfter(TimeSpan.FromSeconds(12.0));

            try
            {
                var rangeResult = await RangeProbeAsync(url, referer, cookies, userAgent, fastProbeCts.Token, expectedFileName: expectedFileName);
                // Web sayfası geldiyse diğer yöntemler de aynı sayfayı getirir
                if (rangeResult is not null && (rangeResult.IsSuccess || rangeResult.ErrorMessage == WebPageInsteadOfFile))
                {
                    return rangeResult;
                }
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                _logger.LogDebug("Range probe zaman aşımına uğradı, alternatif probe deneniyor: {Url}", url);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Range probe başarısız oldu, alternatif probe deneniyor: {Url}", url);
            }

            // 2. Range başarısız olduysa veya yanıt vermediyse hızlı HEAD dene
            using var headCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            headCts.CancelAfter(TimeSpan.FromSeconds(8.0));

            try
            {
                var headResult = await TryHeadProbeAsync(url, referer, cookies, userAgent, headCts.Token);
                if (headResult is not null && headResult.IsSuccess) return headResult;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "HEAD probe başarısız: {Url}", url);
            }

            // 3. Sunucu Range (bytes=0-0) veya HEAD isteklerini 403/405 ile engelliyorsa (Cloudflare, kurumsal WAF vb.):
            // Standart Range'siz tam GET probe dene (ilk birkaç baytı okuyarak dosyanın varlığını teyit eder).
            using var stdGetCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stdGetCts.CancelAfter(TimeSpan.FromSeconds(10.0));

            try
            {
                var stdResult = await StandardGetProbeAsync(url, referer, cookies, userAgent, stdGetCts.Token);
                if (stdResult is not null && stdResult.IsSuccess)
                {
                    _logger.LogInformation("Standart GET probe başarılı (Range kısıtlı sunucu): {Url}", url);
                    return stdResult;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Standart GET probe başarısız: {Url}", url);
            }

            // 4. Son çare olarak genel Range probe'u 15 saniyelik linked timeout ile çalıştır
            using var fallbackCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            fallbackCts.CancelAfter(TimeSpan.FromSeconds(15.0));
            return await RangeProbeAsync(url, referer, cookies, userAgent, fallbackCts.Token, expectedFileName: expectedFileName);

        }

        catch (Exception ex)

        {

            _logger.LogError(ex, "Probe başarısız: {Url}", url);

            return new Network.ProbeResult

            {

                FinalUrl = url,

                FileName = FileNameSanitizer.ExtractFromUrl(url) ?? "downloaded_file",

                IsSuccess = false,

                ErrorMessage = Exceptions.DownloadErrorClassifier.Describe(ex)

            };

        }

    }



    private async Task<Network.ProbeResult?> TryHeadProbeAsync(

        string url, string? referer, string? cookies, string? userAgent, CancellationToken ct)

    {

        var (response, finalUrl, error) = await ExecuteWithRedirectsAsync(

            HttpMethod.Head, url, referer, cookies, userAgent, isRangeProbe: false, ct);



        if (error is not null)

        {

            return new Network.ProbeResult

            {

                FinalUrl = finalUrl,

                FileName = FileNameSanitizer.ExtractFromUrl(finalUrl) ?? "downloaded_file",

                IsSuccess = false,

                ErrorMessage = error

            };

        }



        if (response is null) return null;



        using (response)

        {

            // Bazı sunucular HEAD metoduna 405 veya 403 döner

            if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.PartialContent)

            {

                _logger.LogDebug("HEAD {StatusCode} döndü, Range ile devam edilecek", (int)response.StatusCode);

                return null;

            }



            return BuildResult(url, finalUrl, response.Headers, response.Content.Headers);

        }

    }



    private async Task<Network.ProbeResult?> StandardGetProbeAsync(

        string url, string? referer, string? cookies, string? userAgent, CancellationToken ct)

    {

        var (response, finalUrl, error) = await ExecuteWithRedirectsAsync(

            HttpMethod.Get, url, referer, cookies, userAgent, isRangeProbe: false, ct);



        if (error is not null || response is null) return null;



        using (response)

        {

            if (!response.IsSuccessStatusCode)

            {

                _logger.LogDebug("Standart GET {StatusCode} döndü", (int)response.StatusCode);

                return null;

            }



            try

            {

                using var stream = await response.Content.ReadAsStreamAsync(ct);

                var probeBuf = new byte[64];

                _ = await stream.ReadAsync(probeBuf.AsMemory(0, probeBuf.Length), ct);

            }

            catch { }



            var res = BuildResult(url, finalUrl, response.Headers, response.Content.Headers);

            // Sunucu Range kabul etmediği için Range desteğini false işaretle (tek parça güvenli indirme)

            if (response.StatusCode == System.Net.HttpStatusCode.OK && response.Headers.AcceptRanges?.Contains("bytes") != true)

            {

                res.SupportsRange = false;

            }

            return res;

        }

    }



    private const string WebPageInsteadOfFile = "Site dosya yerine bir web sayfası gönderdi. İndirmeyi tarayıcıda o sayfadan başlatın.";

    // Bu türler hiçbir zaman HTML içermez (.doc/.xls gibi HTML taşıyabilen eski türler bilerek yok)
    private static readonly HashSet<string> BinaryOnlyExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".zip", ".rar", ".7z", ".gz", ".xz", ".iso", ".img", ".dmg", ".apk", ".xapk",
        ".pdf", ".docx", ".xlsx", ".pptx", ".mp4", ".mkv", ".webm", ".mp3"
    };

    /// <summary>
    /// Ara sayfadaki gerçek dosyayı bulur: tarayıcının da izlediği &lt;meta http-equiv="refresh"&gt; adresi ya da
    /// adı beklenen dosyayla aynı olan bağlantı. Yalnızca dosyaya giden ve HTTPS'den HTTP'ye düşmeyen adresler kabul edilir.
    /// </summary>
    private static Uri? FindPageRedirect(string html, string pageUrl, string? expectedFileName)
    {
        const System.Text.RegularExpressions.RegexOptions options = System.Text.RegularExpressions.RegexOptions.IgnoreCase;
        var limit = TimeSpan.FromSeconds(1);
        var page = new Uri(pageUrl);
        Uri? FileTarget(string link) =>
            Uri.TryCreate(page, System.Net.WebUtility.HtmlDecode(link).Trim(), out var target) &&
            (target.Scheme is "http" or "https") &&
            !Network.NetworkSecurityPolicy.IsHttpsDowngrade(page, target) &&
            BinaryOnlyExtensions.Contains(Path.GetExtension(target.AbsolutePath))
                ? target
                : null;

        var tag = System.Text.RegularExpressions.Regex.Match(html, @"<meta\b[^>]*http-equiv\s*=\s*[""']?refresh\b[^>]*>", options, limit);
        if (tag.Success)
        {
            var link = System.Text.RegularExpressions.Regex.Match(tag.Value, @"\burl\s*=\s*[""']?([^""'>]+)", options, limit);
            if (link.Success && FileTarget(link.Groups[1].Value) is { } refreshTarget) return refreshTarget;
        }

        if (string.IsNullOrWhiteSpace(expectedFileName)) return null;
        foreach (System.Text.RegularExpressions.Match href in
                 System.Text.RegularExpressions.Regex.Matches(html, @"\bhref\s*=\s*[""']([^""']+)", options, limit))
        {
            if (FileTarget(href.Groups[1].Value) is { } target &&
                string.Equals(Path.GetFileName(target.AbsolutePath), expectedFileName, StringComparison.OrdinalIgnoreCase))
                return target;
        }
        return null;
    }

    /// <summary>Örn. get.videolan.org/…/vlc.exe adresi dosya değil, ayna seçme sayfası döner.</summary>
    private static bool IsWebPageInsteadOfFile(
        string? fileName, System.Net.Http.Headers.HttpContentHeaders headers, ReadOnlySpan<byte> body) =>
        (BinaryOnlyExtensions.Contains(Path.GetExtension(fileName) ?? "") ||
         FileNameSanitizer.IsDynamicScriptExtension(Path.GetExtension(fileName) ?? "")) &&
        headers.ContentType?.MediaType?.Equals("text/html", StringComparison.OrdinalIgnoreCase) == true &&
        headers.ContentDisposition is null &&
        System.Text.Encoding.UTF8.GetString(body).TrimStart('\uFEFF', ' ', '\r', '\n', '\t').StartsWith('<');

    private async Task<Network.ProbeResult> RangeProbeAsync(
        string url, string? referer, string? cookies, string? userAgent, CancellationToken ct, int pageHops = 0, string? expectedFileName = null)

    {

        var (response, finalUrl, error) = await ExecuteWithRedirectsAsync(

            HttpMethod.Get, url, referer, cookies, userAgent, isRangeProbe: true, ct);



        if (error is not null)

        {

            return new Network.ProbeResult

            {

                FinalUrl = finalUrl,

                FileName = FileNameSanitizer.ExtractFromUrl(finalUrl) ?? "downloaded_file",

                IsSuccess = false,

                ErrorMessage = error

            };

        }



        if (response is null)

        {

            return new Network.ProbeResult

            {

                FinalUrl = url,

                FileName = FileNameSanitizer.ExtractFromUrl(url) ?? "downloaded_file",

                IsSuccess = false,

                ErrorMessage = "Sunucudan yanıt alınamadı."

            };

        }



        // Aralık isteğine uyan sunucu sayfanın yalnızca ilk baytını verir; içeriği görmek için sayfa bütün istenir
        if (response.StatusCode == System.Net.HttpStatusCode.PartialContent &&
            response.Content.Headers.ContentType?.MediaType?.Equals("text/html", StringComparison.OrdinalIgnoreCase) == true)
        {
            var page = await ExecuteWithRedirectsAsync(HttpMethod.Get, url, referer, cookies, userAgent, isRangeProbe: false, ct);
            if (page.Response?.IsSuccessStatusCode == true)
            {
                response.Dispose();
                (response, finalUrl) = (page.Response, page.FinalUrl);
            }
            else page.Response?.Dispose();
        }

        using (response)

        {
            bool isHtml = response.Content.Headers.ContentType?.MediaType?.Equals("text/html", StringComparison.OrdinalIgnoreCase) == true;
            var probeBuf = new byte[isHtml ? 32 * 1024 : 64]; // ara sayfadaki yönlendirme <head> içindedir
            int probeLength = 0;

            try

            {

                // Yanıt gövdesinin tamamını RAM'e indirmek yerine sadece ilk birkaç baytı oku (200 OK yanıtlarında 1GB RAM şişmesini önler)

                using var stream = await response.Content.ReadAsStreamAsync(ct);

                

                probeLength = await stream.ReadAtLeastAsync(probeBuf, isHtml ? probeBuf.Length : 1, throwOnEndOfStream: false, ct);

            }

            catch { }



            if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.PartialContent)

            {

                _logger.LogWarning("Range probe başarısız: HTTP {StatusCode} {ReasonPhrase}", (int)response.StatusCode, response.ReasonPhrase);

                return new Network.ProbeResult

                {

                    FinalUrl = finalUrl,

                    FileName = FileNameSanitizer.ExtractFromUrl(finalUrl) ?? "downloaded_file",

                    IsSuccess = false,

                    ErrorMessage = Exceptions.DownloadErrorClassifier.ClassifyResponse(response).Message

                };

            }



            var result = BuildResult(url, finalUrl, response.Headers, response.Content.Headers);
            var body = probeBuf.AsSpan(0, probeLength);
            if (IsWebPageInsteadOfFile(result.FileName, response.Content.Headers, body) ||
                IsWebPageInsteadOfFile(expectedFileName, response.Content.Headers, body))
            {
                var target = FindPageRedirect(System.Text.Encoding.UTF8.GetString(probeBuf, 0, probeLength), finalUrl, expectedFileName);
                if (target is not null && pageHops < 3)
                {
                    _logger.LogInformation("Ara sayfa gerçek dosyaya yönlendiriyor: {Url} -> {Target}", url, target);
                    var keepCookies = Network.NetworkSecurityPolicy.ShouldPreserveSensitiveHeaders(new Uri(finalUrl), target);
                    var hopped = await RangeProbeAsync(target.AbsoluteUri, finalUrl, keepCookies ? cookies : null, userAgent, ct, pageHops + 1, expectedFileName);
                    hopped.ViaWebPage = true;
                    return hopped;
                }

                _logger.LogWarning("Dosya yerine web sayfası geldi: {Url}", url);
                return new Network.ProbeResult
                {
                    FinalUrl = finalUrl,
                    FileName = result.FileName,
                    IsSuccess = false,
                    ErrorMessage = WebPageInsteadOfFile
                };
            }
            return result;

        }

    }



    private async Task<(HttpResponseMessage? Response, string FinalUrl, string? Error)> ExecuteWithRedirectsAsync(

        HttpMethod method,

        string startUrl,

        string? referer,

        string? cookies,

        string? userAgent,

        bool isRangeProbe,

        CancellationToken ct)

    {

        string currentUrl = startUrl;

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var initialUri = new Uri(startUrl);

        string? activeCookies = cookies;



        for (int redirectCount = 0; redirectCount <= MaxRedirects; redirectCount++)

        {

            if (!visited.Add(currentUrl))

            {

                return (null, currentUrl, $"Yönlendirme döngüsü tespit edildi: {currentUrl}");

            }



            // Cross-domain veya HTTPS->HTTP yönlendirmede çerez sızıntısını engelle (P3-05)

            var currentUri = new Uri(currentUrl);

            if (!Network.NetworkSecurityPolicy.ShouldPreserveSensitiveHeaders(initialUri, currentUri))

            {

                if (!string.IsNullOrEmpty(activeCookies))

                {

                    _logger.LogWarning("Cross-domain veya protokol düşürme yönlendirmesi tespit edildi ({Original} -> {Target}), çerezler temizleniyor",

                        initialUri.Host, currentUri.Host);

                    activeCookies = null;

                }

            }



            if (Network.NetworkSecurityPolicy.IsHttpsDowngrade(initialUri, currentUri))

            {

                _logger.LogWarning("HTTPS -> HTTP protokol düşürme (downgrade) yönlendirmesi tespit edildi: {Target}", currentUrl);

            }



            HttpRequestMessage request = BuildRequest(method, currentUrl, referer, activeCookies, userAgent);

            if (isRangeProbe)

            {

                request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 0);

            }



            HttpResponseMessage response;

            try

            {

                response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

            }

            catch (HttpRequestException ex) when (ex.Message.Contains("redirect", StringComparison.OrdinalIgnoreCase))

            {

                return (null, currentUrl, $"Yönlendirme döngüsü veya çok fazla yönlendirme: {ex.Message}");

            }

            catch (Exception ex)

            {

                return (null, currentUrl, Exceptions.DownloadErrorClassifier.Describe(ex));

            }



            // Eğer otomatik yönlendirme ile başka bir URL'e varılmışsa

            var autoFinalUri = response.RequestMessage?.RequestUri?.ToString();

            if (!string.IsNullOrEmpty(autoFinalUri) && !string.Equals(autoFinalUri, currentUrl, StringComparison.OrdinalIgnoreCase))

            {

                currentUrl = autoFinalUri;

            }



            if (!IsRedirect(response.StatusCode))

            {

                return (response, currentUrl, null);

            }



            // Manuel 3xx yönlendirme durumu
            var location = response.Headers.Location;
            if (location is null)
            {
                // 1. response.Headers içinden ham Location başlığını almayı dene (unescaped veya özel Uri karakterleri için)
                if (response.Headers.TryGetValues("Location", out var rawLocValues) ||
                    response.Content.Headers.TryGetValues("Location", out rawLocValues) ||
                    response.Content.Headers.TryGetValues("Content-Location", out rawLocValues))
                {
                    var rawLoc = rawLocValues.FirstOrDefault()?.Trim().Trim('"', '\'');
                    if (!string.IsNullOrWhiteSpace(rawLoc))
                    {
                        if (!Uri.TryCreate(rawLoc, UriKind.RelativeOrAbsolute, out location))
                        {
                            try
                            {
                                var escaped = Uri.EscapeUriString(rawLoc);
                                Uri.TryCreate(escaped, UriKind.RelativeOrAbsolute, out location);
                            }
                            catch { }
                        }
                    }
                }

                // 2. Refresh başlığı kontrolü (Örn: "Refresh: 0; url=https://...")
                if (location is null && (response.Headers.TryGetValues("Refresh", out var refreshValues) ||
                                         response.Content.Headers.TryGetValues("Refresh", out refreshValues)))
                {
                    var refreshStr = refreshValues.FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(refreshStr))
                    {
                        var urlIndex = refreshStr.IndexOf("url=", StringComparison.OrdinalIgnoreCase);
                        if (urlIndex >= 0)
                        {
                            var rawUrl = refreshStr[(urlIndex + 4)..].Trim().Trim('"', '\'');
                            if (!Uri.TryCreate(rawUrl, UriKind.RelativeOrAbsolute, out location))
                            {
                                try
                                {
                                    var escaped = Uri.EscapeUriString(rawUrl);
                                    Uri.TryCreate(escaped, UriKind.RelativeOrAbsolute, out location);
                                }
                                catch { }
                            }
                        }
                    }
                }
            }

            var statusCode = response.StatusCode;
            response.Dispose();

            if (location is null)
            {
                return (null, currentUrl, $"Yönlendirme yanıtında (HTTP {(int)statusCode}) geçerli bir Location başlığı bulunamadı.");
            }



            var baseUri = new Uri(currentUrl);

            currentUrl = new Uri(baseUri, location).ToString();

        }



        return (null, currentUrl, $"Maksimum yönlendirme sınırı ({MaxRedirects}) aşıldı.");

    }



    private static bool IsRedirect(System.Net.HttpStatusCode code) =>

        code is System.Net.HttpStatusCode.MovedPermanently

             or System.Net.HttpStatusCode.Found

             or System.Net.HttpStatusCode.SeeOther

             or System.Net.HttpStatusCode.TemporaryRedirect

             or (System.Net.HttpStatusCode)308;



    private Network.ProbeResult BuildResult(

        string originalUrl,

        string finalUrl,

        System.Net.Http.Headers.HttpResponseHeaders responseHeaders,

        System.Net.Http.Headers.HttpContentHeaders contentHeaders)

    {

        // Dosya adı belirleme (öncelik sırası)

        string? fileName =

            FileNameSanitizer.ExtractFromContentDisposition(

                contentHeaders.ContentDisposition?.ToString()) ??

            FileNameSanitizer.ExtractFromUrl(finalUrl) ??

            FileNameSanitizer.ExtractFromUrl(originalUrl);



        // MIME'den uzantı tahmini

        string? mimeType = contentHeaders.ContentType?.MediaType;

        string fallbackExt = GetExtensionFromMime(mimeType);



        fileName = FileNameSanitizer.Sanitize(fileName, fallbackExt);



        // Range desteği: Accept-Ranges: bytes veya sunucunun Content-Range dönmesi

        bool supportsRange = (responseHeaders.AcceptRanges?.Contains("bytes") == true) ||

                             (contentHeaders.ContentRange != null);



        // Boyut belirleme: 206 Partial Content yanıtlarında Content-Length sadece parçanın boyutudur (örn 1 byte).

        // Gerçek dosya boyutu her zaman Content-Range başlığında (/52428800) yer alır!

        long contentLength = -1;



        if (contentHeaders.ContentRange?.Length.HasValue == true)

        {

            contentLength = contentHeaders.ContentRange.Length.Value;

            supportsRange = true;

        }

        else if (contentHeaders.TryGetValues("Content-Range", out var rangeValues) ||

                 responseHeaders.TryGetValues("Content-Range", out rangeValues))

        {

            var rangeStr = rangeValues.FirstOrDefault() ?? "";

            var match = System.Text.RegularExpressions.Regex.Match(rangeStr, @"/(\d+)");

            if (match.Success)

            {

                contentLength = long.Parse(match.Groups[1].Value);

                supportsRange = true;

            }

        }

        else if (contentHeaders.ContentLength.HasValue)

        {

            contentLength = contentHeaders.ContentLength.Value;

        }



        // Content-Encoding kontrolü (gzip vb. — parçalı indirmeyi engeller)

        bool hasEncoding = contentHeaders.ContentEncoding?.Any() == true;



        string? etag = responseHeaders.ETag?.Tag;

        string? lastModified = contentHeaders.LastModified?.ToString("R");



        _logger.LogInformation(

            "Probe tamamlandı: {FileName}, Boyut={Size}, Range={Range}, ETag={ETag}",

            fileName, contentLength, supportsRange, etag);



        return new Network.ProbeResult

        {

            FinalUrl = finalUrl,

            FileName = fileName,

            ContentLength = contentLength,

            SupportsRange = supportsRange,

            ContentType = mimeType,

            ETag = etag,

            LastModified = lastModified,

            HasContentEncoding = hasEncoding,

            IsSuccess = true

        };

    }



    private HttpRequestMessage BuildRequest(

        HttpMethod method, string url,

        string? referer, string? cookies, string? userAgent)

    {

        var request = new HttpRequestMessage(method, url);

        request.Headers.TryAddWithoutValidation("User-Agent", userAgent ?? Network.NetworkConstants.DefaultUserAgent);

        // Cloudflare, Akamai ve modern WAF sistemlerinin bot engeline takılmamak için standart tarayıcı başlıkları
        request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,application/pdf,*/*;q=0.8");
        request.Headers.TryAddWithoutValidation("Accept-Language", "tr-TR,tr;q=0.9,en-US;q=0.8,en;q=0.7");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Dest", "document");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Mode", "navigate");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", Network.FetchSiteHeader.Resolve(referer, url));
        request.Headers.TryAddWithoutValidation("Upgrade-Insecure-Requests", "1");



        if (!string.IsNullOrWhiteSpace(referer))

            request.Headers.TryAddWithoutValidation("Referer", referer);



        if (!string.IsNullOrWhiteSpace(cookies))

            request.Headers.TryAddWithoutValidation("Cookie", cookies);



        // Sıkıştırma isteme (Content-Length tutarsızlığı yaratır)

        request.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");



        return request;

    }



    private static string GetExtensionFromMime(string? mime) => mime switch

    {

        "video/mp4" => ".mp4",

        "video/webm" => ".webm",

        "video/x-matroska" => ".mkv",

        "video/quicktime" => ".mov",

        "video/x-msvideo" => ".avi",

        "audio/mpeg" => ".mp3",

        "audio/ogg" => ".ogg",

        "audio/flac" => ".flac",

        "audio/wav" or "audio/x-wav" => ".wav",

        "audio/aac" => ".aac",

        "application/pdf" => ".pdf",

        "application/epub+zip" => ".epub",

        "application/zip" or "application/x-zip-compressed" => ".zip",

        "application/x-rar-compressed" or "application/vnd.rar" or "application/x-rar" => ".rar",

        "application/x-7z-compressed" or "application/7z-compressed" or "application/x-compressed" => ".7z",

        "application/x-tar" => ".tar",

        "application/x-gzip" or "application/gzip" => ".gz",

        "application/x-bzip2" or "application/x-bzip" => ".bz2",

        "application/x-xz" => ".xz",

        "application/zstd" => ".zst",

        "application/x-iso9660-image" => ".iso",

        "application/x-apple-diskimage" => ".dmg",

        "application/vnd.android.package-archive" => ".apk",

        "application/x-debian-package" => ".deb",

        "application/x-redhat-package-manager" => ".rpm",

        "application/x-bittorrent" => ".torrent",

        "application/octet-stream" => ".bin",

        "image/jpeg" => ".jpg",

        "image/png" => ".png",

        "image/gif" => ".gif",

        "image/webp" => ".webp",

        "image/svg+xml" => ".svg",

        _ => string.Empty

    };

}

