using Itachi.Core.Mind;

namespace Itachi.Core.Cortex;

/// <summary>How a user request should enter the assistant execution pipeline.</summary>
public enum RequestPath { Direct, Sequence, Deep, Workflow }

/// <summary>
/// A bounded, deterministic preflight for a user request. It never executes tools and never grants permissions.
/// Direct commands retain priority; sequences are accepted only when every step is understood and the count is bounded.
/// Anything ambiguous is sent to the assistant's existing deep-reasoning path.
/// </summary>
public sealed record RequestAnalysis(
    RequestPath Path,
    string Language,
    Intent? Intent = null,
    IReadOnlyList<string>? Steps = null,
    string? Reason = null)
{
    public const int MaximumSteps = 10;

    public static RequestAnalysis Analyze(string text, bool workflowMatched = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var language = Router.Language(text);

        if (workflowMatched)
            return new(RequestPath.Workflow, language, Reason: "Matched a saved workflow.");

        // A sentence asking for two things must be split before single-command matching,
        // otherwise a regex that matches one half silently drops the other half.
        var parts = Router.Several(text);
        if (parts is { Length: >= 2 and <= MaximumSteps })
        {
            var recognised = parts.Select(Router.Read).ToArray();
            if (recognised.All(x => x is not null))
                return new(RequestPath.Sequence, language, Steps: parts, Reason: "Every step was recognised; execute in order.");
            return new(RequestPath.Deep, language, Reason: "At least one sequence step is ambiguous.");
        }

        if (parts is { Length: > MaximumSteps })
            return new(RequestPath.Deep, language, Reason: $"Sequence exceeds the {MaximumSteps}-step safety bound.");

        var direct = Router.Read(text);
        if (direct is not null)
            return new(RequestPath.Direct, direct.Lang, direct, Reason: "A single command was recognised.");

        return new(RequestPath.Deep, language, Reason: "No complete deterministic command match.");
    }
}
