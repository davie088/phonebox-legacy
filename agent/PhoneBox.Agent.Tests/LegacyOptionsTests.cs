using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacyOptionsTests
{
    [Fact]
    public void LegacyIsDisabledForNewAndOldConfigurations()
    {
        Assert.False(new AgentConfig().Legacy.Enabled);
        Assert.False(JsonSerializer.Deserialize<AgentConfig>("{}")!.Legacy.Enabled);
    }
}
