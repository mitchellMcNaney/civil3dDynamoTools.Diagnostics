<#
.SYNOPSIS
Shows that the tests detect mistakes in the PRODUCTION arithmetic, not only in the reference implementation.

.DESCRIPTION
Copies src\CivilDynamoTools.QA.Core into an ignored bin folder, changes one rule in the copy, builds it, and runs the
arithmetic tests against it. The real source is only read. Build the tests in Release first. Uses no network.

.PARAMETER Only
Runs only the faults whose name contains this text.
#>
[CmdletBinding()]
param([string]$Only = '')

$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$source = Join-Path (Split-Path $PSScriptRoot -Parent) 'src\CivilDynamoTools.QA.Core'
$bin = Join-Path $PSScriptRoot 'CivilDynamoTools.QA.Core.Tests\bin'
$tests = Join-Path $bin 'Release\net10.0'
$work = Join-Path $bin 'faults'
$library = 'CivilDynamoTools.QA.Core.dll'
if (-not (Test-Path (Join-Path $tests 'CivilDynamoTools.QA.Core.Tests.dll'))) { throw 'Build the tests in Release first.' }

$chain = 'Arithmetic\ComparisonArithmetic.cs'
$group = 'Arithmetic\SameExtentArithmetic.cs'
$rounding = 'Arithmetic\Rounding.cs'
$rules = 'Results\Comparison.cs'

# Name, file, text that occurs exactly once, replacement.
$faults = @(
    # Unchanged code must pass, or every result below would mean nothing.
    @('NO FAULT', $rounding, 'internal static class Rounding', 'internal static class Rounding'),

    @('limit: one decimal place too large', $rounding, '(byte)(decimalPlaces + 1)', '(byte)decimalPlaces'),
    @('limit: a whole last place instead of half', $rounding, 'new(5, 0, 0, isNegative: false, (byte)(decimalPlaces + 1))', 'new(1, 0, 0, isNegative: false, (byte)decimalPlaces)'),
    @('limit: only the first route', $chain, 'lengths.Sum(length =>', 'lengths.Take(first.Dimensions.Length).Sum(length =>'),
    @('limit: only the second label of a pair', $group, 'Rounding.HalfOfLastPlace(one.DecimalPlaces) + Rounding', 'Rounding.HalfOfLastPlace(other.DecimalPlaces) + Rounding'),
    @('limit: a very small tolerance', $rounding, '.CompareTo(limit) switch', '.CompareTo(limit + 0.000000001m) switch'),
    @('limit: exactly at it counts as compatible', $rounding, '0 => ArithmeticOutcome.MidpointUncertain', '0 => ArithmeticOutcome.CompatibleWithRounding'),
    @('limit: exactly at it counts as not explained', $rounding, '0 => ArithmeticOutcome.MidpointUncertain', '0 => ArithmeticOutcome.NotExplainedByRounding'),
    @('difference: sign reversed for chains', $chain, 'Total(first) - Total(second)', 'Total(second) - Total(first)'),
    @('difference: sign reversed for pairs', $group, 'one.Value - other.Value', 'other.Value - one.Value'),
    @('difference: negative ones always compatible', $rounding, 'Math.Abs(signedDifference).CompareTo', 'signedDifference.CompareTo'),
    @('difference: very small ones ignored', $chain, 'var signedDifference = Total(first) - Total(second);', 'var signedDifference = Total(first) - Total(second); if (Math.Abs(signedDifference) < 0.0001m) signedDifference = 0;'),
    @('totals: rounded to two decimals', $chain, 'route.Dimensions.Sum(d => ValueOf(d).Value)', 'Math.Round(route.Dimensions.Sum(d => ValueOf(d).Value), 2)'),
    @('totals: binary floating point', $chain, 'route.Dimensions.Sum(d => ValueOf(d).Value)', '(decimal)route.Dimensions.Sum(d => (double)ValueOf(d).Value)'),

    @('severity: contradiction not recognized', $group, 'isEstablished && signedDifference != 0 && one', 'isEstablished && signedDifference > 1_000_000 && one'),
    @('severity: different precision is a contradiction', $group, 'signedDifference != 0 && one.DecimalPlaces == other.DecimalPlaces;', 'signedDifference != 0;'),
    @('severity: assumed labels can contradict', $group, 'isEstablished && signedDifference != 0', 'signedDifference != 0'),
    @('severity: chain not limited by an assumed extent', $chain, '&& !lengths.All(length => IsEstablished(length.Used))', '&& lengths.Count == 0'),
    @('severity: chain limited without an assumed extent', $chain, '&& !lengths.All(length => IsEstablished(length.Used))', ''),
    @('severity: pair not limited by an assumed extent', $group, 'ArithmeticOutcome.NotExplainedByRounding && !isEstablished;', 'ArithmeticOutcome.NotExplainedByRounding && signedDifference == 0;'),
    @('severity: different precision of equal values not mentioned', $group, 'Severity.None : Severity.Informational', 'Severity.None : Severity.None'),
    @('confidence: an assumed label weakens a contradiction', $rules, '? deciding.ReliesOnAssumedExtent ?', '? !Dimensions.All(IsEstablished) ?'),

    @('evidence: coarsest precision counts', $chain, 'OnOwnSide.Max(', 'OnOwnSide.Min('),
    @('evidence: only the supplied precision counts', $chain, 'OnOwnSide.Max(d => ValueOf(d).DecimalPlaces)', 'ValueOf(Used).DecimalPlaces'),
    @('evidence: other labels not named', $chain, 'Where(s => !inUse.Contains(s))', 'Where(s => inUse.Count == 0)'),
    @('evidence: one length on both routes', $rules, 'if (hasChain && dimensions.DistinctBy', 'if (hasChain && dimensions.Count == 0 && dimensions.DistinctBy'),
    @('evidence: assumed replaces established', $chain, 'if (!established.IsEmpty && !IsEstablished(used))', 'if (!established.IsEmpty && used is null)'),
    @('dispute: ignored', $chain, 'if (disputed.Count > 0)', 'if (disputed.Count > 1000)'),
    @('dispute: other side ignored for mixed chains', $chain, 'isMixed ? length.OnAnySide : length.OnOwnSide', 'length.OnOwnSide'),
    @('dispute: other side counts for one side', $chain, 'isMixed ? length.OnAnySide : length.OnOwnSide', 'length.OnAnySide'),
    @('dispute: assumed disputes established', $chain, 'OnOwnSide = established.IsEmpty ?', 'OnOwnSide = established.Length >= 0 ?'),
    @('dispute: other units dispute', $chain, 'measured.Displayed.Unit == ValueOf(used).Unit', 'measured.Displayed.DecimalPlaces >= 0'),

    @('group: precision ignored', $group, '(ComparisonArithmetic.ValueOf(label).DecimalPlaces, ', '(0, '),
    @('group: assumed and established not separated', $group, 'DecimalPlaces, ComparisonArithmetic.IsEstablished(label))', 'DecimalPlaces, true)'),
    @('group: only one direction between classes', $group, 'candidates.Add(Create(all[i].Largest, all[j].Smallest));', ''),
    @('group: assumed pair decides first', $group, '.OrderByDescending(c => c.Pair.Result.Severity)', '.OrderByDescending(c => c.Kind == Kind.Assumed).ThenByDescending(c => c.Pair.Result.Severity)'),
    @('group: contradiction lost behind a larger difference', $group, 'candidates.Any(c => c.Kind == Kind.Contradiction)', 'result.IsContradiction'),
    @('group: other evidence dropped', $group, 'others.Prepend(deciding)', 'others.Take(0).Prepend(deciding)'),
    @('group: depends on the order of the input', $group, '=> one.Source.CompareTo(other.Source) < 0;', '=> one.Source.CompareTo(other.Source) == int.MaxValue;')
)

