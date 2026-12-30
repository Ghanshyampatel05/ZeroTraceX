using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Itachi.Core;
using Itachi.Core.Guardian;

namespace Itachi.Service;

/// <summary>
/// ZeroTraceX v2.8 — Upgrades all 6 partial (yellow) modules to full:
///   Module 5:  BackupManager      (data_backup, data_restore)
///   Module 6:  DocReader          (doc_read: txt/md/csv/json/code/docx/xlsx/pptx)
///   Module 7:  ProjectInspector   (project_inspect: stack + tree + manifest summary)
///   Module 11: HealthMonitor      (logs_tail, health_check)
///   Module 13: NotifyLog          (notify_history)
///   Module 14: PluginRegistry     (plugin_list, plugin_toggle)
/// Pure .NET 10 — zero external NuGet dependencies.
/// </summary>
public static class BackupManager
{
    static string BackupDir => Paths.In("backups");

    public static Outcome CreateBackup(string? label = null)
    {
        try
        {
            Directory.CreateDirectory(BackupDir);
            var tag = string.IsNullOrWhiteSpace(label) ? DateTime.Now.ToString("yyyyMMdd-HHmmss") : RegexSafe(label);
            var zipPath = Path.Combine(BackupDir, $"zerotracex-backup-{tag}.zip");
            if (File.Exists(zipPath)) File.Delete(zipPath);

            var included = new List<string>();
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (var name in new[] { "schedules.json", "tutor.json", "notifications.json", "plugins.json" })
                {
                    var p = Paths.In(name);
                    if (File.Exists(p)) { zip.CreateEntryFromFile(p, name); included.Add(name); }
                }
                var skillsDir = Paths.In("skills");
                if (Directory.Exists(skillsDir))
                {
                    foreach (var f in Directory.EnumerateFiles(skillsDir, "*.md"))
                    {
                        var rel = "skills/" + Path.GetFileName(f);
                        zip.CreateEntryFromFile(f, rel);
                        included.Add(rel);
                    }
                }
                foreach (var dbName in Directory.EnumerateFiles(Paths.Data, "*.db"))
                {
                    // Copy DB safely without holding locks on the live SQLite file.
                    var tmp = Path.Combine(Path.GetTempPath(), $"ztx-bak-{Guid.NewGuid():n}.db");
                    try
                    {
                        File.Copy(dbName, tmp, overwrite: true);
                        var fn = Path.GetFileName(dbName);
                        zip.CreateEntryFromFile(tmp, fn);
                        included.Add(fn);
                    }
                    finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { } }
                }
            }
            var kb = new FileInfo(zipPath).Length / 1024.0;
            NotifyLog.Record("backup", $"Created backup {Path.GetFileName(zipPath)} ({kb:0.0} KB)");
            return new(true, $"Backup created: {zipPath} ({included.Count} items, {kb:0.0} KB).", true, new { zipPath, count = included.Count, included });
        }
        catch (Exception ex) { return new(false, $"Backup failed: {ex.Message}"); }
    }

    public static string ListBackups()
    {
        if (!Directory.Exists(BackupDir)) return "No backups created yet. Use data_backup to save a snapshot.";
        var files = Directory.EnumerateFiles(BackupDir, "*.zip").OrderByDescending(File.GetLastWriteTimeUtc).Take(15).ToList();
        if (files.Count == 0) return "No backups created yet.";
        var sb = new StringBuilder();
        sb.AppendLine($"Backups ({files.Count}) in {BackupDir}:");
        foreach (var f in files)
        {
            var fi = new FileInfo(f);
            sb.AppendLine($"- {fi.Name} ({fi.Length / 1024.0:0.0} KB, {fi.LastWriteTime:dd MMM yyyy HH:mm})");
        }
        return sb.ToString().TrimEnd();
    }

    public static Outcome RestoreBackup(string fileNameOrPath)
    {
        try
        {
            var path = File.Exists(fileNameOrPath) ? fileNameOrPath : Path.Combine(BackupDir, Path.GetFileName(fileNameOrPath));
            if (!File.Exists(path)) return new(false, $"Backup not found: {fileNameOrPath}");
            var restored = new List<string>();
            using var zip = ZipFile.OpenRead(path);
            foreach (var entry in zip.Entries)
            {
                if (entry.Name.Length == 0 || entry.FullName.Contains("..")) continue;
                if (entry.FullName.StartsWith("skills/", StringComparison.OrdinalIgnoreCase) && entry.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                {
                    var dest = Paths.In("skills", entry.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    entry.ExtractToFile(dest, overwrite: true);
                    restored.Add("skills/" + entry.Name);
                }
                else if (entry.FullName is "schedules.json" or "tutor.json" or "notifications.json" or "plugins.json")
                {
                    var dest = Paths.In(entry.FullName);
                    entry.ExtractToFile(dest, overwrite: true);
                    restored.Add(entry.FullName);
                }
            }
            NotifyLog.Record("backup", $"Restored {restored.Count} config/skill items from {Path.GetFileName(path)}");
            return new(true, $"Restored {restored.Count} items from {Path.GetFileName(path)} (database files in backup are preserved for manual swap while app is closed).", true, new { restored });
        }
        catch (Exception ex) { return new(false, $"Restore failed: {ex.Message}"); }
    }

    static string RegexSafe(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s.Trim().ToLowerInvariant())
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_') sb.Append(ch);
            else if (ch == ' ') sb.Append('_');
        return sb.Length > 0 ? (sb.Length > 32 ? sb.ToString()[..32] : sb.ToString()) : DateTime.Now.ToString("yyyyMMdd-HHmmss");
    }
}

