# Makes release\Meridian-<version>-win-x64.msi from a folder publish.ps1 has filled:
#   .\publish.ps1 ; .\installer\build.ps1
# -Version and -Out are for test packages; the version is otherwise the project's own.
param(
    [string]$Payload,
    [string]$Version,
    [string]$Out
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
if (-not $Payload) { $Payload = Join-Path $repo 'Meridian' }
if (-not $Out) { $Out = Join-Path $repo 'release' }
$Payload = (Resolve-Path $Payload).Path.TrimEnd('\')
$own = ([xml](Get-Content (Join-Path $repo 'src\Meridian\Meridian.csproj'))).SelectSingleNode('//Version').InnerText
foreach ($needed in 'Meridian.exe', 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'licences') {
    if (-not (Test-Path (Join-Path $Payload $needed))) { throw "The payload folder has no $needed. Run publish.ps1 first." }
}
$built = (Get-Item (Join-Path $Payload 'Meridian.exe')).VersionInfo.ProductVersion
if ($built -notlike "$own*") { throw "Meridian.exe is version $built but the project is $own. Run publish.ps1 again." }
if (-not $Version) { $Version = $own }

$gen = Join-Path $PSScriptRoot "obj\gen-$Version\"
New-Item -ItemType Directory -Force $gen | Out-Null

# --- The file list: one component a folder, keyed on a value of the person's own, as a per-user package must be.
function StableGuid([string]$text) {
    $md5 = [Security.Cryptography.MD5]::Create()
    try { return ([guid]$md5.ComputeHash([Text.Encoding]::UTF8.GetBytes("Meridian installer|$($text.ToLowerInvariant())"))).ToString().ToUpperInvariant() }
    finally { $md5.Dispose() }
}
function Xml([string]$text) { [Security.SecurityElement]::Escape($text) }

$folders = @($Payload) + @(Get-ChildItem $Payload -Recurse -Directory | Sort-Object FullName | ForEach-Object FullName)
$directories = New-Object Text.StringBuilder
$components = New-Object Text.StringBuilder
$ids = @{ $Payload = 'INSTALLFOLDER' }
$n = 0
foreach ($folder in $folders) {
    $relative = $folder.Substring($Payload.Length).TrimStart('\')
    if ($relative) {
        $n++
        $ids[$folder] = "dir$n"
        [void]$directories.AppendLine("    <DirectoryRef Id=`"$($ids[(Split-Path $folder -Parent)])`"><Directory Id=`"dir$n`" Name=`"$(Xml (Split-Path $folder -Leaf))`" /></DirectoryRef>")
    }
    $id = $ids[$folder]
    $name = if ($relative) { $relative } else { '.' }
    [void]$components.AppendLine("      <Component Id=`"files_$id`" Directory=`"$id`" Guid=`"$(StableGuid $name)`">")
    [void]$components.AppendLine("        <RegistryValue Root=`"HKCU`" Key=`"Software\Meridian\Installer`" Name=`"$(Xml $name)`" Type=`"integer`" Value=`"1`" KeyPath=`"yes`" />")
    [void]$components.AppendLine("        <RemoveFolder Id=`"remove_$id`" On=`"uninstall`" />")
    if (-not $relative) {
        # Windows' own place for per-user programs: removed only if nothing else is in it.
        [void]$components.AppendLine('        <RemoveFolder Id="remove_ProgramsFolder" Directory="ProgramsFolder" On="uninstall" />')
    }
    foreach ($file in Get-ChildItem $folder -File | Sort-Object Name) {
        $fileId = if (-not $relative -and $file.Name -eq 'Meridian.exe') { 'MeridianExe' } else { 'f_' + (StableGuid "$relative\$($file.Name)").Replace('-', '') }
        [void]$components.AppendLine("        <File Id=`"$fileId`" Source=`"$(Xml $file.FullName)`" />")
    }
    [void]$components.AppendLine('      </Component>')
}
@"
<?xml version="1.0" encoding="utf-8"?>
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
  <Fragment>
$directories    <ComponentGroup Id="Files">
$components    </ComponentGroup>
  </Fragment>
</Wix>
"@ | Set-Content (Join-Path $gen 'Files.wxs') -Encoding UTF8

# --- The licence page is the repository's own LICENSE.
$text = (Get-Content (Join-Path $repo 'LICENSE') -Raw).Replace("`r", '')
$paragraphs = $text.Trim() -split "`n`n" | ForEach-Object { ($_ -replace "`n", ' ').Replace('\', '\\').Replace('{', '\{').Replace('}', '\}') }
'{\rtf1\ansi\deff0{\fonttbl{\f0 Tahoma;}}\f0\fs16 ' + ($paragraphs -join '\par\par ') + '\par}' |
    Set-Content (Join-Path $gen 'license.rtf') -Encoding Ascii

# --- The two pictures of the interface, drawn here from Meridian's own icon.
Add-Type -AssemblyName System.Drawing
# The largest image in the .ico is a PNG, which System.Drawing's Icon cannot read: it is taken out of the file.
$ico = [IO.File]::ReadAllBytes((Join-Path $repo 'src\Meridian\Assets\Meridian.ico'))
$best = 0..([BitConverter]::ToUInt16($ico, 4) - 1) | ForEach-Object { 6 + 16 * $_ } |
    Sort-Object { if ($ico[$_]) { $ico[$_] } else { 256 } } | Select-Object -Last 1
$stream = New-Object IO.MemoryStream($ico, [BitConverter]::ToInt32($ico, $best + 12), [BitConverter]::ToInt32($ico, $best + 8))
$mark = [Drawing.Image]::FromStream($stream)
function Picture([string]$file, [int]$width, [int]$height, [scriptblock]$draw) {
    $bitmap = New-Object Drawing.Bitmap($width, $height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $g = [Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([Drawing.Color]::White)
    & $draw $g
    $g.Dispose()
    $bitmap.Save((Join-Path $gen $file), [Drawing.Imaging.ImageFormat]::Bmp)
    $bitmap.Dispose()
}
# The strip at the left of the welcome and finish pages (opaque.ps1 keeps the words beside it).
Picture 'dialog.bmp' 164 312 {
    param($g)
    $panel = New-Object Drawing.Rectangle(0, 0, 164, 312)
    $fill = New-Object Drawing.Drawing2D.LinearGradientBrush($panel, [Drawing.Color]::FromArgb(22, 28, 44), [Drawing.Color]::FromArgb(44, 58, 92), 90)
    $g.FillRectangle($fill, $panel)
    $g.DrawImage($mark, 34, 40, 96, 96)
    $fill.Dispose()
}
Picture 'banner.bmp' 493 58 {
    param($g)
    $g.DrawImage($mark, 439, 7, 44, 44)
}
$mark.Dispose()
$stream.Dispose()

# Bound afresh each time, so that no older database is patched or shipped.
Remove-Item (Join-Path $PSScriptRoot 'obj\Release') -Recurse -Force -ErrorAction SilentlyContinue
dotnet build (Join-Path $PSScriptRoot 'Meridian.wixproj') -c Release -nologo "-p:ProductVersion=$Version" "-p:GenDir=$gen"
if ($LASTEXITCODE -ne 0) { throw 'The installer did not build.' }
$msi = Get-ChildItem (Join-Path $PSScriptRoot 'bin') -Recurse -Filter "Meridian-$Version-win-x64.msi" | Sort-Object LastWriteTime | Select-Object -Last 1
New-Item -ItemType Directory -Force $Out | Out-Null
Copy-Item $msi.FullName $Out -Force
$result = Get-Item (Join-Path $Out $msi.Name)
"$($result.Name)  $($result.Length) bytes  SHA-256 $((Get-FileHash $result.FullName -Algorithm SHA256).Hash)"
