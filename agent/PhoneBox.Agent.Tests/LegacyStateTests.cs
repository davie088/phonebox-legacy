using System.Text.Json;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LegacyStateTests
{
    [Fact]
    public void MissingSnapshotDoesNotInventReadings()
    {
        var state = LegacyState.From(null, "host", "os");
        Assert.Null(state.CpuPercent);
        Assert.Null(state.CpuModel);
        Assert.Null(state.RamAvailableGiB);
        Assert.Null(state.NetworkDownBytesPerSecond);
        Assert.Null(state.Disks);
        Assert.Null(state.Gpus);
    }

    [Fact]
    public void ProjectsRealValuesAndDoesNotDiscloseDiskLabelsOrGpuSource()
    {
        var gpu = new GpuInfo("Test GPU", 55, 61, 32, 150, 2, 8, 20, 1200, Source: "private-source", Driver: "private-driver");
        var sample = new PcSnapshot(23, 50, "Processor", 4, 16, gpu, 1200, 2400,
            [new DiskInfo("/home/private-user", 12, 20)], 3600, Gpus: [gpu], CapturedAt: DateTimeOffset.UnixEpoch) { NetworkRatesFresh = true };
        var state = LegacyState.From(sample, "host", "os");
        Assert.Equal(12, state.RamAvailableGiB);
        Assert.Equal(25, state.RamPercent);
        Assert.Equal(1200, state.NetworkDownBytesPerSecond);
        Assert.Equal(8, Assert.Single(state.Disks!).AvailableGiB);
        Assert.Equal(61, Assert.Single(state.Gpus!).TemperatureC);
        var json = JsonSerializer.Serialize(state, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("private-user", json);
        Assert.DoesNotContain("private-source", json);
        Assert.DoesNotContain("private-driver", json);
        Assert.Contains("\"cpuPercent\":23", json);
    }

    [Fact]
    public void InvalidOrUnavailableReadingsRemainNullAndListsAreBounded()
    {
        var gpu = new GpuInfo("GPU", double.NaN, null, null, null, 3, 2, null, null);
        var sample = new PcSnapshot(120, double.PositiveInfinity, "CPU", 10, 8, gpu, double.NaN, -1,
            Enumerable.Repeat(new DiskInfo("secret", 3, 2), 100).ToArray(), -1,
            Gpus: Enumerable.Repeat(gpu, 100).ToArray());
        var state = LegacyState.From(sample, "host", "os");
        Assert.Null(state.CpuPercent);
        Assert.Null(state.CpuTemperatureC);
        Assert.Null(state.CpuModel);
        Assert.Null(state.RamUsedGiB);
        Assert.Null(state.RamPercent);
        Assert.Null(state.RamAvailableGiB);
        Assert.Null(state.NetworkDownBytesPerSecond);
        Assert.Null(state.NetworkUpBytesPerSecond);
        Assert.Null(state.UptimeSeconds);
        Assert.Equal(8, state.Gpus!.Count);
        Assert.Null(state.Gpus[0].UtilizationPercent);
        Assert.Null(state.Gpus[0].VramUsedGiB);
        Assert.Equal(26, state.Disks!.Count);
        Assert.Null(state.Disks[0].UsedGiB);
        Assert.Null(state.Disks[0].AvailableGiB);
        JsonSerializer.Serialize(state); // non-finite source values cannot break the response
    }

    [Fact]
    public void UnavailableMemoryRemainsNullAsInExistingContract()
    {
        var sample = new PcSnapshot(null, null, "CPU", 0, 0, null, 0, 0, [], 0);
        var state = LegacyState.From(sample, "host", "os");
        Assert.Null(state.RamUsedGiB);
        Assert.Null(state.RamTotalGiB);
        Assert.Null(state.RamPercent);
        Assert.Null(state.RamAvailableGiB);
    }

    [Fact]
    public void StaleNetworkRatesAreNotReportedAsFreshOrAddedToNativeJson()
    {
        var sample = new PcSnapshot(10, null, "CPU", 1, 2, null, 1234, 4567, [], 10);
        var legacy = LegacyState.From(sample, "host", "os");
        Assert.Null(legacy.NetworkDownBytesPerSecond);
        Assert.Null(legacy.NetworkUpBytesPerSecond);
        Assert.DoesNotContain("networkRatesFresh", JsonSerializer.Serialize(sample, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
}