public static class DocReader
{
    const int MaxChars = 10000;

    static string Trim(string s) => s.Length <= MaxChars ? s : s[..MaxChars] + $"\n… [truncated, {s.Length - MaxChars} more chars]";

    public static string Read(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "NOT DONE. Provide a file path.";
        var full = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        if (!File.Exists(full)) return $"NOT FOUND. File does not exist: {full}";

        var ext = Path.GetExtension(full).ToLowerInvariant();
        try
        {
            return ext switch
            {
                ".docx" => $"[DOCX: {Path.GetFileName(full)}]\n" + Trim(ReadDocx(full)),
                ".xlsx" => $"[XLSX: {Path.GetFileName(full)}]\n" + Trim(ReadXlsx(full)),
                ".pptx" => $"[PPTX: {Path.GetFileName(full)}]\n" + Trim(ReadPptx(full)),
                ".txt" or ".md" or ".csv" or ".json" or ".xml" or ".yml" or ".yaml" or ".py" or ".cs" or ".js" or ".ts" or ".html" or ".css" or ".sql" or ".ps1" or ".sh" or ".log"
                    => $"[{ext.TrimStart('.').ToUpperInvariant()}: {Path.GetFileName(full)}]\n" + Trim(File.ReadAllText(full, Encoding.UTF8)),
                _ => $"Unsupported format “{ext}”. Supported: txt, md, csv, json, code files, docx, xlsx, pptx."
            };
        }
        catch (Exception ex) { return $"Could not read “{Path.GetFileName(full)}”: {ex.Message}"; }
    }

