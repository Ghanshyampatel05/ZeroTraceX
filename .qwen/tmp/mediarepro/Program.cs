using System.Diagnostics;
using Itachi.Core;
using Itachi.Service;

var data = Path.Combine(AppContext.BaseDirectory, "data");
Paths.Data = data; Directory.CreateDirectory(data);
var dir = Path.Combine(Path.GetTempPath(), "zt-media-repro");
Directory.CreateDirectory(dir);
var f = Path.Combine(dir, "long.mp4");

if (!File.Exists(f))
{
    const string on = "lt(mod(t,1.7),0.83)";
    var i = new ProcessStartInfo("ffmpeg") { CreateNoWindow = true, RedirectStandardError = true };
    foreach (var a in new[] { "-hide_banner", "-y", "-f", "lavfi", "-i", $"color=black:s=160x90:r=30000/1001:d=340,format=yuv420p,geq=lum='if(lt(mod(T,1.7),0.83),235,16)':cb=128:cr=128", "-f", "lavfi", "-i", $"aevalsrc='0.4*sin(2*PI*440*t)*{on}':s=48000:d=340", "-c:v", "libx264", "-preset", "ultrafast", "-c:a", "aac", "-shortest", f }) i.ArgumentList.Add(a);
    using var p = Process.Start(i)!; var err = p.StandardError.ReadToEnd(); p.WaitForExit();
    if (p.ExitCode != 0) { Console.WriteLine("GEN FAILED: " + err[^800..]); return; }
}
Console.WriteLine("generated: " + new FileInfo(f).Length + " bytes");

var o = await Media.CutSilence(f);
Console.WriteLine($"RESULT ok={o.Ok} verified={o.Verified} msg={o.Message}");
Log.Finish();
var log = Path.Combine(data, "logs", "core.log");
if (File.Exists(log)) Console.WriteLine("---- core.log ----\n" + File.ReadAllText(log));
