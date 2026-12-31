# EasyCapture 빌드 + dist 패키징 (Setup.exe + Setup.zip)
# 사용: .\build.ps1 [-Version 1.0.2]
param([string]$Version = '1.0.2')
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$publish = Join-Path $root 'publish'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }

# DesktopMCP와 같은 프레임워크 의존 배포 (수백 KB). .NET 8 데스크톱 런타임 필요.
dotnet publish EasyCapture.csproj -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=None `
    -o $publish
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

$exe = Join-Path $publish 'EasyCapture.exe'
if (-not (Test-Path $exe)) { throw "publish output missing: $exe" }
Write-Host "[build] $exe $((Get-Item $exe).Length) bytes"

& 'D:\coding\visualstudio\package_dist.ps1' -InputPath $exe -Name 'EasyCapture' `
    -Version $Version -MainExe 'EasyCapture.exe' -ProjectDir $root -Scope user -Register
if ($LASTEXITCODE -ne 0) { throw 'package_dist failed' }
