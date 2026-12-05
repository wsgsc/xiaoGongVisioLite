param(
    [string]$OutputDirectory = "$PSScriptRoot\..\build",
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [string]$OutputFileName = '小龚VisioLite.exe'
)
$ErrorActionPreference = 'Stop'
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
if (-not (Test-Path -LiteralPath $framework)) { $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319' }
$references = @('System.dll','System.Core.dll','System.Xml.dll','System.Xml.Linq.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','System.Xaml.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$sources = @('Document.cs','RecentFiles.cs','FileAssociation.cs','Renderer.cs','PdfExporter.cs','MainWindow.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$compilerOptions = if ($Configuration -eq 'Debug') { @('/debug:full', '/optimize-', '/define:DEBUG;TRACE') } else { @('/debug-', '/optimize+', '/define:TRACE') }
# All references are explicit; ignore C++ toolchain LIB search paths.
$readerSavedLib = $env:LIB
try {
$env:LIB = ''
& (Join-Path $framework 'csc.exe') /nologo /target:winexe /platform:anycpu $compilerOptions /utf8output ('/win32icon:' + (Join-Path $PSScriptRoot '..\xiaoGongVS.ico')) ('/out:' + (Join-Path $OutputDirectory $OutputFileName)) $references $sources
if ($LASTEXITCODE -ne 0) { throw '阅读器编译失败。' }
} finally { $env:LIB = $readerSavedLib }

# Remove the old companion only after the single executable was built successfully.
$legacyReader = Join-Path $OutputDirectory 'XiaoGong.Reader.exe'
if (Test-Path -LiteralPath $legacyReader) { Remove-Item -LiteralPath $legacyReader }