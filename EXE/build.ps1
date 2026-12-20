# Standalone build of the Windows terminal.
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The 64-bit .NET Framework C# compiler is missing. Install .NET Framework 4.8 or later.'
}

$outDir = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$icon = Join-Path $outDir 'MBC.ico'
$exe = Join-Path $outDir 'Terminal MBC for Windows.exe'
& (Join-Path $PSScriptRoot 'tools\Icon.ps1') -Path $icon

$options = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/langversion:5',
    '/r:System.Xaml.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.IO.Compression.dll')
foreach ($assembly in 'PresentationFramework','PresentationCore','WindowsBase') {
    $options += "/r:$framework\WPF\$assembly.dll"
}
$sources = (Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.cs' | Sort-Object Name).FullName
& $compiler @options /target:winexe "/win32icon:$icon" "/out:$exe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Windows build failed.' }
Write-Output "Built $exe"
