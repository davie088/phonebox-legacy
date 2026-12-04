namespace PhoneBox.Agent;

/// <summary>
/// Read-only counts from the existing session monitor. Its rows can represent recent or inferred sessions,
/// not necessarily running processes. No session identifiers, names, content or quota data cross this boundary.
/// </summary>
internal sealed record LegacyAi(string Source, string Semantics, string Coverage, IReadOnlyList<LegacyAiProvider> Providers)
{
    internal static LegacyAi From(IEnumerable<AgentSession> sessions)
    {
        var codex = new Counts();
        var claude = new Counts();
        foreach (var session in sessions)
        {
            var counts = session.Tool switch { "codex" => codex, "claude" => claude, _ => null };
            if (counts is null) continue;
            counts.Recent++;
            switch (session.Status)
            {
                case "busy": counts.Busy++; break;
                case "waiting": counts.Waiting++; break;
                case "idle": counts.Idle++; break;
                default: counts.Other++; break;
            }
        }
        return new LegacyAi("session-monitor", "recent-observed", "unverified", [codex.For("codex"), claude.For("claude")]);
    }

    private sealed class Counts
    {
        internal int Recent, Busy, Waiting, Idle, Other;
        internal LegacyAiProvider For(string id) => new(id, Recent, Busy, Waiting, Idle, Other);
    }
}

internal sealed record LegacyAiProvider(string Id, int RecentSessions, int ReportedBusy, int ReportedWaiting,
    int ReportedIdle, int Other);
