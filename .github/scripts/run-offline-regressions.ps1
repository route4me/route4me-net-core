$ErrorActionPreference = 'Stop'
# Inspect dotnet's exit code after retaining its TRX counts, including failed runs.
$PSNativeCommandUseErrorActionPreference = $false

$cohorts = @(Get-Content -LiteralPath '.github/offline-regressions.json' -Raw | ConvertFrom-Json)
$results = New-Item -ItemType Directory -Path 'TestResults/offline' -Force
$summary = Join-Path $results.FullName 'summary.md'
Set-Content -LiteralPath $summary -Value @(
    '### Offline regressions'
    ''
    '| Fixture or case | Expected | Reported | Passed | Status |'
    '| --- | ---: | ---: | ---: | --- |'
)

function Invoke-OfflineCases($project, $filter, $label, $expected, $method) {
    $trx = Join-Path $results.FullName "$label.trx"
    dotnet test $project --configuration Release --no-build --no-restore --filter $filter `
        --logger "trx;LogFileName=$label.trx" --results-directory $results.FullName
    $exitCode = $LASTEXITCODE
    if (-not (Test-Path -LiteralPath $trx -PathType Leaf)) {
        Add-Content -LiteralPath $summary -Value "| $label | $expected | 0 | 0 | Missing TRX |"
        throw "No TRX for $label (dotnet exit $exitCode)."
    }

    [xml]$run = Get-Content -LiteralPath $trx -Raw
    $cases = @($run.SelectNodes("/*[local-name()='TestRun']/*[local-name()='Results']/*[local-name()='UnitTestResult']"))
    $passed = @($cases | Where-Object outcome -eq 'Passed').Count
    $uniqueNames = @($cases | ForEach-Object { $_.testName } | Sort-Object -Unique).Count
    $counts = $run.TestRun.ResultSummary.Counters
    $ok = $exitCode -eq 0 -and $cases.Count -eq $expected -and $passed -eq $expected -and
        $uniqueNames -eq $expected -and [int]$counts.total -eq $expected -and
        [int]$counts.executed -eq $expected -and [int]$counts.passed -eq $expected
    if ($method -and ($cases.Count -ne 1 -or $cases[0].testName -cne $method)) { $ok = $false }

    $status = if ($ok) { 'Passed' } else { 'Failed' }
    Add-Content -LiteralPath $summary -Value "| $label | $expected | $($cases.Count) | $passed | $status |"
    if (-not $ok) { throw "$label expected $expected distinct passing cases (dotnet exit $exitCode)." }
}

$fixtures = @{}
$active = @(foreach ($cohort in $cohorts) {
    $fixture = $cohort.fixture
    if ($fixture -notmatch '^\w+(\.\w+)+$' -or $fixtures.ContainsKey($fixture)) {
        throw "Invalid or duplicate fixture '$fixture'."
    }
    $fixtures[$fixture] = $true
    if ($cohort.expected -isnot [long] -and $cohort.expected -isnot [int]) { throw "Invalid case count for $fixture." }
    if ($cohort.expected -lt 1) { throw "Empty cohort $fixture." }
    if ($cohort.PSObject.Properties['methods']) {
        $methods = @($cohort.methods)
        if ($methods.Count -ne $cohort.expected -or
            @($methods | Sort-Object -Unique).Count -ne $methods.Count -or
            @($methods | Where-Object { $_ -notmatch '^\w+$' }).Count -gt 0) {
            throw "Invalid exact method list for $fixture."
        }
    }
    $source = "route4me-csharp-sdk/$($cohort.project)/$($cohort.source)"
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        if ($cohort.pendingPR) {
            # Only skip a pending fixture if it has never appeared in this checkout's ancestry.
            $history = git log -1 --format=%H HEAD -- $source
            if ($LASTEXITCODE -ne 0) { throw "Could not read fixture history for $source." }
            if (-not $history) {
                Add-Content -LiteralPath $summary -Value "| $fixture | $($cohort.expected) | — | — | Awaiting PR #$($cohort.pendingPR) |"
                continue
            }
        }
        throw "Missing declared fixture $source."
    }
    $cohort
})
if ($active.Count -eq 0) { throw 'The offline plan has no active cohorts.' }

foreach ($name in @($active.project | Sort-Object -Unique)) {
    $project = "route4me-csharp-sdk/$name/$name.csproj"
    dotnet build $project --configuration Release
    if ($LASTEXITCODE -ne 0) { throw "Build failed for $project." }
}

$failures = @()
foreach ($cohort in $active) {
    $fixture = $cohort.fixture
    $project = "route4me-csharp-sdk/$($cohort.project)/$($cohort.project).csproj"
    if ($cohort.methods) {
        # NUnit Explicit tests require an exact individual selection.
        foreach ($method in $cohort.methods) {
            try { Invoke-OfflineCases $project "FullyQualifiedName=$fixture.$method" "$fixture.$method" 1 $method }
            catch { $failures += $_.Exception.Message }
        }
    }
    else {
        try { Invoke-OfflineCases $project "FullyQualifiedName~$fixture." $fixture $cohort.expected $null }
        catch { $failures += $_.Exception.Message }
    }
}
if ($failures.Count) { throw ($failures -join [Environment]::NewLine) }
