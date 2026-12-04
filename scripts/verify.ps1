[CmdletBinding()]
param(
    [string]$StrokeTable,
    [string]$OutputDirectory = (Join-Path ([IO.Path]::GetTempPath()) ("neo-verify-" + [Guid]::NewGuid().ToString("N"))),
    [switch]$BuildOnly
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$outputPath = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $outputPath) {
    throw "Choose a new output directory: $outputPath"
}
$source = '--download'
if ($StrokeTable) { $source = (Resolve-Path -LiteralPath $StrokeTable).Path }
$revision = & git -C $repo rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw "Could not identify the source commit." }
$sourceChanges = @(& git -C $repo status --porcelain)
if ($LASTEXITCODE -ne 0) { throw "Could not identify working tree changes." }

$buildLines = & python (Join-Path $repo 'native/build.py') $source --output-dir $outputPath
if ($LASTEXITCODE -ne 0) { throw "Native build failed (exit $LASTEXITCODE)." }
$buildLines | Write-Output
$binary = [string]($buildLines | Select-Object -Last 1)
if (!(Test-Path -LiteralPath $binary -PathType Leaf)) { throw "Build did not produce an EXE." }

$manifest = Join-Path $outputPath 'build-provenance.json'
[ordered]@{
    Commit = $revision
    WorkingTreeChanges = $sourceChanges
    Dictionary = ($buildLines | Where-Object { $_ -match '^Verified dictionary Git blob:' })
    LanguageModel = ($buildLines | Where-Object { $_ -match '^Language model SHA-256:' })
    Executable = $binary
    SHA256 = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
} | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding utf8
Write-Output "Build provenance: $manifest"
if ($BuildOnly) { return }

$report = Join-Path $outputPath 'native-self-test.txt'
$test = Start-Process -FilePath $binary -ArgumentList @('--self-test', ('"' + $report + '"')) -WindowStyle Hidden -Wait -PassThru
if (Test-Path -LiteralPath $report -PathType Leaf) {
    Get-Content -LiteralPath $report -Encoding utf8 | Select-Object -Last 5
}
if ($test.ExitCode -ne 0 -or !(Test-Path -LiteralPath $report -PathType Leaf) -or
    (Get-Content -LiteralPath $report -Encoding utf8 -Tail 1) -ne 'PASS') {
    throw "Native self-test failed (exit $($test.ExitCode)). Report: $report"
}

if (Test-Path -LiteralPath (Join-Path $repo 'test-prototype.cjs') -PathType Leaf) {
    & node (Join-Path $repo 'test-prototype.cjs')
    if ($LASTEXITCODE -ne 0) { throw "HTML prototype regression failed (exit $LASTEXITCODE)." }
}
Write-Output "Verification output: $outputPath"
