# Build after dotnet publish so both files carry the same release version.
[CmdletBinding()]
param(
    [string]$PublishDir = "$PSScriptRoot\..\..\artifacts\publish",
    [string]$Zig,
    [switch]$Lab
)
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path -LiteralPath $PublishDir).Path
if ($Zig) { $Zig = (Resolve-Path -LiteralPath $Zig).Path }
$version = [version](Get-Item -LiteralPath "$dir\TaskbarFold.exe").VersionInfo.FileVersion
$work = Join-Path $PSScriptRoot 'obj'
$null = New-Item -ItemType Directory -Force -Path $work
$exe = Join-Path $dir 'TaskbarFold.Launcher.exe'
$defines = @()
if ($Lab) { $defines = @('-DTF_NAMESPACE=L"TaskbarFold.Lab"') }
Push-Location $PSScriptRoot
try {
    @("#define TF_VERSION $($version.ToString().Replace('.',','))", "#define TF_VERSION_TEXT ""$version""") |
        Set-Content -LiteralPath "$work\version.h" -Encoding ascii
    if ($Zig) {
        & $Zig rc /I obj /fo obj/launcher.res launcher.rc
        if ($LASTEXITCODE) { throw "Resource compilation failed" }
        & $Zig cc -target x86_64-windows-gnu -Os -s -municode '-Wl,--subsystem,windows' -fno-exceptions -fno-rtti @defines main.cpp obj/launcher.res -ladvapi32 -lshell32 -luser32 -o $exe
    } else {
        if (-not (Get-Command cl.exe -ErrorAction SilentlyContinue)) {
            $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
            if (!(Test-Path -LiteralPath $vswhere)) { throw 'Install Visual C++ x64 tools or specify -Zig.' }
            $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
            if (!$vs) { throw 'Install Visual C++ x64 tools and the Windows SDK.' }
            Import-Module "$vs\Common7\Tools\Microsoft.VisualStudio.DevShell.dll"
            Enter-VsDevShell -VsInstallPath $vs -SkipAutomaticLocation -DevCmdArguments '-arch=x64 -host_arch=x64'
        }
        & rc.exe /nologo /I obj /fo obj/launcher.res launcher.rc
        if ($LASTEXITCODE) { throw "Resource compilation failed" }
        & cl.exe /nologo /W4 /O2 /MT /utf-8 /Foobj/main.obj @defines main.cpp obj/launcher.res advapi32.lib shell32.lib user32.lib /link /SUBSYSTEM:WINDOWS /MACHINE:X64 /MANIFEST:NO "/OUT:$exe"
    }
    if ($LASTEXITCODE) { throw "Launcher compilation failed" }
    if ([version](Get-Item -LiteralPath $exe).VersionInfo.FileVersion -ne $version) {
        throw 'Launcher version mismatch'
    }
} finally {
    Pop-Location
}
