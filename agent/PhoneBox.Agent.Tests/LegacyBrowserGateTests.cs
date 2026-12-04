using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacyBrowserGateTests
{
    [Fact]
    public void Ios12OmitsSameSiteForLocalDomainCompatibility()
    {
        Assert.Equal(SameSiteMode.Unspecified, LegacyBrowserGate.CookieSameSite("Mozilla/5.0 (iPad; CPU OS 12_5_7 like Mac OS X)"));
        Assert.Equal(SameSiteMode.Strict, LegacyBrowserGate.CookieSameSite("Modern browser"));
    }
    [Fact]
    public async Task PairStateAndRevokeAreIsolated()
    {
        var options = new LegacyOptions { Enabled = true, Host = "127.0.0.1", Port = 8767 };
        var pairing = new LegacyPairingService();
        var gate = new LegacyBrowserGate(options, pairing, new LegacySessionStore());
        var monitor = new SystemMonitor(NullLogger<SystemMonitor>.Instance);
        monitor.PublishSample(new PcSnapshot(42, null, "Test CPU", 4, 8, null, 0, 0, [new DiskInfo("secret-volume-name", 2, 8)], 10));
        var services = new ServiceCollection().AddSingleton(monitor).BuildServiceProvider();
        async Task<DefaultHttpContext> Send(string method, string path, string? body = null, string? cookie = null, string? origin = null, bool header = true)
        {
            var c = new DefaultHttpContext { RequestServices = services };
            c.Connection.RemoteIpAddress = IPAddress.Loopback;
            c.Request.Scheme = "https"; c.Request.Host = new HostString("127.0.0.1", 8767);
            c.Request.Method = method; c.Request.Path = path;
            c.Response.Body = new MemoryStream();
            if (cookie is not null) c.Request.Headers.Cookie = cookie;
            if (origin is not null) c.Request.Headers.Origin = origin;
            if (header) c.Request.Headers["X-PhoneBox-Legacy"] = "1";
            if (body is not null) { var bytes = Encoding.UTF8.GetBytes(body); c.Request.Body = new MemoryStream(bytes); c.Request.ContentLength = bytes.Length; c.Request.ContentType = "application/json"; }
            await gate.InvokeAsync(c); return c;
        }
        Assert.Equal(401, (await Send("GET", "/legacy/api/v1/state")).Response.StatusCode);
        Assert.Equal(405, (await Send("DELETE", "/legacy/api/v1/state")).Response.StatusCode);
        var code = pairing.Start(DateTimeOffset.UtcNow);
        Assert.Equal(403, (await Send("POST", "/legacy/pair", "{\"code\":\"" + code + "\"}", origin: "https://evil.invalid")).Response.StatusCode);
        var paired = await Send("POST", "/legacy/pair", "{\"code\":\"" + code + "\"}", origin: "https://127.0.0.1:8767");
        Assert.Equal(200, paired.Response.StatusCode);
        var setCookie = paired.Response.Headers.SetCookie.ToString();
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/legacy/", setCookie, StringComparison.OrdinalIgnoreCase);
        var cookie = setCookie.Split(';')[0];
        var state = await Send("GET", "/legacy/api/v1/state", cookie: cookie);
        Assert.Equal(200, state.Response.StatusCode);
        state.Response.Body.Position = 0;
        var json = await new StreamReader(state.Response.Body).ReadToEndAsync();
        Assert.Contains("42", json); Assert.DoesNotContain("secret-volume-name", json);
        using (var stateJson = System.Text.Json.JsonDocument.Parse(json))
        {
            var root = stateJson.RootElement;
            Assert.Equal("Test CPU", root.GetProperty("cpuModel").GetString());
            Assert.Equal(4, root.GetProperty("ramAvailableGiB").GetDouble());
            Assert.Equal(8, root.GetProperty("disks")[0].GetProperty("totalGiB").GetDouble());
            Assert.Equal(System.Text.Json.JsonValueKind.Null, root.GetProperty("cpuTemperatureC").ValueKind);
        }
        Assert.Equal(404, (await Send("GET", "/api/settings", cookie: cookie)).Response.StatusCode);
        Assert.Equal(403, (await Send("POST", "/legacy/api/v1/session/revoke", "{}", cookie, "https://127.0.0.1:8767", false)).Response.StatusCode);
        Assert.Equal(200, (await Send("POST", "/legacy/api/v1/session/revoke", "{}", cookie, "https://127.0.0.1:8767")).Response.StatusCode);
        Assert.Equal(401, (await Send("GET", "/legacy/api/v1/state", cookie: cookie)).Response.StatusCode);
    }

    [Fact]
    public async Task WrongHostAndExcessRequestsAreRejected()
    {
        var gate = new LegacyBrowserGate(new LegacyOptions { Enabled = true, Host = "127.0.0.1", Port = 8767 }, new LegacyPairingService(), new LegacySessionStore());
        var c = new DefaultHttpContext();
        c.Connection.RemoteIpAddress = IPAddress.Loopback;
        c.Request.Scheme = "https"; c.Request.Host = new HostString("attacker.invalid", 8767);
        c.Request.Method = "GET"; c.Request.Path = "/legacy/";
        c.Response.Body = new MemoryStream();
        await gate.InvokeAsync(c);
        Assert.Equal(403, c.Response.StatusCode);
        for (var i = 0; i < 121; i++)
        {
            c = new DefaultHttpContext(); c.Connection.RemoteIpAddress = IPAddress.Loopback;
            c.Request.Scheme = "https"; c.Request.Host = new HostString("127.0.0.1", 8767);
            c.Request.Method = "GET"; c.Request.Path = "/legacy/api/v1/state";
            c.Response.Body = new MemoryStream(); await gate.InvokeAsync(c);
        }
        Assert.Equal(403, c.Response.StatusCode);
    }

    [Fact]
    public async Task FullSessionStoreDoesNotConsumePairingCode()
    {
        var sessions = new LegacySessionStore();
        var pairing = new LegacyPairingService();
        var now = DateTimeOffset.UtcNow;
        var first = sessions.Create(now)!;
        for (var i = 1; i < 16; i++) Assert.NotNull(sessions.Create(now));
        var code = pairing.Start(now);
        var gate = new LegacyBrowserGate(new LegacyOptions { Enabled = true, Host = "localhost", Port = 443 }, pairing, sessions);
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https"; context.Request.Host = new HostString("localhost");
        context.Request.Method = "POST"; context.Request.Path = "/legacy/pair";
        context.Request.Headers.Origin = "https://localhost";
        context.Request.Headers["X-PhoneBox-Legacy"] = "1";
        var bytes = Encoding.UTF8.GetBytes("{\"code\":\"" + code + "\"}");
        context.Request.Body = new MemoryStream(bytes); context.Request.ContentLength = bytes.Length; context.Request.ContentType = "application/json";
        context.Response.Body = new MemoryStream();
        await gate.InvokeAsync(context);
        Assert.Equal(429, context.Response.StatusCode);
        sessions.Revoke(first);
        Assert.True(pairing.Claim(code, DateTimeOffset.UtcNow));
    }
}
