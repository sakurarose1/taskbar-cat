# Builds TaskbarCat.exe with the C# compiler that ships with Windows. No downloads.
# Usage:  powershell -ExecutionPolicy Bypass -File build.ps1
# It puts whatever it finds in the art folder inside the exe. Only the sheet is required.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$art = Join-Path $here 'art'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

# Name inside the exe, then the file names it may have in the art folder.
$wanted = @(
    @('sheet', 'sheet.png', 'sheet.jpg', 'sheet.jpeg'),
    @('walk', 'walk.png'),
    @('held', 'held.png', 'held.jpg', 'held.jpeg'),
    @('annoyed', 'annoyed.png', 'annoyed.jpg', 'annoyed.jpeg'),
    @('loaf', 'loaf.png'),
    @('purr', 'purr.wav'),
    @('click', 'click.wav'),
    @('settings', 'settings.txt')
)
$res = @()
foreach ($w in $wanted) {
    $name = $w[0]
    $file = $null
    foreach ($f in $w[1..($w.Count - 1)]) {
        $p = Join-Path $art $f
        if (-not $file -and (Test-Path $p)) { $file = $p }
    }
    if ($file) { $res += "/resource:$file,$name"; "  using  $(Split-Path $file -Leaf)" }
    elseif ($name -eq 'sheet') { throw "The art folder has no sheet.png or sheet.jpg. That one picture is required. See README.md." }
    else { "  no     $name (optional)" }
}
Get-Process TaskbarCat -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/out:$here\TaskbarCat.exe" $res `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "$here\TaskbarCat.cs"
if ($LASTEXITCODE -ne 0) { throw "build failed" }
"built $here\TaskbarCat.exe"
