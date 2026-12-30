# Builds the release version of Meridian into the Meridian folder beside this script.
# Needs the .NET 10 SDK and the Visual Studio C++ build tools with a Windows SDK.
param([string]$Out = (Join-Path $PSScriptRoot 'Meridian'))
$ErrorActionPreference = 'Stop'
$work = Join-Path $env:TEMP 'meridian-publish'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
robocopy (Join-Path $PSScriptRoot 'src\Meridian') $work /E /XD bin obj /NJH /NJS /NFL /NDL | Out-Null

# The linker is named outright: vswhere does not find every install of the build tools.
$link = Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio\*\*\VC\Tools\MSVC\*\bin\Hostx64\x64\link.exe' | Sort-Object FullName | Select-Object -Last 1
$kernel = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\Lib\*\um\x64\kernel32.lib' | Sort-Object FullName | Select-Object -Last 1
if (!$link -or !$kernel) { throw 'The C++ build tools or the Windows SDK are missing. Add "Desktop development with C++" in the Visual Studio Installer.' }
$tools = $link.Directory.Parent.Parent.Parent.FullName
$sdk = $kernel.Directory.Parent.Parent.FullName
$env:PATH = "$($link.DirectoryName);$env:PATH"
$env:LIB = "$tools\lib\x64;$sdk\um\x64;$sdk\ucrt\x64"
$built = Join-Path $work 'out'
dotnet publish (Join-Path $work 'Meridian.csproj') -c Release -r win-x64 -p:IlcUseEnvironmentalTools=true -o $built -v q --nologo
if ($LASTEXITCODE) { throw "The build failed ($LASTEXITCODE)." }

New-Item $Out -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $built 'Meridian.exe') $Out -Force
$cushty = Join-Path $env:USERPROFILE '.nuget\packages\cushtyui\0.2.3'
Copy-Item (Join-Path $cushty 'THIRD-PARTY-NOTICES.md') $Out -Force
Copy-Item (Join-Path $cushty 'licences') $Out -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot 'licences\CushtyUI-MIT.txt') (Join-Path $Out 'licences') -Force
Copy-Item (Join-Path $PSScriptRoot 'LICENSE') $Out -Force
Copy-Item (Join-Path $PSScriptRoot 'README.md') $Out -Force
Get-ChildItem $Out | Select-Object Name, Length | Format-Table -AutoSize
