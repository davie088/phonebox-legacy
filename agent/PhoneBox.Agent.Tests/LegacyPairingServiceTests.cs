using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacyPairingServiceTests
{
    [Fact]
    public void ConcurrentClaimsSucceedOnlyOnce()
    {
        var service = new LegacyPairingService();
        var now = DateTimeOffset.UtcNow;
        var code = service.Start(now);
        var successes = 0;
        Parallel.For(0, 32, _ => { if (service.Claim(code, now)) Interlocked.Increment(ref successes); });
        Assert.Equal(1, successes);
    }
    [Fact]
    public void CodeIsSingleUseAndExpires()
    {
        var service = new LegacyPairingService();
        var now = DateTimeOffset.UtcNow;
        var code = service.Start(now);
        Assert.True(service.Claim(code, now));
        Assert.False(service.Claim(code, now));
        code = service.Start(now);
        Assert.False(service.Claim(code, now + LegacyPairingService.Lifetime));
    }

    [Fact]
    public void RepeatedInvalidAttemptsInvalidateCode()
    {
        var service = new LegacyPairingService();
        var now = DateTimeOffset.UtcNow;
        var code = service.Start(now);
        for (var i = 0; i < 10; i++) Assert.False(service.Claim("invalid", now));
        Assert.False(service.Claim(code, now));
    }
}
