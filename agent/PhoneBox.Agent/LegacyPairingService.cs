using System.Security.Cryptography;
using System.Text;

namespace PhoneBox.Agent;

/// <summary>A single pending, owner-created browser pairing code. This service exposes no network endpoint.</summary>
internal sealed class LegacyPairingService
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    private const int MaxFailures = 10;
    private readonly object sync = new();
    private byte[]? code;
    private DateTimeOffset expires;
    private int failures;

    internal string Start(DateTimeOffset now)
    {
        var value = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        lock (sync)
        {
            code = Encoding.ASCII.GetBytes(value);
            expires = now + Lifetime;
            failures = 0;
        }
        return value;
    }

    internal bool Claim(string? value, DateTimeOffset now)
    {
        lock (sync)
        {
            if (code is null) return false;
            if (now >= expires) { code = null; return false; }
            if (value is null || value.Length != 32 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(value), code))
            {
                if (++failures >= MaxFailures) code = null;
                return false;
            }
            code = null;
            return true;
        }
    }
}
