using System.Collections.Concurrent;

namespace Itachi.Core.Guardian;

/// <summary>
/// Runtime safety controls inspired by NVIDIA NOCA's architecture:
/// 1) Observation Versioning — binds actions to the exact screen/window version seen.
/// 2) Reconciliation Ledger — records actions BEFORE dispatch and blocks blind replay after interruption/timeout.
/// 3) Evidence-Gated Completion — tracks verified evidence before an agent may claim a task succeeded.
/// </summary>
public static class SafetyLedger
{
    public sealed record Observation(string Id, long Version, nint Window, string Title, string Fingerprint, DateTimeOffset At);

    public enum ActionState { Pending, Verified, Unverified, Failed, NeedsReconciliation }

    public sealed record ActionEntry(
        string CallId,
        string Capability,
        string Summary,
        long ObsVersion,
        ActionState State,
        string Detail,
        DateTimeOffset StartedAt,
        DateTimeOffset? FinishedAt = null);

    public sealed record EvidenceItem(string CallId, string Tool, string Summary, bool Verified, DateTimeOffset At);

    static long _obsVersion;
    static Observation? _latestObs;
    static readonly Lock _obsGate = new();
    static readonly ConcurrentDictionary<string, ActionEntry> _actions = new();
    static readonly ConcurrentQueue<EvidenceItem> _evidence = new();
    const int MaxHistory = 100;

    // --------------------------------------------------------- 1) Observation Versioning

    public static Observation RecordObservation(nint window, string title, string fingerprint = "")
    {
        lock (_obsGate)
        {
            var ver = Interlocked.Increment(ref _obsVersion);
            var obs = new Observation($"obs-{ver}", ver, window, title ?? "", fingerprint ?? "", DateTimeOffset.UtcNow);
            _latestObs = obs;
            return obs;
        }
    }

    public static Observation? LatestObservation
    {
        get { lock (_obsGate) return _latestObs; }
    }

    /// <summary>Returns null when the current window/title/fingerprint still matches the recorded observation.</summary>
    public static string? ValidateObservation(long? expectedVersion, nint currentWindow, string currentTitle, string? currentFingerprint = null)
    {
        var obs = LatestObservation;
        if (obs == null || expectedVersion == null) return null;
        if (obs.Version != expectedVersion.Value)
            return $"Stale observation (expected v{expectedVersion.Value}, latest is v{obs.Version}). Re-read the screen before acting.";
        if (obs.Window != 0 && currentWindow != 0 && obs.Window != currentWindow)
            return "Active window changed since the last observation. Re-read the screen before acting.";
        if (!string.IsNullOrEmpty(obs.Title) && !string.IsNullOrEmpty(currentTitle) && !string.Equals(obs.Title, currentTitle, StringComparison.Ordinal))
            return "Window title changed since the last observation. Re-read the screen before acting.";
        if (!string.IsNullOrEmpty(obs.Fingerprint) && !string.IsNullOrEmpty(currentFingerprint) && !string.Equals(obs.Fingerprint, currentFingerprint, StringComparison.Ordinal))
            return "Screen content changed since the last observation. Re-read the screen before acting.";
        return null;
    }

    // --------------------------------------------------------- 2) Reconciliation Ledger (No Blind Replay)

    public static string BeginAction(string capability, string summary)
    {
        var id = $"act-{Guid.NewGuid().ToString("n")[..10]}";
        var entry = new ActionEntry(
            id,
            capability,
            summary,
            LatestObservation?.Version ?? 0,
            ActionState.Pending,
            "Dispatched",
            DateTimeOffset.UtcNow);
        _actions[id] = entry;
        TrimActions();
        return id;
    }

    /// <summary>Blocks blindly repeating an identical consequential action that timed out or needs reconciliation.</summary>
    public static ActionEntry? FindUnreconciled(string capability, string summary, TimeSpan? window = null)
    {
        var since = DateTimeOffset.UtcNow - (window ?? TimeSpan.FromMinutes(3));
        return _actions.Values
            .Where(a => a.State == ActionState.NeedsReconciliation
                        && a.StartedAt >= since
                        && string.Equals(a.Capability, capability, StringComparison.Ordinal)
                        && string.Equals(a.Summary, summary, StringComparison.Ordinal))
            .OrderByDescending(a => a.StartedAt)
            .FirstOrDefault();
    }

    public static void ResolveAction(string callId, ActionState state, string detail)
    {
        if (!_actions.TryGetValue(callId, out var cur)) return;
        _actions[callId] = cur with { State = state, Detail = detail ?? "", FinishedAt = DateTimeOffset.UtcNow };
    }

    public static void MarkReconciled(string callId, string note = "Reconciled after fresh observation.")
    {
        if (!_actions.TryGetValue(callId, out var cur)) return;
        _actions[callId] = cur with { State = ActionState.Verified, Detail = note, FinishedAt = DateTimeOffset.UtcNow };
    }

    static void TrimActions()
    {
        if (_actions.Count <= MaxHistory) return;
        var drop = _actions.Values.OrderBy(a => a.StartedAt).Take(_actions.Count - MaxHistory).Select(a => a.CallId).ToList();
        foreach (var k in drop) _actions.TryRemove(k, out _);
    }

    // --------------------------------------------------------- 3) Evidence-Gated Completion

    public static void RecordEvidence(string callId, string tool, string summary, bool verified)
    {
        _evidence.Enqueue(new EvidenceItem(callId, tool, summary, verified, DateTimeOffset.UtcNow));
        while (_evidence.Count > MaxHistory) _evidence.TryDequeue(out _);
    }

    public static (bool Ready, string Report) EvaluateCompletion()
    {
        var pending = _actions.Values.Where(a => a.State == ActionState.NeedsReconciliation).ToList();
        var recent = _evidence.ToArray().TakeLast(10).ToList();
        var verifiedCount = recent.Count(e => e.Verified);
        if (pending.Count > 0)
            return (false, $"NEEDS RECONCILIATION: {pending.Count} interrupted action(s) must be checked on screen before retrying or claiming completion.");
        if (verifiedCount == 0)
            return (false, "NO VERIFIED EVIDENCE recorded yet. Confirm the result on screen or via read tool before declaring done.");
        return (true, $"OK: {verifiedCount} verified evidence item(s) recorded, 0 unreconciled actions.");
    }

    public static string StatusSummary()
    {
        var obs = LatestObservation;
        var pending = _actions.Values.Where(a => a.State == ActionState.NeedsReconciliation).OrderByDescending(a => a.StartedAt).Take(5).ToList();
        var recent = _actions.Values.OrderByDescending(a => a.StartedAt).Take(6).ToList();
        var (ready, gate) = EvaluateCompletion();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(obs != null
            ? $"OBSERVATION: {obs.Id} (window={obs.Window}, title=“{obs.Title}”)"
            : "OBSERVATION: none recorded yet");
        sb.AppendLine($"COMPLETION GATE: {(ready ? "PASS" : "BLOCKED")} — {gate}");
        if (pending.Count > 0)
        {
            sb.AppendLine("UNRECONCILED ACTIONS (do not replay blindly):");
            foreach (var p in pending) sb.AppendLine($"- {p.CallId} [{p.Capability}] {p.Summary} (v{p.ObsVersion})");
        }
        if (recent.Count > 0)
        {
            sb.AppendLine("RECENT LEDGER:");
            foreach (var r in recent) sb.AppendLine($"- {r.CallId} {r.State}: {r.Summary} ({r.Detail})");
        }
        return sb.ToString().TrimEnd();
    }
}