    static string ReadDocx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.GetEntry("word/document.xml") ?? throw new InvalidDataException("Missing word/document.xml");
        using var s = entry.Open();
        var doc = XDocument.Load(s);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var paras = doc.Descendants(w + "p")
            .Select(p => string.Concat(p.Descendants(w + "t").Select(t => t.Value)).Trim())
            .Where(t => t.Length > 0);
        return string.Join("\n", paras);
    }

    static string ReadPptx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        XNamespace a = "http://schemas.openxmlformats.org/drawingml/2006/main";
        var slides = zip.Entries
            .Where(e => e.FullName.StartsWith("ppt/slides/slide", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName)
            .ToList();
        var sb = new StringBuilder();
        foreach (var sl in slides)
        {
            using var s = sl.Open();
            var doc = XDocument.Load(s);
            var texts = doc.Descendants(a + "t").Select(t => t.Value.Trim()).Where(t => t.Length > 0);
            sb.AppendLine($"--- {Path.GetFileNameWithoutExtension(sl.Name)} ---");
            sb.AppendLine(string.Join(" ", texts));
        }
        return sb.ToString().TrimEnd();
    }

    static string ReadXlsx(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        XNamespace m = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var shared = new List<string>();
        if (zip.GetEntry("xl/sharedStrings.xml") is { } sst)
        {
            using var ss = sst.Open();
            var sdoc = XDocument.Load(ss);
            shared.AddRange(sdoc.Descendants(m + "si").Select(si => string.Concat(si.Descendants(m + "t").Select(t => t.Value))));
        }
        var sheet = zip.Entries
            .Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) && e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(e => e.FullName)
            .FirstOrDefault() ?? throw new InvalidDataException("No worksheet found.");
        using var ws = sheet.Open();
        var wdoc = XDocument.Load(ws);
        var sb = new StringBuilder();
        foreach (var row in wdoc.Descendants(m + "row").Take(60))
        {
            var cells = new List<string>();
            foreach (var c in row.Elements(m + "c"))
            {
                var type = c.Attribute("t")?.Value;
                var val = c.Element(m + "v")?.Value ?? "";
                if (type == "s" && int.TryParse(val, out var idx) && idx >= 0 && idx < shared.Count) val = shared[idx];
                cells.Add(val);
            }
            if (cells.Any(x => x.Length > 0)) sb.AppendLine(string.Join(" | ", cells));
        }
        return sb.ToString().TrimEnd();
    }
}

public static class ProjectInspector
{
    static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase) { ".git", "node_modules", "bin", "obj", ".venv", "venv", "__pycache__", "dist", ".vs" };

    public static string Inspect(string? folderPath)
    {
        var dir = string.IsNullOrWhiteSpace(folderPath)
            ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            : Environment.ExpandEnvironmentVariables(folderPath.Trim().Trim('"'));
        if (!Directory.Exists(dir)) return $"NOT FOUND. Directory does not exist: {dir}";

        var stacks = new List<string>();
        if (File.Exists(Path.Combine(dir, "requirements.txt")) || File.Exists(Path.Combine(dir, "pyproject.toml"))) stacks.Add("Python");
        if (Directory.EnumerateFiles(dir, "*.csproj", SearchOption.TopDirectoryOnly).Any() || Directory.EnumerateFiles(dir, "*.sln", SearchOption.TopDirectoryOnly).Any()) stacks.Add(".NET / C#");
        if (File.Exists(Path.Combine(dir, "package.json"))) stacks.Add("Node.js / JavaScript");
        if (File.Exists(Path.Combine(dir, "index.html"))) stacks.Add("Web HTML/CSS/JS");
        if (Directory.Exists(Path.Combine(dir, ".git"))) stacks.Add("Git Repo");
        if (Directory.Exists(Path.Combine(dir, ".venv")) || Directory.Exists(Path.Combine(dir, "venv"))) stacks.Add("Python venv present");

        var lines = new List<string>();
        Walk(dir, 0, 2, lines, 80);

        var sb = new StringBuilder();
        sb.AppendLine($"Project: {dir}");
        sb.AppendLine("Detected stack: " + (stacks.Count > 0 ? string.Join(", ", stacks) : "General folder"));
        sb.AppendLine("Structure:");
        foreach (var l in lines) sb.AppendLine(l);
        return sb.ToString().TrimEnd();
    }

    static void Walk(string dir, int depth, int maxDepth, List<string> outLines, int maxLines)
    {
        if (depth > maxDepth || outLines.Count >= maxLines) return;
        var indent = new string(' ', depth * 2);
        try
        {
            foreach (var d in Directory.EnumerateDirectories(dir).OrderBy(Path.GetFileName))
            {
                if (outLines.Count >= maxLines) return;
                var name = Path.GetFileName(d);
                if (Skip.Contains(name)) continue;
                outLines.Add($"{indent}{name}/");
                Walk(d, depth + 1, maxDepth, outLines, maxLines);
            }
            foreach (var f in Directory.EnumerateFiles(dir).OrderBy(Path.GetFileName))
            {
                if (outLines.Count >= maxLines) return;
                outLines.Add($"{indent}{Path.GetFileName(f)}");
            }
        }
        catch (UnauthorizedAccessException) { }
    }
}

