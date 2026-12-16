namespace FDownloader.Core.Network;

/// <summary>
/// Sec-Fetch-Site değerini gerçek kaynak sayfaya göre hesaplar.
/// Sabit "cross-site" göndermek, siteler tarafından hotlink sayılıp 403 ile reddedilmeye yol açar.
/// </summary>
public static class FetchSiteHeader
{
    public static string Resolve(string? referer, string url)
    {
        // Kaynak sayfa yok: kullanıcı adresi kendisi girdi
        if (string.IsNullOrWhiteSpace(referer)) return "none";

        if (!Uri.TryCreate(referer, UriKind.Absolute, out var from) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var to) ||
            from.Scheme != to.Scheme)
            return "cross-site";

        if (from.Host == to.Host)
            return from.Port == to.Port ? "same-origin" : "same-site";

        // Yalnızca alt/üst alan adı ilişkisi tanınır; emin olunamayan durum cross-site kalır
        var a = StripWww(from.Host);
        var b = StripWww(to.Host);
        return a == b || a.EndsWith("." + b, StringComparison.Ordinal) || b.EndsWith("." + a, StringComparison.Ordinal)
            ? "same-site"
            : "cross-site";
    }

    private static string StripWww(string host) =>
        host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
}
