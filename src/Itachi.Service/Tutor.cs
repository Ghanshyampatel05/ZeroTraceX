using System.Text;
using System.Text.Json;
using Itachi.Core;
using Itachi.Core.Guardian;

namespace Itachi.Service;

/// <summary>
/// Step-by-step interactive tutor / coach session manager for ZeroTraceX.
/// Persists the active learning plan under <data>/tutor.json so the user can pause and continue anytime.
/// </summary>
public static class Tutor
{
    public sealed class Session
    {
        public string Topic { get; set; } = "";
        public string Level { get; set; } = "beginner";
        public List<string> Steps { get; set; } = [];
        public int CurrentIndex { get; set; }
        public DateTimeOffset StartedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
    }

    static readonly object Gate = new();
    static string FilePath => Paths.In("tutor.json");
    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    static Session? LoadUnsafe()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            return JsonSerializer.Deserialize<Session>(File.ReadAllText(FilePath, Encoding.UTF8));
        }
        catch (Exception ex) when (ex is IOException or JsonException) { return null; }
    }

    static void SaveUnsafe(Session? s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        if (s == null) { if (File.Exists(FilePath)) File.Delete(FilePath); return; }
        File.WriteAllText(FilePath, JsonSerializer.Serialize(s, JsonOpts), Encoding.UTF8);
    }

    public static Outcome Start(string topic, string level, IEnumerable<string> steps)
    {
        var cleanTopic = (topic ?? "").Trim();
        var list = steps.Select(x => (x ?? "").Trim()).Where(x => x.Length > 0).Take(12).ToList();
        if (cleanTopic.Length == 0 || list.Count == 0)
            return new(false, "Give a topic and at least 1 lesson step.");

        var now = DateTimeOffset.Now;
        var s = new Session
        {
            Topic = cleanTopic,
            Level = string.IsNullOrWhiteSpace(level) ? "beginner" : level.Trim().ToLowerInvariant(),
            Steps = list,
            CurrentIndex = 0,
            StartedAt = now,
            UpdatedAt = now
        };
        lock (Gate) SaveUnsafe(s);
        return new(true, $"Started learning plan “{cleanTopic}” ({s.Level}, {list.Count} steps). Step 1/{list.Count}: {list[0]}", true, new { s.Topic, s.Level, total = list.Count, step = 1 });
    }

    public static Outcome Next(string? note = null)
    {
        lock (Gate)
        {
            var s = LoadUnsafe();
            if (s == null || s.Steps.Count == 0)
                return new(false, "No active learning session. Call tutor_start first.");

            if (s.CurrentIndex + 1 >= s.Steps.Count)
            {
                var topic = s.Topic;
                var total = s.Steps.Count;
                var summary = string.Join("\n", s.Steps.Select((x, i) => $"{i + 1}. {x}"));
                SaveUnsafe(null);
                return new(true, $"Completed “{topic}” ({total}/{total} steps)! You can save this roadmap as a skill with skill_save.\n{summary}", true, new { completed = true, topic, total });
            }

            s.CurrentIndex++;
            s.UpdatedAt = DateTimeOffset.Now;
            SaveUnsafe(s);
            return new(true, $"“{s.Topic}” — Step {s.CurrentIndex + 1}/{s.Steps.Count}: {s.Steps[s.CurrentIndex]}{(string.IsNullOrWhiteSpace(note) ? "" : $"\nProgress note: {note}")}", true, new { s.Topic, step = s.CurrentIndex + 1, total = s.Steps.Count });
        }
    }

    public static string Status()
    {
        lock (Gate)
        {
            var s = LoadUnsafe();
            if (s == null || s.Steps.Count == 0)
                return "No active learning session. Ask ZeroTraceX to teach you any topic step by step.";
            var sb = new StringBuilder();
            sb.AppendLine($"Active tutor session: {s.Topic} ({s.Level}) — Step {s.CurrentIndex + 1}/{s.Steps.Count}");
            for (int i = 0; i < s.Steps.Count; i++)
            {
                var mark = i < s.CurrentIndex ? "[done]" : i == s.CurrentIndex ? "[now]" : "[next]";
                sb.AppendLine($"  {mark} {i + 1}. {s.Steps[i]}");
            }
            return sb.ToString().TrimEnd();
        }
    }

    public static Outcome Stop()
    {
        lock (Gate)
        {
            var s = LoadUnsafe();
            if (s == null) return new(true, "No active learning session to stop.", false);
            var topic = s.Topic;
            SaveUnsafe(null);
            return new(true, $"Stopped learning session “{topic}”.", true, new { stopped = topic });
        }
    }
}
