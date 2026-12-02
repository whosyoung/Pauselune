param([switch]$Test)
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
$output = Join-Path $projectRoot 'dist'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$references = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Net.Http.dll','System.Web.dll','System.Web.Extensions.dll','System.Security.dll','System.Xaml.dll') | ForEach-Object { '/r:' + (Join-Path $framework $_) }
$references += @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll') | ForEach-Object { '/r:' + (Join-Path $wpf $_) }
$sources = Get-ChildItem -LiteralPath (Join-Path $projectRoot 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }
$arguments = @('/nologo','/target:winexe','/platform:x64','/optimize+','/utf8output','/codepage:65001',('/out:' + (Join-Path $output 'Pauselune.exe')),('/win32manifest:' + (Join-Path $projectRoot 'app.manifest')),('/win32icon:' + (Join-Path $projectRoot 'assets\Pauselune.ico')),('/resource:' + (Join-Path $projectRoot 'src\Panel.xaml') + ',Pauselune.Panel.xaml')) + $references + $sources
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw 'Pauselune compilation failed.' }
Copy-Item -LiteralPath (Join-Path $projectRoot 'Pauselune.exe.config') -Destination $output
if ($Test) {
    $testExe = Join-Path $output 'Pauselune.Tests.exe'
    & $compiler '/nologo' '/target:exe' '/platform:x64' '/utf8output' '/codepage:65001' ('/out:' + $testExe) ('/r:' + (Join-Path $output 'Pauselune.exe')) @references (Join-Path $projectRoot 'tests\CoreTests.cs') (Join-Path $projectRoot 'tests\RegressionTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw 'Pauselune tests failed.' }
    $trayTestExe = Join-Path $output 'Pauselune.TrayTests.exe'
    & $compiler '/nologo' '/target:exe' '/platform:x64' '/utf8output' '/codepage:65001' ('/out:' + $trayTestExe) ('/r:' + (Join-Path $output 'Pauselune.exe')) @references (Join-Path $projectRoot 'tests\TrayTests.cs') (Join-Path $projectRoot 'tests\IntegrationTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Tray test compilation failed.' }
    & $trayTestExe
    if ($LASTEXITCODE -ne 0) { throw 'Tray tests failed.' }
    $loopTestExe = Join-Path $output 'Pauselune.LoopTests.exe'
    & $compiler '/nologo' '/target:exe' '/platform:x64' '/utf8output' '/codepage:65001' '/main:TrayLoopTests' ('/win32manifest:' + (Join-Path $projectRoot 'app.manifest')) ('/out:' + $loopTestExe) ('/r:' + (Join-Path $output 'Pauselune.exe')) @references (Join-Path $projectRoot 'tests\TrayLoopTests.cs') (Join-Path $projectRoot 'tests\IntegrationTests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Tray message loop test compilation failed.' }
    & $loopTestExe
    if ($LASTEXITCODE -ne 0) { throw 'Tray message loop tests failed.' }
}
Write-Output ('Built: ' + (Join-Path $output 'Pauselune.exe'))
