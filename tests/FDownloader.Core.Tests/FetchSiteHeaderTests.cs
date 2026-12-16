using FDownloader.Core.Network;
using Xunit;

namespace FDownloader.Core.Tests;

public class FetchSiteHeaderTests
{
    [Theory]
    [InlineData(null, "https://site.com/a.zip", "none")]
    [InlineData("https://site.com/sayfa", "https://site.com/a.zip", "same-origin")]
    [InlineData("https://www.site.com/sayfa", "https://cdn.site.com/a.zip", "same-site")]
    [InlineData("https://site.com/sayfa", "https://site.com:8443/a.zip", "same-site")]
    [InlineData("https://baska.com/sayfa", "https://site.com/a.zip", "cross-site")]
    [InlineData("https://kotusite.com/sayfa", "https://site.com/a.zip", "cross-site")]
    [InlineData("http://site.com/sayfa", "https://site.com/a.zip", "cross-site")]
    [InlineData("bozuk", "https://site.com/a.zip", "cross-site")]
    public void KaynakSayfayaGoreDogruDegerDoner(string? referer, string url, string beklenen) =>
        Assert.Equal(beklenen, FetchSiteHeader.Resolve(referer, url));
}
