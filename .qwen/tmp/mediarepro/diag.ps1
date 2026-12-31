$ErrorActionPreference = 'Continue'
$env:PATH = "C:\Program Files\dotnet;C:\Users\jnvmc\AppData\Local\Programs\ffmpeg\ffmpeg-9.1-essentials_build\bin;" + $env:PATH
$f = Join-Path $env:TEMP 'zt-media-repro\long.mp4'
$len = 340.0
$log = & ffmpeg -hide_banner -nostdin -i $f -vn -af "silencedetect=noise=-35dB:d=0.7" -f null - 2>&1 | Out-String
# port of Media.Keep
$quiet = @(); $a = $null
foreach ($m in [regex]::Matches($log, 'silence_(start|end): (-?[\d.]+)')) {
  $t = [double]::Parse($m.Groups[2].Value, [Globalization.CultureInfo]::InvariantCulture)
  if ($m.Groups[1].Value -eq 'start') { $a = [Math]::Max(0, $t) } elseif ($null -ne $a) { $quiet += ,@($a, $t); $a = $null }
}
if ($null -ne $a) { $quiet += ,@($a, $len) }
$keep = @(); $at = 0.0
foreach ($q in $quiet) {
  $s = $q[0]; $e = $q[1]
  $to = [Math]::Min($len, $s + $(if ($s -le 0) { 0 } else { 0.18 }))
  if ($to - $at -gt 0.25) { $keep += ,@($at, $to) }
  $at = [Math]::Max($at, $(if ($e -ge $len - 0.01) { $len } else { $e - 0.18 }))
}
if ($len - $at -gt 0.25) { $keep += ,@($at, $len) }
$fps = 30000.0 / 1001.0
$cut = @()
foreach ($k in $keep) { $A = [Math]::Round($k[0] * $fps); $B = [Math]::Round($k[1] * $fps); if ($B -gt $A) { $cut += ,@($A, $B) } }
Write-Host ("cuts: " + $cut.Count)
$picture = ($cut | ForEach-Object { "between(n," + $_[0] + "," + ($_[1] - 1) + ")" }) -join '+'
$n2 = $cut.Count
function S($frame) { ($frame / $fps).ToString("0.000000", [Globalization.CultureInfo]::InvariantCulture) }
$sound = "[0:a]asplit=$n2" + (($cut | ForEach-Object -Begin { $i = 0 } -Process { "[s$i]"; $i++ }) -join '') + ";"
$sound += (($cut | ForEach-Object -Begin { $i = 0 } -Process { "[s$i]atrim=start=" + (S $_[0]) + ":end=" + (S $_[1]) + ",asetpts=PTS-STARTPTS[p$i];"; $i++ }) -join '')
$sound += (($cut | ForEach-Object -Begin { $i = 0 } -Process { "[p$i]"; $i++ }) -join '') + "concat=n=$n2`:v=0:a=1[a]"
$videoOnly = "[0:v]fps=30000/1001:start_time=0,select='$picture',setpts=N/(30000/1001)/TB[v]"
$audioOnly = $sound
$tmp = Join-Path $env:TEMP 'zt-media-repro'
Set-Content -Path "$tmp\v.txt" -Value $videoOnly -NoNewline
Set-Content -Path "$tmp\a.txt" -Value $audioOnly -NoNewline
Write-Host '--- VIDEO ONLY (200-term select) ---'
& ffmpeg -hide_banner -nostdin -n -i $f -/filter_complex "$tmp\v.txt" -map "[v]" -an -c:v libx264 -preset ultrafast -t 2 "$tmp\vout.mp4" 2>&1 | Select-Object -Last 4
Write-Host ("video exit: " + $LASTEXITCODE)
Write-Host '--- AUDIO ONLY (asplit=200 + concat) ---'
& ffmpeg -hide_banner -nostdin -n -i $f -/filter_complex "$tmp\a.txt" -map "[a]" -vn -c:a aac -t 2 "$tmp\aout.m4a" 2>&1 | Select-Object -Last 4
Write-Host ("audio exit: " + $LASTEXITCODE)
