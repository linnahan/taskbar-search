#requires -Version 5.1
<#
Build Win10SearchBox with the .NET Framework 4.8 csc.exe (x64 WinForms).
Output: dist\Win10SearchBox.exe and dist\Everything64.dll
Usage: powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
#>
param(
    [string]$OutputDir = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "csc.exe not found: $csc (requires .NET Framework 4.8 on Windows 10 x64)"
}

$src = @(
    'src\Program.cs',
    'src\EverythingApi.cs',
    'src\SearchEngine.cs',
    'src\SearchForm.cs'
) | ForEach-Object { Join-Path $PSScriptRoot $_ }

foreach ($f in $src) {
    if (-not (Test-Path -LiteralPath $f)) { throw "Missing source file: $f" }
}

$manifest = Join-Path $PSScriptRoot 'src\app.manifest'
$sdkDll = Join-Path $PSScriptRoot 'vendor\sdk\dll\Everything64.dll'
if (-not (Test-Path -LiteralPath $sdkDll)) { throw "Missing Everything64.dll: $sdkDll" }

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$exe = Join-Path $OutputDir 'Win10SearchBox.exe'

& $csc /nologo /codepage:65001 /platform:x64 /target:winexe /optimize+ `
    "/win32manifest:$manifest" "/out:$exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll @src
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }

Copy-Item -LiteralPath $sdkDll -Destination (Join-Path $OutputDir 'Everything64.dll') -Force

$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
Write-Host ("Built: {0} ({1} bytes, SHA256 {2})" -f $exe, (Get-Item -LiteralPath $exe).Length, $hash)
Write-Host ("Copied: {0}" -f (Join-Path $OutputDir 'Everything64.dll'))
