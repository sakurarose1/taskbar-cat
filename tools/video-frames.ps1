param([string]$Video, [string]$Out, [double]$Fps = 12, [double]$From = 0, [double]$To = 0)
# Saves individual frames of a video as PNG (frame_000.png ...), using Windows' own media API.
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force $Out | Out-Null
Add-Type -AssemblyName System.Runtime.WindowsRuntime, System.Drawing
[void][Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]
[void][Windows.Media.Editing.MediaClip,Windows.Media.Editing,ContentType=WindowsRuntime]
[void][Windows.Media.Editing.MediaComposition,Windows.Media.Editing,ContentType=WindowsRuntime]
[void][Windows.Graphics.Imaging.BitmapDecoder,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
function Wait-Op($op, $type) { $t = $asTask.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(); $t.Result }
$file = Wait-Op ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Video)) ([Windows.Storage.StorageFile])
$clip = Wait-Op ([Windows.Media.Editing.MediaClip]::CreateFromFileAsync($file)) ([Windows.Media.Editing.MediaClip])
$comp = New-Object Windows.Media.Editing.MediaComposition
[System.Collections.Generic.ICollection[Windows.Media.Editing.MediaClip]].GetMethod('Add').Invoke($comp.Clips, @($clip))
$dur = $clip.OriginalDuration.TotalSeconds
if ($To -le 0) { $To = $dur - 0.3 }
$p = $clip.GetVideoEncodingProperties()
"duration $dur  size $($p.Width)x$($p.Height)  fps $($p.FrameRate.Numerator)/$($p.FrameRate.Denominator)"
$i = 0
for ($t = $From; $t -lt $To; $t += 1.0/$Fps) {
  try {
    $s = Wait-Op ($comp.GetThumbnailAsync([TimeSpan]::FromSeconds($t), 0, 0, [Windows.Media.Editing.VideoFramePrecision]::NearestFrame)) ([Windows.Graphics.Imaging.ImageStream])
    $net = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($s)
    $ms = New-Object System.IO.MemoryStream; $net.CopyTo($ms)
    $img = [System.Drawing.Image]::FromStream($ms)
    $img.Save((Join-Path $Out ("frame_{0:d3}.png" -f $i)), [System.Drawing.Imaging.ImageFormat]::Png)
    $img.Dispose(); $i++
  } catch { "skip $t" }
}
"saved $i frames"
