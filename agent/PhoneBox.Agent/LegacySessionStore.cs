using System.Security.Cryptography;

namespace PhoneBox.Agent;

/// <summary>In-memory browser sessions; restarting the agent revokes all sessions.</summary>
internal sealed class LegacySessionStore
{
    private readonly object sync = new();
    private readonly Dictionary<string, (string Id, DateTimeOffset Expires)> sessions = new();
    internal static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);
    private const int Limit = 16;

    internal string? Create(DateTimeOffset now)
    {
        lock (sync)
        {
            Cleanup(now);
            if (sessions.Count >= Limit) return null;
            var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            sessions.Add(id, (Convert.ToHexString(RandomNumberGenerator.GetBytes(16)), now + Lifetime));
            return id;
        }
    }

    internal bool Valid(string? id, DateTimeOffset now)
    {
        lock (sync) { Cleanup(now); return id is not null && sessions.ContainsKey(id); }
    }

    internal void Revoke(string? id) { lock (sync) if (id is not null) sessions.Remove(id); }
    internal void RevokeAll() { lock (sync) sessions.Clear(); }
    internal bool RevokeById(string id)
    {
        lock (sync)
        {
            var key = sessions.FirstOrDefault(x => x.Value.Id == id).Key;
            return key is not null && sessions.Remove(key);
        }
    }
    internal object[] List(DateTimeOffset now)
    {
        lock (sync) { Cleanup(now); return sessions.Values.Select(x => (object)new { id = x.Id, expiresAt = x.Expires }).ToArray(); }
    }
    internal int Count(DateTimeOffset now) { lock (sync) { Cleanup(now); return sessions.Count; } }
    private void Cleanup(DateTimeOffset now)
    {
        foreach (var key in sessions.Where(x => x.Value.Expires <= now).Select(x => x.Key).ToArray()) sessions.Remove(key);
    }
}
