param([string]$Video, [string]$OutDir, [string]$Name, [double]$From = 0, [double]$To = 0)
# Saves the sound of a video (between two times) as a WAV file, using Windows' own media API.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Runtime.WindowsRuntime
[void][Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]
[void][Windows.Storage.StorageFolder,Windows.Storage,ContentType=WindowsRuntime]
[void][Windows.Media.Editing.MediaClip,Windows.Media.Editing,ContentType=WindowsRuntime]
[void][Windows.Media.Editing.MediaComposition,Windows.Media.Editing,ContentType=WindowsRuntime]
[void][Windows.Media.MediaProperties.MediaEncodingProfile,Windows.Media.MediaProperties,ContentType=WindowsRuntime]
[void][Windows.Media.Transcoding.TranscodeFailureReason,Windows.Media.Transcoding,ContentType=WindowsRuntime]
$m = [System.WindowsRuntimeSystemExtensions].GetMethods()
$asTask = $m | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
$asTaskP = $m | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperationWithProgress`2' } | Select-Object -First 1
function Wait-Op($op, $type) { $t = $asTask.MakeGenericMethod($type).Invoke($null, @($op)); $t.Wait(); $t.Result }
$file = Wait-Op ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Video)) ([Windows.Storage.StorageFile])
$clip = Wait-Op ([Windows.Media.Editing.MediaClip]::CreateFromFileAsync($file)) ([Windows.Media.Editing.MediaClip])
$dur = $clip.OriginalDuration.TotalSeconds
if ($To -le 0) { $To = $dur }
$clip.TrimTimeFromStart = [TimeSpan]::FromSeconds($From)
$clip.TrimTimeFromEnd = [TimeSpan]::FromSeconds($dur - $To)
$comp = New-Object Windows.Media.Editing.MediaComposition
[System.Collections.Generic.ICollection[Windows.Media.Editing.MediaClip]].GetMethod('Add').Invoke($comp.Clips, @($clip))
$folder = Wait-Op ([Windows.Storage.StorageFolder]::GetFolderFromPathAsync($OutDir)) ([Windows.Storage.StorageFolder])
$dest = Wait-Op ($folder.CreateFileAsync($Name, [Windows.Storage.CreationCollisionOption]::ReplaceExisting)) ([Windows.Storage.StorageFile])
$prof = [Windows.Media.MediaProperties.MediaEncodingProfile]::CreateWav([Windows.Media.MediaProperties.AudioEncodingQuality]::Medium)
$op = $comp.RenderToFileAsync($dest, [Windows.Media.Editing.MediaTrimmingPreference]::Precise, $prof)
$t = $asTaskP.MakeGenericMethod([Windows.Media.Transcoding.TranscodeFailureReason], [double]).Invoke($null, @($op)); $t.Wait()
"result: $($t.Result)  -> $(Join-Path $OutDir $Name)  $((Get-Item (Join-Path $OutDir $Name)).Length) bytes"
