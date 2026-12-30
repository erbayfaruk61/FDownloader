using FDownloader.Core.Events;
using FDownloader.Core.Network;
using FDownloader.Core.Tests.MockServer;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FDownloader.Core.Tests;

/// <summary>Uygulama, tarayıcıdaki indirmeyi ancak adresten dosya gelebiliyorsa devralır.</summary>
public class BrowserCaptureVerifyTests
{
    [Theory]
    [InlineData("kur.exe", null, "kur.exe")]      // ilk adres çalışıyor
    [InlineData("kur.exe", "sayfa", "kur.exe")]   // ilk adres çalışıyorsa son adrese bakılmaz
    [InlineData("sayfa", "kur.exe", "kur.exe")]   // ilk adres sayfa -> tarayıcının ulaştığı adres
    [InlineData("yok", "kur.exe", "kur.exe")]     // ilk adres hata -> tarayıcının ulaştığı adres
    [InlineData("baglanti", null, "kur.exe")]     // ara sayfadaki bağlantı
    [InlineData("sayfa", "yok", null)]            // hiçbiri olmuyor -> tarayıcıda kalsın
    [InlineData("sayfa", null, null)]
    public async Task DosyaGelenAdresSecilir(string ilk, string? son, string? beklenen)
    {
        using var server = new TestHttpServer();
        void Sayfa(string yol, string govde) => server.CustomHandlers[yol] = async (_, res) =>
        {
            res.ContentType = "text/html";
            await res.OutputStream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(govde));
        };
        Sayfa("/sayfa", "<!DOCTYPE html><html></html>");
        Sayfa("/baglanti", "<!DOCTYPE html><a href=\"/kur.exe\">indir</a>");
        server.CustomHandlers["/kur.exe"] = async (_, res) =>
        {
            res.ContentType = "application/octet-stream";
            await res.OutputStream.WriteAsync("MZ program"u8.ToArray());
        };
        server.CustomHandlers["/yok"] = (_, res) => { res.StatusCode = 404; return Task.CompletedTask; };
        server.Start();
        using var http = new HttpClient();
        using var bridge = new BrowserBridgeService(new DownloadEventBus(), NullLogger<BrowserBridgeService>.Instance, http);

        var sonuc = await bridge.ResolveDownloadAsync(new BrowserDownloadRequest
        {
            Url = server.BaseUrl + ilk,
            FinalUrl = son is null ? null : server.BaseUrl + son,
            FileName = "kur.exe",
            Verify = true
        });

        Assert.Equal(beklenen is null ? null : server.BaseUrl + beklenen, sonuc?.Url);
    }

    [Fact]
    public async Task BaskaSiteyeIlkAdresinCerezleriGitmez()
    {
        using var server = new TestHttpServer();
        string? gelenCerez = null;
        server.CustomHandlers["/dosya"] = async (req, res) =>
        {
            gelenCerez = req.Headers["Cookie"];
            res.ContentType = "application/octet-stream";
            await res.OutputStream.WriteAsync("MZ"u8.ToArray());
        };
        server.Start();
        using var http = new HttpClient(new SocketsHttpHandler { UseCookies = false });
        using var bridge = new BrowserBridgeService(new DownloadEventBus(), NullLogger<BrowserBridgeService>.Instance, http);

        var sonuc = await bridge.ResolveDownloadAsync(new BrowserDownloadRequest
        {
            Url = "http://ornek.invalid/indir",
            FinalUrl = server.BaseUrl + "dosya",
            Cookies = "gizli=1",
            FinalCookies = "hedef=2",
            Verify = true
        });

        Assert.Equal("hedef=2", sonuc?.Cookies);
        Assert.Equal("hedef=2", gelenCerez);
    }
}
