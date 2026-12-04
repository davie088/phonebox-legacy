using System.Net;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>Dedicated listener: no native or administrative endpoints are reachable through it.</summary>
internal sealed class LegacyBrowserGate(LegacyOptions options, LegacyPairingService pairing, LegacySessionStore sessions)
{
    private readonly object rateLock = new();
    private readonly Dictionary<string, (DateTimeOffset Until, int Count)> rates = new();
    internal const string Cookie = "phonebox_legacy";

    internal async Task InvokeAsync(HttpContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;
        res.Headers.CacheControl = "no-store";
        res.Headers.XContentTypeOptions = "nosniff";
        res.Headers["X-Frame-Options"] = "DENY";
        res.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
        if (!options.Enabled || !req.IsHttps || !string.Equals(req.Host.Host, options.Host, StringComparison.OrdinalIgnoreCase)
            || (req.Host.Port ?? 443) != options.Port || !AllowRate(ctx.Connection.RemoteIpAddress, DateTimeOffset.UtcNow))
        { res.StatusCode = 403; return; }
        var origin = req.Headers.Origin.ToString();
        var expected = options.Port == 443 ? $"https://{req.Host.Host}" : $"https://{req.Host.Host}:{options.Port}";
        if (origin != "" && !string.Equals(origin, expected, StringComparison.OrdinalIgnoreCase)) { res.StatusCode = 403; return; }
        var path = req.Path.Value;
        if (req.Method == "GET" && path is "/legacy/" or "/legacy/app.js" or "/legacy/style.css")
        {
            var file = path == "/legacy/" ? "index.html" : path[8..];
            using var stream = AppPaths.Resource("legacy/" + file);
            if (stream is null) { res.StatusCode = 404; return; }
            res.ContentType = file.EndsWith(".js") ? "text/javascript; charset=utf-8" : file.EndsWith(".css") ? "text/css; charset=utf-8" : "text/html; charset=utf-8";
            await stream.CopyToAsync(res.Body); return;
        }
        if (req.Method == "POST" && path is "/legacy/pair" or "/legacy/api/v1/session/revoke")
        {
            // Exact Origin and non-simple header are both mandatory; no CORS is granted.
            if (origin != expected || req.Headers["X-PhoneBox-Legacy"] != "1") { res.StatusCode = 403; return; }
            if (req.ContentLength is null or > 256) { res.StatusCode = 400; return; }
            if (path == "/legacy/pair")
            {
                if (!req.HasJsonContentType()) { res.StatusCode = 400; return; }
                PairRequest? body;
                try { body = await req.ReadFromJsonAsync<PairRequest>(); } catch (Exception e) when (e is JsonException or BadHttpRequestException or InvalidOperationException or IOException) { res.StatusCode = 400; return; }
                var id = sessions.Create(DateTimeOffset.UtcNow);
                if (id is null) { res.StatusCode = 429; return; }
                if (!pairing.Claim(body?.Code, DateTimeOffset.UtcNow)) { sessions.Revoke(id); res.StatusCode = 403; return; }
                res.Cookies.Append(Cookie, id, new CookieOptions { Secure = true, HttpOnly = true, Path = "/legacy/", MaxAge = LegacySessionStore.Lifetime, SameSite = CookieSameSite(req.Headers.UserAgent.ToString()) });
                await res.WriteAsJsonAsync(new { ok = true }); return;
            }
            sessions.Revoke(req.Cookies[Cookie]);
            res.Cookies.Delete(Cookie, new CookieOptions { Secure = true, HttpOnly = true, Path = "/legacy/", SameSite = CookieSameSite(req.Headers.UserAgent.ToString()) });
            await res.WriteAsJsonAsync(new { ok = true }); return;
        }
        if (req.Method != "GET") { res.StatusCode = 405; return; }
        if (!sessions.Valid(req.Cookies[Cookie], DateTimeOffset.UtcNow)) { res.StatusCode = 401; return; }
        if (path == "/legacy/api/v1/session") { await res.WriteAsJsonAsync(new { authenticated = true }); return; }
        if (path == "/legacy/api/v1/health") { await res.WriteAsJsonAsync(new { status = "ok", version = "1" }); return; }
        if (path == "/legacy/api/v1/state")
        {
            var sample = ctx.RequestServices.GetRequiredService<SystemMonitor>().Snapshot();
            await res.WriteAsJsonAsync(new { machine = Environment.MachineName, os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                cpuPercent = sample?.Cpu, ramUsedGiB = sample is { RamTotalGb: > 0 } ? sample.RamUsedGb : (double?)null,
                ramTotalGiB = sample is { RamTotalGb: > 0 } ? sample.RamTotalGb : (double?)null,
                ramPercent = sample is { RamTotalGb: > 0 } ? Math.Round(100 * sample.RamUsedGb / sample.RamTotalGb, 1) : (double?)null,
                uptimeSeconds = sample?.UptimeSec, capturedAt = sample?.CapturedAt }); return;
        }
        res.StatusCode = 404;
    }

    private bool AllowRate(IPAddress? ip, DateTimeOffset now)
    {
        lock (rateLock)
        {
            foreach (var old in rates.Where(x => x.Value.Until <= now).Select(x => x.Key).ToArray()) rates.Remove(old);
            var key = ip?.ToString() ?? "unknown";
            if (!rates.TryGetValue(key, out var entry))
            {
                if (rates.Count >= 256) return false;
                rates[key] = (now.AddMinutes(1), 1); return true;
            }
            if (entry.Count >= 120) return false;
            rates[key] = (entry.Until, entry.Count + 1); return true;
        }
    }
    // iOS 12 has a documented SameSite bug on local/custom domains. CSRF protection does not depend on this attribute.
    internal static SameSiteMode CookieSameSite(string userAgent) =>
        userAgent.Contains("CPU OS 12_", StringComparison.OrdinalIgnoreCase)
        || userAgent.Contains("CPU iPhone OS 12_", StringComparison.OrdinalIgnoreCase)
            ? SameSiteMode.Unspecified : SameSiteMode.Strict;
    private sealed record PairRequest(string? Code);
}
