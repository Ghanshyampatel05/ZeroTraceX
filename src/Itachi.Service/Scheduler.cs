using System.Text;
using System.Text.Json;
using Itachi.Core;
using Itachi.Core.Guardian;

namespace Itachi.Service;

/// <summary>
/// Lightweight persistent proactive scheduler / heartbeat for ZeroTraceX.
/// Saves recurring jobs under <data>/schedules.json and runs them through Assistant.Ask
/// so every action still respects Guardian permissions and SafetyLedger.
/// </summary>
public static class Scheduler
{
    public sealed class Job
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Prompt { get; set; } = "";
        public int IntervalMinutes { get; set; }
        public string? DailyTime { get; set; } // "HH:mm" local time when IntervalMinutes == 0
        public bool Speak { get; set; }
        public bool Enabled { get; set; } = true;
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset NextRunAt { get; set; }
        public DateTimeOffset? LastRunAt { get; set; }
    }

    static readonly object Gate = new();
    static Timer? _timer;
    static int _ticking;
    static string FilePath => Paths.In("schedules.json");

    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    static List<Job> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(FilePath)) return [];
            return JsonSerializer.Deserialize<List<Job>>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Info("scheduler load failed: " + ex.Message);
            return [];
        }
    }

    static void SaveUnsafe(List<Job> jobs)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(jobs, JsonOpts), Encoding.UTF8);
    }

    static DateTimeOffset NextDaily(TimeSpan tod, DateTimeOffset nowLocal)
    {
        var today = new DateTimeOffset(nowLocal.Date + tod, nowLocal.Offset);
        return today > nowLocal ? today : today.AddDays(1);
    }

    public static void Start(Kernel k)
    {
        lock (Gate)
        {
            if (_timer != null) return;
            _timer = new Timer(_ => _ = Tick(k), null, TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(30));
            Log.Info("scheduler started");
        }
    }

    public static void Stop()
    {
        lock (Gate)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    static async Task Tick(Kernel k)
    {
        if (Interlocked.Exchange(ref _ticking, 1) != 0) return;
        try
        {
            var due = new List<Job>();
            var now = DateTimeOffset.Now;
            lock (Gate)
            {
                var jobs = LoadUnsafe();
                var dirty = false;
                foreach (var j in jobs)
                {
                    if (!j.Enabled || j.NextRunAt > now) continue;
                    var missedDaily = j.IntervalMinutes <= 0 && (now - j.NextRunAt) > TimeSpan.FromMinutes(15);
                    var prevDue = j.NextRunAt;
                    j.NextRunAt = j.IntervalMinutes > 0
                        ? now.AddMinutes(j.IntervalMinutes)
                        : TimeSpan.TryParse(j.DailyTime, out var tod) ? NextDaily(tod, now) : now.AddDays(1);
                    dirty = true;
                    if (missedDaily)
                    {
                        Log.Info($"scheduler: skipped stale daily job '{j.Name}' (missed by {(int)(now - prevDue).TotalMinutes}m), rescheduled to {j.NextRunAt:dd MMM HH:mm}");
                        continue;
                    }
                    due.Add(j);
                }
                if (dirty) SaveUnsafe(jobs);
            }

            foreach (var job in due)
            {
                try
                {
                    Log.Info($"scheduler: running '{job.Name}' ({job.Id})");
                    await k.Assistant.Ask(job.Prompt, "schedule", job.Speak);
                    lock (Gate)
                    {
                        var jobs = LoadUnsafe();
                        var hit = jobs.FirstOrDefault(x => x.Id == job.Id);
                        if (hit != null) { hit.LastRunAt = DateTimeOffset.Now; SaveUnsafe(jobs); }
                    }
                }
                catch (Exception ex)
                {
                    Log.Info($"scheduler: job '{job.Name}' failed: {ex.Message}");
                }
            }
        }
        finally { Interlocked.Exchange(ref _ticking, 0); }
    }

    public static Outcome Add(string name, string prompt, int intervalMinutes, string? dailyTime, bool speak)
    {
        var cleanName = (name ?? "").Trim();
        var cleanPrompt = (prompt ?? "").Trim();
        if (cleanName.Length == 0 || cleanPrompt.Length == 0)
            return new(false, "Give both a name and a prompt for the schedule.");
        if (cleanPrompt.Length > 1000)
            return new(false, "Schedule prompt is too long (max 1000 characters).");

        var now = DateTimeOffset.Now;
        DateTimeOffset next;
        string? normalizedDaily = null;
        var interval = 0;

        if (!string.IsNullOrWhiteSpace(dailyTime))
        {
            if (!TimeSpan.TryParse(dailyTime.Trim(), out var tod) || tod < TimeSpan.Zero || tod >= TimeSpan.FromDays(1))
                return new(false, "Invalid daily_time. Use 24-hour HH:mm format, e.g. 08:30.");
            normalizedDaily = tod.ToString(@"hh\:mm");
            next = NextDaily(tod, now);
        }
        else
        {
            interval = Math.Clamp(intervalMinutes, 5, 10080);
            next = now.AddMinutes(interval);
        }

        var job = new Job
        {
            Id = Guid.NewGuid().ToString("n")[..8],
            Name = cleanName,
            Prompt = cleanPrompt,
            IntervalMinutes = interval,
            DailyTime = normalizedDaily,
            Speak = speak,
            Enabled = true,
            CreatedAt = now,
            NextRunAt = next
        };

        lock (Gate)
        {
            var jobs = LoadUnsafe();
            if (jobs.Count >= 25) return new(false, "Maximum of 25 scheduled tasks reached. Remove an old one first.");
            jobs.Add(job);
            SaveUnsafe(jobs);
        }

        var cadence = normalizedDaily != null ? $"daily at {normalizedDaily}" : $"every {interval} min";
        return new(true, $"Scheduled “{cleanName}” ({job.Id}) — {cadence}. Next run: {next:dd MMM HH:mm}.", true, new { job.Id, job.Name, cadence, next });
    }

    public static string List()
    {
        List<Job> jobs;
        lock (Gate) jobs = LoadUnsafe();
        if (jobs.Count == 0) return "No proactive schedules saved yet. Use schedule_add to create one.";
        var sb = new StringBuilder();
        sb.AppendLine($"Proactive schedules ({jobs.Count}):");
        foreach (var j in jobs)
        {
            var cadence = j.DailyTime != null ? $"daily at {j.DailyTime}" : $"every {j.IntervalMinutes} min";
            var last = j.LastRunAt is { } lr ? $"last: {lr:dd MMM HH:mm}" : "never run";
            sb.AppendLine($"- [{j.Id}] {j.Name} ({cadence}, next: {j.NextRunAt:dd MMM HH:mm}, {last}{(j.Enabled ? "" : ", paused")})");
        }
        return sb.ToString().TrimEnd();
    }

    public static Outcome Remove(string idOrName)
    {
        var q = (idOrName ?? "").Trim();
        if (q.Length == 0) return new(false, "Give the schedule ID or name to remove.");
        lock (Gate)
        {
            var jobs = LoadUnsafe();
            var idx = jobs.FindIndex(j => j.Id.Equals(q, StringComparison.OrdinalIgnoreCase) || j.Name.Equals(q, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return new(false, $"No schedule found matching “{q}”.");
            var removed = jobs[idx];
            jobs.RemoveAt(idx);
            SaveUnsafe(jobs);
            return new(true, $"Removed schedule “{removed.Name}” ({removed.Id}).", true, new { removed.Id, removed.Name });
        }
    }
}
