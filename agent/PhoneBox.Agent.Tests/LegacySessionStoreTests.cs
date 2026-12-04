using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacySessionStoreTests
{
    [Fact]
    public void SessionsExpireAndCanBeRevoked()
    {
        var store = new LegacySessionStore();
        var now = DateTimeOffset.UtcNow;
        var first = store.Create(now)!;
        Assert.True(store.Valid(first, now));
        store.Revoke(first);
        Assert.False(store.Valid(first, now));
        var second = store.Create(now)!;
        Assert.False(store.Valid(second, now + LegacySessionStore.Lifetime));
        store.Create(now);
        store.RevokeAll();
        Assert.Equal(0, store.Count(now));
    }

    [Fact]
    public void AdministrativeIdentifierIsNotTheCookieAndRevokesOnlyItsSession()
    {
        var store = new LegacySessionStore();
        var now = DateTimeOffset.UtcNow;
        var cookie = store.Create(now)!;
        var other = store.Create(now)!;
        var json = System.Text.Json.JsonSerializer.Serialize(store.List(now));
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var id = doc.RootElement[0].GetProperty("id").GetString()!;
        Assert.NotEqual(cookie, id);
        Assert.True(store.RevokeById(id));
        Assert.False(store.Valid(cookie, now));
        Assert.True(store.Valid(other, now));
    }
}
