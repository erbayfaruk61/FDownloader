using System.Net;
using System.Net.Sockets;
using FDownloader.Core.Domain;
using FDownloader.Core.Engine;
using FDownloader.Core.Engine.Exceptions;
using FDownloader.Core.Events;
using FDownloader.Core.Storage;
using FDownloader.Core.Tests.MockServer;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FDownloader.Core.Tests;

public class RealErrorReasonTests
{
    [Theory]
    [InlineData(SocketError.HostNotFound, "DNS")]
    [InlineData(SocketError.ConnectionRefused, "reddetti")]
    [InlineData(SocketError.ConnectionReset, "kesti")]
    [InlineData(SocketError.TimedOut, "zaman aşımı")]
    public void AgHatasiGercekNedeniSoyler(SocketError hata, string beklenen)
    {
        var ex = new HttpRequestException("genel", new SocketException((int)hata));
        Assert.Contains(beklenen, DownloadErrorClassifier.Describe(ex));
    }

    [Fact]
    public void ZamanAsimiIptalDiyeGosterilmez() =>
        Assert.Contains("zaman aşımı", DownloadErrorClassifier.Describe(new TaskCanceledException()));

    [Theory]
    [InlineData("/indir.exe", "text/html", "<!DOCTYPE html><html></html>", false)]
    [InlineData("/sayfa.html", "text/html", "<!DOCTYPE html><html></html>", true)]
    [InlineData("/yanlis-tur.exe", "text/html", "MZ program verisi", true)]
    public async Task DosyaYerineWebSayfasiGelirseHataVerir(string yol, string tur, string govde, bool basarili)
    {
        using var server = new TestHttpServer();
        server.CustomHandlers[yol] = async (_, res) =>
        {
            res.ContentType = tur;
            await res.OutputStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(govde));
        };
        server.Start();
        using var http = new HttpClient();
        var prober = new FDownloader.Core.Engine.Probe.DownloadProber(http, NullLogger<FDownloader.Core.Engine.Probe.DownloadProber>.Instance);

        var sonuc = await prober.ProbeAsync(server.BaseUrl.TrimEnd('/') + yol);