if (Test-Path $work) { Remove-Item $work -Recurse -Force }
$copy = Join-Path $work 'source'
$run = Join-Path $work 'run'
New-Item -ItemType Directory -Force $copy, $run | Out-Null
Copy-Item "$source\*" $copy -Recurse
Copy-Item "$tests\*" $run -Recurse

$missed = 0
$ran = 0
try {
    foreach ($fault in $faults) {
        $name, $file, $old, $new = $fault
        if ($name -ne 'NO FAULT' -and $name -notlike "*$Only*") { continue }
        $path = Join-Path $copy $file
        $original = [IO.File]::ReadAllText($path)
        if (($original.Length - $original.Replace($old, '').Length) -ne $old.Length) { throw "$name`: the text to change does not occur exactly once." }

        [IO.File]::WriteAllText($path, $original.Replace($old, $new))
        # --no-restore uses the copied restore result, so nothing is looked up or downloaded.
        $build = dotnet build $copy -c Release --no-restore --no-incremental -nologo
        if ($LASTEXITCODE -ne 0) { throw "$name`: does not build.`n$($build -join "`n")" }
        Copy-Item (Join-Path $copy "bin\Release\net10.0\$library") $run -Force
        [IO.File]::WriteAllText($path, $original)

        # Failed tests are also written to the error stream, which would stop the script.
        $output = & {
            $ErrorActionPreference = 'Continue'
            dotnet test (Join-Path $run 'CivilDynamoTools.QA.Core.Tests.dll') --filter 'FullyQualifiedName~Tests.Arithmetic' --blame-hang-timeout 300s --results-directory (Join-Path $work 'results') 2>$null
        }
        $failed = $LASTEXITCODE -ne 0
        # The console breaks long lines anywhere, so remove all spaces before looking for names.
        $names = @([regex]::Matches((($output -join '') -replace '\s', ''), 'Tests\.Arithmetic\.(\w+?)Tests\.') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
        # A run that breaks down without a failed test is not a detection.
        if ($failed -and $names.Count -eq 0) { throw "$name`: the tests did not run.`n$($output -join "`n")" }

        $ran++
        $expected = $name -ne 'NO FAULT'
        if ($failed -ne $expected) { $missed++ }
        $result = if ($failed) { 'caught by ' + ($names -join ', ') } else { 'all tests pass' }
        $mark = if ($failed -eq $expected) { 'ok   ' } else { 'WRONG' }
        Write-Output "$mark $name`: $result"
    }
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Output "$ran runs, $missed wrong."
if ($missed -gt 0) { exit 1 }
