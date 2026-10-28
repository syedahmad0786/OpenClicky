$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$evidence = Join-Path $root 'speech-verification'
& dotnet test (Join-Path $root 'tests/OpenClicky.Core.Tests/OpenClicky.Core.Tests.csproj') -c Release --filter 'FullyQualifiedName~Meetings' -p:RestoreSources="$env:USERPROFILE/.nuget/packages" -p:NuGetAudit=false *> (Join-Path $evidence 'cue-tests.log')
$code = $LASTEXITCODE
Set-Content (Join-Path $evidence 'cue-tests-exit.txt') $code
Get-Content (Join-Path $evidence 'cue-tests.log')
exit $code
