$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$evidence = Join-Path $root 'speech-verification'
New-Item -ItemType Directory -Force $evidence | Out-Null
$project = Join-Path $root 'apps/windows/OpenClicky.App/OpenClicky.App.csproj'
& dotnet build $project -c Release --source "$env:USERPROFILE/.nuget/packages" -p:NuGetAudit=false *> (Join-Path $evidence 'build.log')
$buildCode = $LASTEXITCODE
Set-Content (Join-Path $evidence 'build-exit.txt') $buildCode
if ($buildCode -ne 0) { exit $buildCode }
$bin = Join-Path $root 'apps/windows/OpenClicky.App/bin/Release/net8.0-windows10.0.19041.0'
$p = Start-Process (Join-Path $bin 'OpenClicky.App.exe') -ArgumentList '--synthetic-meeting-pipeline-smoke' -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $evidence 'stdout.log') -RedirectStandardError (Join-Path $evidence 'stderr.log')
if (!$p.WaitForExit(360000)) {
    & taskkill /PID $p.Id /T /F *> (Join-Path $evidence 'timeout-kill.log')
    Set-Content (Join-Path $evidence 'smoke-exit.txt') 124
    exit 124
}
$p.WaitForExit()
$code = $p.ExitCode
Set-Content (Join-Path $evidence 'smoke-exit.txt') $code
$latest = Get-ChildItem (Join-Path $bin 'synthetic-meeting-evidence') -Directory | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
if ($latest) { New-Item -ItemType Directory -Force (Join-Path $evidence 'run') | Out-Null; Copy-Item (Join-Path $latest.FullName '*') (Join-Path $evidence 'run') -Recurse -Force; Get-Content (Join-Path $latest.FullName 'result.log') }
exit $code