public static class HealthMonitor
{
    public static string TailLogs(int lines = 30)
    {
        var take = Math.Clamp(lines, 5, 120);
        var path = Paths.In("logs", "core.log");
        if (!File.Exists(path)) return "No core.log found yet.";
        try
        {
            var all = File.ReadLines(path, Encoding.UTF8).TakeLast(take).ToList();
            return all.Count == 0 ? "core.log is empty." : $"Last {all.Count} lines of core.log:\n" + string.Join("\n", all);
        }
        catch (IOException ex) { return $"Could not read core.log: {ex.Message}"; }
    }

    public static string Report(Kernel k)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== ZeroTraceX Health Report ===");
        sb.AppendLine($"OS: {Environment.OSVersion}");
        sb.AppendLine($".NET: {Environment.Version}");
        sb.AppendLine($"Uptime: {(k.Clock.Now - k.Started):hh\\:mm\\:ss}");
        try
        {
            var root = Path.GetPathRoot(Paths.Data) ?? "C:\\";
            var di = new DriveInfo(root);
            sb.AppendLine($"Disk ({root}): {di.AvailableFreeSpace / 1e9:0.0} GB free / {di.TotalSize / 1e9:0.0} GB total");
        }
        catch (IOException) { }
        sb.AppendLine($"Primary AI: {k.Cloud.Chosen.Name} | Failover: {(k.Settings.Get("cloud.failover", "true") != "false" ? "ON" : "OFF")} ({k.Settings.Get("cloud.fallback", "gemini,groq,openrouter,custom")})");
        sb.AppendLine($"Cloud available: {k.Cloud.Available} | Gemini key: {(k.Secrets.Has("gemini") ? "saved" : "missing")} | Groq key: {(k.Secrets.Has("ai.groq") ? "saved" : "missing")} | OpenRouter key: {(k.Secrets.Has("ai.openrouter") ? "saved" : "missing")}");
        sb.AppendLine($"Backups folder: {(Directory.Exists(Paths.In("backups")) ? Directory.EnumerateFiles(Paths.In("backups"), "*.zip").Count() : 0)} zip(s)");
        sb.AppendLine($"Notifications logged: {NotifyLog.Count()}");
        sb.AppendLine(SafetyLedger.StatusSummary());
        return sb.ToString().TrimEnd();
    }
}

public static class NotifyLog
{
    public sealed record Item(DateTimeOffset At, string Kind, string Message);
    static readonly object Gate = new();
    static string FilePath => Paths.In("notifications.json");
    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    static List<Item> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(FilePath)) return [];
            return JsonSerializer.Deserialize<List<Item>>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException) { return []; }
    }

    public static void Record(string kind, string message)
    {
        lock (Gate)
        {
            try
            {
                var list = LoadUnsafe();
                list.Add(new(DateTimeOffset.Now, kind, message));
                if (list.Count > 50) list = list.Skip(list.Count - 50).ToList();
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(list, JsonOpts), Encoding.UTF8);
            }
            catch (IOException) { }
        }
    }

    public static int Count() { lock (Gate) return LoadUnsafe().Count; }

    public static string History(int limit = 20)
    {
        lock (Gate)
        {
            var list = LoadUnsafe();
            if (list.Count == 0) return "No notifications logged yet.";
            var items = list.TakeLast(Math.Clamp(limit, 1, 50)).Reverse();
            return "Recent notifications:\n" + string.Join("\n", items.Select(i => $"- [{i.At:dd MMM HH:mm}] ({i.Kind}) {i.Message}"));
        }
    }
}