        Assert.Equal(basarili, sonuc.IsSuccess);
        if (!basarili) Assert.Contains("web sayfası", sonuc.ErrorMessage);
    }

    [Fact]
    public async Task AraSayfadakiYonlendirmeTakipEdilir()
    {
        using var server = new TestHttpServer();
        server.CustomHandlers["/ara.exe"] = async (_, res) =>
        {
            res.ContentType = "text/html";
            await res.OutputStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(
                "<!DOCTYPE html><html><head><meta http-equiv=\"refresh\" content=\"5;URL='/ayna/gercek.exe'\" /></head></html>"));
        };
        server.CustomHandlers["/ayna/gercek.exe"] = async (_, res) =>
        {
            res.ContentType = "application/octet-stream";
            await res.OutputStream.WriteAsync("MZ program"u8.ToArray());
        };
        server.Start();
        using var http = new HttpClient();
        var prober = new FDownloader.Core.Engine.Probe.DownloadProber(http, NullLogger<FDownloader.Core.Engine.Probe.DownloadProber>.Instance);

        var sonuc = await prober.ProbeAsync(server.BaseUrl + "ara.exe");

        Assert.True(sonuc.IsSuccess, sonuc.ErrorMessage);
        Assert.Equal("gercek.exe", sonuc.FileName);
        Assert.EndsWith("/ayna/gercek.exe", sonuc.FinalUrl);
    }

    /// <summary>Brother "downloadhowto.aspx": sayfa dosyayı JavaScript ile başlatır, yakalanan ad ise dosyanınkidir.</summary>
    [Theory]
    [InlineData("kur.exe", true)]
    [InlineData(null, false)]
    [InlineData("baska.exe", false)]
    public async Task BetikSayfasiDosyaYerineInmez(string? beklenenAd, bool basarili)
    {
        using var server = new TestHttpServer();
        server.CustomHandlers["/nasil.aspx"] = async (req, res) =>
        {
            var sayfa = System.Text.Encoding.UTF8.GetBytes(
                "\r\n<!DOCTYPE html><html><body><a href=\"/yardim.html\">?</a><a id=\"downloadfile\" href=\"/d/kur.exe\">indir</a></body></html>");
            res.ContentType = "text/html";
            if (req.Headers["Range"] == "bytes=0-0") // Brother gibi: aralık isteğine yalnızca ilk baytla yanıt verir
            {
                res.StatusCode = 206;
                res.Headers["Content-Range"] = $"bytes 0-0/{sayfa.Length}";
                sayfa = sayfa[..1];
            }
            await res.OutputStream.WriteAsync(sayfa);
        };
        server.CustomHandlers["/d/kur.exe"] = async (_, res) =>
        {
            res.ContentType = "application/octet-stream";
            await res.OutputStream.WriteAsync("MZ program"u8.ToArray());
        };
        server.Start();
        using var http = new HttpClient();
        var prober = new FDownloader.Core.Engine.Probe.DownloadProber(http, NullLogger<FDownloader.Core.Engine.Probe.DownloadProber>.Instance);

        var sonuc = await prober.ProbeAsync(server.BaseUrl + "nasil.aspx", expectedFileName: beklenenAd);

        Assert.Equal(basarili, sonuc.IsSuccess);
        if (basarili) Assert.EndsWith("/d/kur.exe", sonuc.FinalUrl);
        else Assert.Contains("web sayfası", sonuc.ErrorMessage);
    }

    /// <summary>Program aniden kapanınca parçalar "indiriliyor" kalır; yeniden açılışta dosya eksiksiz bitmeli.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AniKapanmaSonrasiDosyaEksiksizTamamlanir(bool parcali, bool geciciDosyaSilinmis)
    {
        var veri = new byte[4 * 1024 * 1024];
        new Random(9).NextBytes(veri);
        using var server = new TestHttpServer();
        server.CustomHandlers["/d.bin"] = async (req, res) =>
        {
            long bas = 0, son = veri.Length - 1;
            if (parcali && req.Headers["Range"] is { } r)
            {
                var a = r.Replace("bytes=", "").Split('-');
                bas = long.Parse(a[0]);
                if (a[1].Length > 0) son = long.Parse(a[1]);
                res.StatusCode = 206;
                res.Headers["Content-Range"] = $"bytes {bas}-{son}/{veri.Length}";
            }
            res.ContentLength64 = son - bas + 1;
            await res.OutputStream.WriteAsync(veri.AsMemory((int)bas, (int)(son - bas + 1)));
        };
        server.Start();

        var dir = Path.Combine(Path.GetTempPath(), "FDownloader_Kapanma_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var db = new Database(Path.Combine(dir, "t.db"), NullLogger<Database>.Instance);
            db.Initialize();
            var repo = new DownloadRepository(db, NullLogger<DownloadRepository>.Instance);
            using var http = new HttpClient();
            var task = new DownloadTask
            {
                OriginalUrl = $"{server.BaseUrl}d.bin", FinalUrl = $"{server.BaseUrl}d.bin",
                FileName = "d.bin", SaveDirectory = dir, TempFilePath = Path.Combine(dir, "d.bin.fdown"),
                TotalBytes = veri.Length, SupportsRange = parcali, SegmentCount = parcali ? 2 : 1
            };
            repo.AddTask(task);

            const int yarim = 100_000;
            var disk = new byte[veri.Length];
            if (parcali)
            {
                int orta = veri.Length / 2;
                // 0: eski sürümün bıraktığı bozuk kayıt (tamamlandı ama eksik), 1: yarıda kalmış
                task.Segments.Add(new Segment { TaskId = task.Id, Index = 0, StartByte = 0, EndByte = orta - 1, DownloadedBytes = yarim, Status = SegmentStatus.Completed });
                task.Segments.Add(new Segment { TaskId = task.Id, Index = 1, StartByte = orta, EndByte = veri.Length - 1, DownloadedBytes = yarim, Status = SegmentStatus.Downloading });
                Array.Copy(veri, orta, disk, orta, yarim);
            }
            else
            {
                task.Segments.Add(new Segment { TaskId = task.Id, Index = 0, StartByte = 0, EndByte = veri.Length - 1, DownloadedBytes = yarim, Status = SegmentStatus.Downloading });
            }
            Array.Copy(veri, 0, disk, 0, yarim);
            repo.AddSegments(task.Segments);
            if (!geciciDosyaSilinmis) await File.WriteAllBytesAsync(task.TempFilePath, disk);

            string? neden = null;
            var bus = new DownloadEventBus();
            bus.Subscribe<TaskFailedEvent>(e => neden = e.Reason);
            using var dl = new HttpDownloader(task, repo, bus, http, NullLoggerFactory.Instance);
            dl.Start();
            for (int i = 0; i < 150 && task.Status is not (DownloadStatus.Completed or DownloadStatus.Failed); i++)
                await Task.Delay(100);

            Assert.True(task.Status == DownloadStatus.Completed, neden);
            var inen = await File.ReadAllBytesAsync(task.FinalFilePath);
            Assert.True(veri.AsSpan().SequenceEqual(inen), "Dosya içeriği bozuk");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    [Fact]
    public void BolunenParcaVeritabaninaDogruYazilir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "FDownloader_Bolme_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var db = new Database(Path.Combine(dir, "t.db"), NullLogger<Database>.Instance);
            db.Initialize();
            var repo = new DownloadRepository(db, NullLogger<DownloadRepository>.Instance);
            var task = new DownloadTask { OriginalUrl = "https://site.com/a.bin", FileName = "a.bin", SaveDirectory = dir, TotalBytes = 1000 };
            repo.AddTask(task);
            var parcalar = new List<Segment> { new() { TaskId = task.Id, StartByte = 0, EndByte = 999, Status = SegmentStatus.Downloading } };
            repo.AddSegments(parcalar);

            var yeni = FDownloader.Core.Engine.Segmenter.SegmentPlanner.SplitLargestActiveSegment(parcalar, minSplitSizeBytes: 10)!;
            repo.AddSegments(new[] { yeni });
            repo.SaveSegmentProgress(parcalar);

            var kayitli = repo.GetAllTasks().Single().Segments;
            Assert.Equal(2, kayitli.Count);
            Assert.Equal(1000, kayitli.Sum(s => s.TotalBytes));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    /// <summary>Sunucu bazı bağlantıları 403 ile reddetse de tüm parçalar inince indirme başarılı sayılır.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BaglantiSinirliSunucu(bool hepReddet)
    {
        var veri = new byte[8 * 1024 * 1024];
        new Random(7).NextBytes(veri);
        int red = 0;

        using var server = new TestHttpServer();
        server.CustomHandlers["/sinirli"] = async (req, res) =>
        {
            var aralik = (req.Headers["Range"] ?? "bytes=0-").Replace("bytes=", "").Split('-');
            long bas = long.Parse(aralik[0]);
            long son = aralik[1].Length > 0 ? long.Parse(aralik[1]) : veri.Length - 1;

            if (bas > 0 && (hepReddet || Interlocked.Increment(ref red) == 1))
            {
                res.StatusCode = 403;
                res.Close();
                return;
            }

            if (bas == 0 && son > 1024) await Task.Delay(500); // diğer bağlantı önce reddedilsin
            res.StatusCode = 206;
            res.Headers["Content-Range"] = $"bytes {bas}-{son}/{veri.Length}";
            res.Headers["Accept-Ranges"] = "bytes";
            res.ContentLength64 = son - bas + 1;
            await res.OutputStream.WriteAsync(veri.AsMemory((int)bas, (int)(son - bas + 1)));
            res.Close();
        };
        server.Start();

        var dir = Path.Combine(Path.GetTempPath(), "FDownloader_RealError_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using var db = new Database(Path.Combine(dir, "t.db"), NullLogger<Database>.Instance);
            db.Initialize();
            var repo = new DownloadRepository(db, NullLogger<DownloadRepository>.Instance);
            var bus = new DownloadEventBus();
            string? neden = null;
            bus.Subscribe<TaskFailedEvent>(e => neden = e.Reason);
            using var http = new HttpClient();

            var task = new DownloadTask
            {
                OriginalUrl = $"{server.BaseUrl}sinirli",
                FileName = "veri.bin",
                SaveDirectory = dir,
                SegmentCount = 2,
                SupportsRange = true
            };
            repo.AddTask(task);
            using var dl = new HttpDownloader(task, repo, bus, http, NullLoggerFactory.Instance);
            dl.Start();
            for (int i = 0; i < 150 && task.Status is not (DownloadStatus.Completed or DownloadStatus.Failed); i++)
                await Task.Delay(100);
            await Task.Delay(200); // olay yayını durumdan hemen sonra gelir

            if (hepReddet)
            {
                Assert.Equal(DownloadStatus.Failed, task.Status);
                Assert.Contains("403", neden);
            }
            else
            {
                Assert.True(red >= 1); // red gerçekten yaşandı
                Assert.Null(neden);
                Assert.Equal(DownloadStatus.Completed, task.Status);
                Assert.Equal(veri, await File.ReadAllBytesAsync(task.FinalFilePath));
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
