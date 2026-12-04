using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacyAiTests
{
    private static AgentSession Row(string tool, string status) => new(
        "sensitive-session-id", tool, "sensitive-name", "sensitive-project", status,
        "sensitive-waiting", 1, 2, Pid: 1234, Model: "sensitive-model", TotalTokens: 999,
        LastTool: "sensitive-tool", Title: "sensitive-prompt");

    [Fact]
    public void ProjectionAllowsOnlyKnownProvidersAndAggregateStates()
    {
        var ai = LegacyAi.From([Row("codex", "busy"), Row("codex", "idle"),
            Row("claude", "waiting"), Row("claude", "sensitive-status"), Row("other-sensitive-provider", "busy")]);
        Assert.Equal("session-monitor", ai.Source);
        Assert.Equal("recent-observed", ai.Semantics);
        Assert.Equal("unverified", ai.Coverage);
        Assert.Equal(new LegacyAiProvider("codex", 2, 1, 0, 1, 0), ai.Providers[0]);
        Assert.Equal(new LegacyAiProvider("claude", 2, 0, 1, 0, 1), ai.Providers[1]);
        var json = JsonSerializer.Serialize(ai, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("sensitive", json);
        Assert.DoesNotContain("999", json);
        Assert.DoesNotContain("1234", json);
    }

    [Fact]
    public void EmptySnapshotMeansNoObservedSessionsNotAvailableOrInstalled()
    {
        var ai = LegacyAi.From([]);
        Assert.Equal("unverified", ai.Coverage);
        Assert.All(ai.Providers, p => Assert.Equal(0, p.RecentSessions));
        var json = JsonSerializer.Serialize(ai, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("installed", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("available", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("quota", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StateOnlyExposesAggregatesWhenExplicitlyRequestedAndAuthenticated()
    {
        var sessions = new LegacySessionStore();
        var monitor = new SessionMonitor(NullLogger<SessionMonitor>.Instance) { Sessions = [Row("codex", "busy")] };
        var system = new SystemMonitor(NullLogger<SystemMonitor>.Instance);
        var services = new ServiceCollection().AddSingleton(system).AddSingleton(monitor).BuildServiceProvider();
        var gate = new LegacyBrowserGate(new LegacyOptions { Enabled = true, Host = "127.0.0.1", Port = 8767 },
            new LegacyPairingService(), sessions);
        var cookie = sessions.Create(DateTimeOffset.UtcNow)!;
        async Task<DefaultHttpContext> Send(string method, string query, bool authenticated)
        {
            var c = new DefaultHttpContext { RequestServices = services };
            c.Connection.RemoteIpAddress = IPAddress.Loopback;
            c.Request.Scheme = "https"; c.Request.Host = new HostString("127.0.0.1", 8767);
            c.Request.Method = method; c.Request.Path = "/legacy/api/v1/state"; c.Request.QueryString = new QueryString(query);
            if (authenticated) c.Request.Headers.Cookie = LegacyBrowserGate.Cookie + "=" + cookie;
            c.Response.Body = new MemoryStream();
            await gate.InvokeAsync(c);
            return c;
        }
        Assert.Equal(401, (await Send("GET", "?includeAi=1", false)).Response.StatusCode);
        Assert.Equal(405, (await Send("POST", "?includeAi=1", true)).Response.StatusCode);
        var normal = await Send("GET", "", true);
        normal.Response.Body.Position = 0;
        using (var json = await JsonDocument.ParseAsync(normal.Response.Body)) Assert.False(json.RootElement.TryGetProperty("ai", out _));
        var included = await Send("GET", "?includeAi=1", true);
        Assert.Equal(200, included.Response.StatusCode);
        Assert.Equal("no-store", included.Response.Headers.CacheControl.ToString());
        included.Response.Body.Position = 0;
        var raw = await new StreamReader(included.Response.Body).ReadToEndAsync();
        Assert.DoesNotContain("sensitive", raw);
        Assert.DoesNotContain("999", raw);
        using var result = JsonDocument.Parse(raw);
        var ai = result.RootElement.GetProperty("ai");
        Assert.Equal("recent-observed", ai.GetProperty("semantics").GetString());
        Assert.Equal("unverified", ai.GetProperty("coverage").GetString());
        Assert.Equal(1, ai.GetProperty("providers")[0].GetProperty("recentSessions").GetInt32());
    }
}
