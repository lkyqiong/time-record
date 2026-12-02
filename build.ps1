param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'release'))

$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$refs = @('System.dll','System.Core.dll','System.Xaml.dll','System.Web.Extensions.dll','System.Windows.Forms.dll','System.Drawing.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll') | ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$sources = @(Join-Path $taskRoot 'src\Model.cs'; Join-Path $taskRoot 'src\App.cs')
& $compiler /nologo /target:winexe /optimize+ /utf8output /platform:anycpu ('/win32manifest:' + (Join-Path $taskRoot 'src\app.manifest')) ('/out:' + (Join-Path $OutputDirectory 'Weeknote.exe')) @refs @sources
if ($LASTEXITCODE -ne 0) { throw '编译失败' }
Copy-Item -LiteralPath (Join-Path $taskRoot 'src\Weeknote.exe.config') -Destination (Join-Path $OutputDirectory 'Weeknote.exe.config')
Write-Host ('已生成 ' + (Join-Path $OutputDirectory 'Weeknote.exe'))
