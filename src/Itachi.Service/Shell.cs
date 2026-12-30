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

    [GeneratedRegex(@"(?i)(?:\bformat-volume\b|\bformat\s+[a-z]:|\bdiskpart\b|\bbcdedit\b|\bcipher\s+/w|\breg\s+delete\s+hklm|\bvssadmin\s+delete|\bwevtutil\s+cl|\btakeown\b|\bicacls\b.*/grant|\bclear-recyclebin\b|\bremove-item\b.{0,80}(?:c:\\|c:/|windows|system32|program files).*-(?:recurse|r)\b|\b(?:iex|invoke-expression)\b.{0,40}(?:iwr|irm|invoke-webrequest|invoke-restmethod|downloadstring|curl|wget)|\bnet\s+user\b|\bstop-computer\b|\brestart-computer\b)")]
    private static partial Regex Dangerous();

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

    public static async Task<Outcome> Run(string command, string? cwd = null, int timeoutSeconds = 20, CancellationToken c = default)
    {
        if (BlockedReason(command) is { } reason)
            return new(false, reason, false, new { blocked = true });

        var dir = !string.IsNullOrWhiteSpace(cwd) && Directory.Exists(cwd)
            ? cwd
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var wait = Math.Clamp(timeoutSeconds, 1, 60);
        var exe = PickShell();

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
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add(command);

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
