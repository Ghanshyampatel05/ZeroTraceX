using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Itachi.Core.Guardian;

namespace Itachi.Service;

/// <summary>
/// Controlled PowerShell runner (NOCA-inspired terminal controller).
/// Always called through Guardian's "shell.run" capability (Confirm: true), with a hard blocklist,
/// strict timeout, process-tree cleanup, and bounded output.
/// </summary>
public static partial class ShellTool
{
    const int MaxChars = 6000;

    // System locations in literal, environment-variable and CMD-expanded form, so $env:windir or %windir% cannot slip past.
    const string Sys = @"(?:c:\\|c:/|windows|system32|program files|\$env:(?:windir|systemroot|programfiles)|%(?:windir|systemroot|programfiles)%)";

    // Lookaheads keep the destructive flag and the system path in either order: "rd /s /q C:\" is as blocked as "del C:\ /s".
    [GeneratedRegex(@"(?is)(?:\bformat-volume\b|\bformat\s+[a-z]:|\bdiskpart\b|\bbcdedit\b|\bcipher\s+/w|\breg\s+delete\s+hklm|\bvssadmin\s+delete|\bwevtutil\s+cl|\btakeown\b|\bicacls\b.*/grant|\bclear-recyclebin\b|\b(?:del|erase|rd|rmdir|ri|rm)\b(?=.{0,120}" + Sys + @")(?=.{0,120}(?:/s\b|-(?:recurse|r|force|fo)\b))|\bremove-item\b(?=.{0,120}" + Sys + @")(?=.{0,120}-(?:recurse|r)\b)|\b(?:get-childitem|gci|dir|ls)\b.{0,120}" + Sys + @".*-(?:recurse|r)\b.{0,80}\|\s*(?:remove-item|ri|rm|del|erase|rd|rmdir)\b|\b(?:iex|invoke-expression)\b.{0,80}(?:iwr|irm|invoke-webrequest|invoke-restmethod|downloadstring|curl|wget)|\b(?:iwr|irm|invoke-webrequest|invoke-restmethod|downloadstring|curl|wget)\b.{0,120}\|\s*(?:iex|invoke-expression)\b|\bnet\s+user\b|\bstop-computer\b|\brestart-computer\b)")]
    private static partial Regex Dangerous();

    // Strictly single, non-chained, read-only/diagnostic CMD or PowerShell commands that can run without an approval popup.
    // "date" and "time" are absent on purpose: in CMD they set the system clock when given an argument.
    [GeneratedRegex(@"(?i)^(?:dir|ls|pwd|whoami|hostname|ver|echo|ipconfig|systeminfo|tasklist|tree|where|which|git\s+(?:status|log|diff|branch|remote\s+-v)|python3?\s+--version|dotnet\s+--(?:version|info|list-sdks)|node\s+-v|npm\s+-v|get-(?:date|location|childitem|process|service|disk|volume|netipaddress|computerinfo|itemproperty|content))\b")]
    private static partial Regex SafePrefix();

    // The only clock forms allowed without approval are CMD's display-only switches, matched whole so no argument can follow.
    [GeneratedRegex(@"(?i)^(?:date|time)\s+/t$")]
    private static partial Regex SafeClockDisplay();

    public static bool IsSafeEverydayCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command) || BlockedReason(command) != null) return false;
        var t = command.Trim();
        if (t.IndexOfAny([';', '|', '&', '>', '<' , '`', '\r', '\n']) >= 0) return false;
        if (t.Contains("$(")) return false;
        return SafePrefix().IsMatch(t) || SafeClockDisplay().IsMatch(t);
    }

    public static string? BlockedReason(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return "Command is empty.";
        if (command.Length > 2000) return "Command is too long (max 2000 characters).";
        if (Dangerous().IsMatch(command)) return "That command matches a blocked destructive or remote-code pattern, so I refused to run it.";
        return null;
    }

    static string PickShell()
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var pwsh = Path.Combine(dir.Trim(), "pwsh.exe");
            if (File.Exists(pwsh)) return pwsh;
        }
        return "powershell.exe";
    }

    static string Trim(string s) => s.Length <= MaxChars ? s : s[..MaxChars] + $"\n… [truncated, {s.Length - MaxChars} more chars]";

    public static async Task<Outcome> Run(string command, string? cwd = null, int timeoutSeconds = 20, CancellationToken c = default, string shell = "powershell")
    {
        if (BlockedReason(command) is { } reason)
            return new(false, reason, false, new { blocked = true });

        var dir = !string.IsNullOrWhiteSpace(cwd) && Directory.Exists(cwd)
            ? cwd
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var wait = Math.Clamp(timeoutSeconds, 1, 60);
        var useCmd = string.Equals(shell, "cmd", StringComparison.OrdinalIgnoreCase);
        if (useCmd && command.AsSpan().IndexOfAny('\r', '\n') >= 0)
            return new(false, "CMD runs a single line only. Use shell: \"powershell\" for multi-line commands.", false);
        var exe = useCmd ? "cmd.exe" : PickShell();

        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = dir,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (useCmd)
        {
            // cmd.exe does not understand ArgumentList's backslash-escaped quotes; the command line must stay raw.
            psi.Arguments = "/d /c " + command;
        }
        else
        {
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(command);
        }

        using var p = new Process { StartInfo = psi };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        p.OutputDataReceived += (_, e) => { if (e.Data != null && stdout.Length < MaxChars * 2) stdout.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null && stderr.Length < MaxChars * 2) stderr.AppendLine(e.Data); };

        try
        {
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(c);
            limit.CancelAfter(TimeSpan.FromSeconds(wait));
            try
            {
                await p.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                try { p.Kill(entireProcessTree: true); } catch { }
                return new(false, c.IsCancellationRequested ? "Command cancelled." : $"Command timed out after {wait}s and was stopped.", false, new { timedOut = !c.IsCancellationRequested, wait });
            }

            var outText = Trim(stdout.ToString().Trim());
            var errText = Trim(stderr.ToString().Trim());
            var ok = p.ExitCode == 0;
            var body = new StringBuilder();
            body.Append(ok ? $"Exit 0 ({Path.GetFileName(exe)})" : $"Exit {p.ExitCode} ({Path.GetFileName(exe)})");
            if (outText.Length > 0) body.Append("\n").Append(outText);
            if (errText.Length > 0) body.Append("\n[stderr]\n").Append(errText);
            return new(ok, body.ToString(), true, new { exitCode = p.ExitCode, shell = Path.GetFileName(exe), cwd = dir });
        }
        catch (Exception ex)
        {
            return new(false, $"Could not start shell: {ex.Message}", false);
        }
    }
}