public static class PluginRegistry
{
    public sealed class PluginEntry
    {
        public string Id { get; set; } = "";
        public string Description { get; set; } = "";
        public string Permissions { get; set; } = "";
        public bool Enabled { get; set; } = true;
    }

    static readonly object Gate = new();
    static string FilePath => Paths.In("plugins.json");
    static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    static List<PluginEntry> Defaults() =>
    [
        new() { Id = "browser_cdp", Description = "Chrome/Edge localhost CDP controller", Permissions = "browser.act (host-scoped)", Enabled = true },
        new() { Id = "shell_run", Description = "Controlled PowerShell command runner", Permissions = "shell.run (requires approval)", Enabled = true },
        new() { Id = "vision_click", Description = "Vision LLM screenshot fallback clicker", Permissions = "vision.click (requires approval)", Enabled = true },
        new() { Id = "skill_library", Description = "Reusable local Markdown playbooks", Permissions = "memory.write (local skills/)", Enabled = true },
        new() { Id = "scheduler", Description = "Proactive recurring heartbeat jobs", Permissions = "task.write (local schedules.json)", Enabled = true },
        new() { Id = "tutor", Description = "Step-by-step interactive learning coach", Permissions = "task.write (local tutor.json)", Enabled = true },
        new() { Id = "doc_intel", Description = "Local document reader (docx/xlsx/pptx/code)", Permissions = "files.read (read-only)", Enabled = true },
        new() { Id = "backups", Description = "Local ZIP backup & restore manager", Permissions = "files.write (local backups/)", Enabled = true },
    ];

    static List<PluginEntry> LoadUnsafe()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                var d = Defaults();
                SaveUnsafe(d);
                return d;
            }
            var loaded = JsonSerializer.Deserialize<List<PluginEntry>>(File.ReadAllText(FilePath, Encoding.UTF8));
            return loaded is { Count: > 0 } ? loaded : Defaults();
        }
        catch (Exception ex) when (ex is IOException or JsonException) { return Defaults(); }
    }

    static void SaveUnsafe(List<PluginEntry> list)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(list, JsonOpts), Encoding.UTF8);
    }

    public static bool IsEnabled(string id)
    {
        lock (Gate) return LoadUnsafe().FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Enabled ?? true;
    }

    public static string List()
    {
        lock (Gate)
        {
            var list = LoadUnsafe();
            var sb = new StringBuilder();
            sb.AppendLine($"ZeroTraceX Plugins ({list.Count}):");
            foreach (var p in list)
                sb.AppendLine($"- [{(p.Enabled ? "ON" : "OFF")}] {p.Id}: {p.Description} | permissions: {p.Permissions}");
            return sb.ToString().TrimEnd();
        }
    }

    public static Outcome Toggle(string id, bool enabled)
    {
        lock (Gate)
        {
            var list = LoadUnsafe();
            var hit = list.FirstOrDefault(p => p.Id.Equals(id.Trim(), StringComparison.OrdinalIgnoreCase));
            if (hit == null) return new(false, $"Plugin “{id}” not found. Call plugin_list first.");
            hit.Enabled = enabled;
            SaveUnsafe(list);
            NotifyLog.Record("plugin", $"Plugin '{hit.Id}' turned {(enabled ? "ON" : "OFF")}");
            return new(true, $"Plugin “{hit.Id}” is now {(enabled ? "ON" : "OFF")}.", true, new { hit.Id, hit.Enabled });
        }
    }
}
