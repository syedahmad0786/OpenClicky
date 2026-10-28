param([string]$FixtureRoot = (Join-Path $PSScriptRoot '../media-verification/fixtures'))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
dotnet run --no-restore --project (Join-Path $root 'tests/OpenClicky.MeetingMedia.Smoke') -c Release -- $FixtureRoot
exit $LASTEXITCODE
