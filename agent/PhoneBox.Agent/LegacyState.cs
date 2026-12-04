namespace PhoneBox.Agent;

/// <summary>A deliberately limited read-only projection of the monitor, not the native agent state.</summary>
internal sealed record LegacyState(
    string Machine, string Os, double? CpuPercent, double? RamUsedGiB, double? RamTotalGiB,
    double? RamPercent, long? UptimeSeconds, DateTimeOffset? CapturedAt,
    string? CpuModel, double? CpuTemperatureC, double? RamAvailableGiB,
    IReadOnlyList<LegacyGpu>? Gpus, double? NetworkDownBytesPerSecond, double? NetworkUpBytesPerSecond,
    IReadOnlyList<LegacyDisk>? Disks)
{
    // Opt-in request field: older clients receive precisely the existing state contract.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public LegacyAi? Ai { get; init; }

    internal static LegacyState From(PcSnapshot? sample, string machine, string os)
    {
        var used = Nonnegative(sample?.RamUsedGb);
        var total = Positive(sample?.RamTotalGb);
        if (total is null || used > total) used = null;
        var cpuModel = sample?.CpuName;
        if (string.IsNullOrWhiteSpace(cpuModel) || cpuModel == "CPU") cpuModel = null;
        else cpuModel = Limit(cpuModel);

        // The source keeps old values after errors and starts at zero without a baseline. Never present either as a fresh reading.
        var cards = sample?.Gpus ?? (sample?.Gpu is { } gpu ? new[] { gpu } : null);
        return new LegacyState(machine, os, Range(sample?.Cpu, 0, 100), used, total,
            used is { } u && total is { } t ? Math.Round(u / t * 100, 1) : null,
            sample?.UptimeSec is >= 0 ? sample.UptimeSec : null, sample?.CapturedAt,
            cpuModel, Range(sample?.CpuTemp, -100, 250),
            used is { } ramUsed && total is { } ramTotal ? Math.Round(ramTotal - ramUsed, 1) : null,
            cards?.Take(8).Select(LegacyGpu.From).ToArray(), sample?.NetworkRatesFresh == true ? Nonnegative(sample.NetDownBps) : null,
            sample?.NetworkRatesFresh == true ? Nonnegative(sample.NetUpBps) : null,
            sample?.Disks.Take(26).Select(LegacyDisk.From).ToArray());
    }

    internal static double? Range(double? value, double min, double max) =>
        value is { } n && double.IsFinite(n) && n >= min && n <= max ? n : null;
    internal static double? Nonnegative(double? value) => Range(value, 0, double.MaxValue);
    internal static double? Positive(double? value) => value is > 0 ? Nonnegative(value) : null;
    internal static string? Limit(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, 128)];
}

internal sealed record LegacyGpu(string? Model, double? UtilizationPercent, double? TemperatureC,
    double? VramUsedGiB, double? VramTotalGiB, double? ClockMHz, double? PowerW)
{
    internal static LegacyGpu From(GpuInfo gpu)
    {
        var used = LegacyState.Nonnegative(gpu.VramUsed);
        var total = LegacyState.Positive(gpu.VramTotal);
        if (used > total) used = null;
        return new LegacyGpu(LegacyState.Limit(gpu.Name), LegacyState.Range(gpu.Util, 0, 100),
            LegacyState.Range(gpu.Temp, -100, 250), used, total,
            LegacyState.Nonnegative(gpu.Clock), LegacyState.Nonnegative(gpu.Power));
    }
}

// Names are omitted: Unix volume labels can contain user-chosen names or reveal personal information.
internal sealed record LegacyDisk(double? UsedGiB, double? TotalGiB, double? AvailableGiB)
{
    internal static LegacyDisk From(DiskInfo disk)
    {
        var used = LegacyState.Nonnegative(disk.UsedGb);
        var total = LegacyState.Positive(disk.TotalGb);
        if (used > total) used = null;
        return new LegacyDisk(used, total, used is { } u && total is { } t ? t - u : null);
    }
}
