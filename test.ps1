$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$testBinary = Join-Path $PSScriptRoot 'tests\ModelTests.exe'
& $compiler /nologo /target:exe /utf8output ('/out:' + $testBinary) ('/reference:' + (Join-Path $framework 'System.Web.Extensions.dll')) (Join-Path $PSScriptRoot 'src\Model.cs') (Join-Path $PSScriptRoot 'tests\ModelTests.cs')
if ($LASTEXITCODE -ne 0) { throw '测试编译失败' }
& $testBinary
if ($LASTEXITCODE -ne 0) { throw '测试未通过' }
