# Builds a single-file StartupMinimizer.exe into publish\.
#   -Version 1.2.0   version stamped into the exe (default: the one in Directory.Build.props)
#   -Restart         closes the instance running from publish\, which would keep the file
#                    locked, and opens the new one when it is ready
# Requires the .NET 10 Desktop Runtime, or a later version, on the target PC.
param(
    [string]$Version,
    [switch]$Restart
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$publish = Join-Path $root 'publish'
$exe = Join-Path $publish 'StartupMinimizer.exe'

if ($Restart) {
    foreach ($process in Get-Process StartupMinimizer -ErrorAction SilentlyContinue | Where-Object Path -eq $exe) {
        Stop-Process -Id $process.Id
        [void]$process.WaitForExit(5000)
    }
}

$publishArgs = @((Join-Path $root 'src\StartupMinimizer.Shell\StartupMinimizer.Shell.csproj'), '-c', 'Release', '-o', $publish)
if ($Version) { $publishArgs += "-p:Version=$Version" }
dotnet publish @publishArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

Write-Output "Published $exe $((Get-Item $exe).VersionInfo.ProductVersion)"
if ($Restart) { Start-Process $exe }
