# Run on a clean Windows runner after publishing both executables. The test never
# touches a user's pins, config or resident. A local test build may use -Lab.
[CmdletBinding()]
param(
    [string]$PublishDir = "$PSScriptRoot\..\..\artifacts\publish",
    [switch]$Lab
)
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path -LiteralPath $PublishDir).Path
$exe = Join-Path $dir 'TaskbarFold.Launcher.exe'
$resident = Join-Path $dir 'TaskbarFold.exe'
if ((Get-Item -LiteralPath $resident).VersionInfo.FileVersion -ne (Get-Item -LiteralPath $exe).VersionInfo.FileVersion) {
    throw 'The package must contain both executables of the same version.'
}
$prefix = if ($Lab) { 'TaskbarFold.Lab' } else { 'TaskbarFold' }
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$created = $false
$instance = [Threading.Mutex]::new($false, "Local\$prefix.Instance.$sid", [ref]$created)
if (!$created) { $instance.Dispose(); throw 'Use a clean session without a running resident.' }
$group = [guid]::NewGuid().ToString()
function Start-Sender([string]$id) {
    Start-Process -FilePath $exe -ArgumentList @('--group', $id) -WindowStyle Hidden -PassThru
}
function Assert-ExitCode($process, [int]$expected) {
    try {
        if (!$process.WaitForExit(11000)) { throw 'Launcher did not exit' }
        if ($process.ExitCode -ne $expected) { throw "Expected $expected, got $($process.ExitCode)" }
    } finally { $process.Dispose() }
}
function New-TestPipe {
    [IO.Pipes.NamedPipeServerStream]::new("$prefix.$sid", [IO.Pipes.PipeDirection]::InOut, 1,
        [IO.Pipes.PipeTransmissionMode]::Byte, [IO.Pipes.PipeOptions]::Asynchronous)
}
function Receive-Click($pipe, [string]$answer) {
    if (!$pipe.WaitForConnectionAsync().Wait(5000)) { throw 'Missing connection' }
    $reader = [IO.StreamReader]::new($pipe, [Text.Encoding]::UTF8, $false, 1024, $true)
    try {
        $read = $reader.ReadLineAsync()
        if (!$read.Wait(5000)) { throw 'Missing request' }
        $msg = $read.Result | ConvertFrom-Json
        if ($msg.command -cne 'show-group' -or $msg.groupId -ne $group -or
            $msg.x -isnot [long] -or $msg.y -isnot [long]) { throw "Invalid request $($read.Result)" }
        if ($answer) {
            $bytes = [Text.Encoding]::UTF8.GetBytes($answer + [Environment]::NewLine)
            $pipe.Write($bytes, 0, $bytes.Length)
            $pipe.WaitForPipeDrain()
        }
    } finally { $reader.Dispose(); $pipe.Disconnect() }
}
try {
    Assert-ExitCode (Start-Sender 'invalid-guid') 64
    Assert-ExitCode (Start-Sender ($group.Substring(0,35) + 'Z')) 64
    foreach ($format in 'N','B','P') {
        $pipe = New-TestPipe
        try {
            $sender = Start-Sender (([guid]$group).ToString($format))
            Receive-Click $pipe 'ok'
            Assert-ExitCode $sender 0
        } finally { $pipe.Dispose() }
    }
    foreach ($response in 'ok','unknown-group','error','') {
        $pipe = New-TestPipe
        try {
            $sender = Start-Sender $group
            Receive-Click $pipe $response
            if (!$response -and !$sender.WaitForExit(2500)) { throw 'Unexpected retry after a lost response' }
            Assert-ExitCode $sender $(if ($response -eq 'ok') { 0 } else { 2 })
        } finally { $pipe.Dispose() }
    }
    # Simulate Windows logon while the resident has its mutex but no pipe yet.
    $first = Start-Sender $group
    $second = Start-Sender $group
    Start-Sleep -Milliseconds 150
    $pipe = New-TestPipe
    try {
        Receive-Click $pipe 'ok'
        Receive-Click $pipe 'ok'
        Assert-ExitCode $first 0
        Assert-ExitCode $second 0
    } finally { $pipe.Dispose() }
    Write-Output 'Launcher protocol, error replies, disconnect and concurrent startup passed.'
} finally { $instance.Dispose() }
