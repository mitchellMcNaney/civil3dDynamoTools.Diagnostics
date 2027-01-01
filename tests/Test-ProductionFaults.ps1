<#
.SYNOPSIS
Shows that the tests detect mistakes in the PRODUCTION code, not only in the reference implementation.

.DESCRIPTION
Copies src\CivilDynamoTools.QA.Core into an ignored bin folder, changes one rule in the copy, builds it, and runs the
tests of that area against it. The real source is only read. Build the tests in Release first. Uses no network.

For discovery and assessment, the test that should notice was chosen before the first run. If only others notice, that is reported.

.PARAMETER Area
Arithmetic, Discovery, Assessment, or all of them.

.PARAMETER Only
Runs only the faults whose name contains this text.
#>
[CmdletBinding()]
param([ValidateSet('Arithmetic', 'Discovery', 'Assessment', 'All')][string]$Area = 'All', [string]$Only = '')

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
$arithmeticFaults = @(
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
    @('group: only one direction between classes', $group, 'candidates.Add(Create(values.Largest, all[j].Value.Smallest));', ''),
    @('group: assumed pair decides first', $group, '.OrderByDescending(c => c.Pair.Result.Severity)', '.OrderByDescending(c => c.Kind == Kind.Assumed).ThenByDescending(c => c.Pair.Result.Severity)'),
    @('group: contradiction lost behind a larger difference', $group, 'candidates.Any(c => c.Kind == Kind.Contradiction)', 'result.IsContradiction'),
    @('group: other evidence dropped', $group, 'others.Prepend(deciding)', 'others.Take(0).Prepend(deciding)'),
    @('group: depends on the order of the input', $group, '=> one.Source.CompareTo(other.Source) < 0;', '=> one.Source.CompareTo(other.Source) == int.MaxValue;')
)

$finder = 'Discovery\ComparisonFinder.cs'
$selection = 'Discovery\SelectionRules.cs'
$network = 'Discovery\Network.cs'
$lengths = 'Discovery\ChainLength.cs'
$steps = 'Discovery\UnitSearch.cs'
$hand = 'It_finds_what_was_worked_out_by_hand'
$random = 'Every_random_line_in_one_and_in_two_units'

# The same, followed by the test that should notice.
$discoveryFaults = @(
    @('NO FAULT', $finder, 'public static class ComparisonFinder', 'public static class ComparisonFinder', ''),

    @('start: the original error, any later start counts', $network, 'if (!tree.Reaches(link.Start)) continue;', '', 'Case_41_uses_both_starts'),
    @('start: only the last common start of two sides', $selection, 'if (!isKnown(start, end)) ends.Add(end);', 'if (!isKnown(start, end) && !Enumerable.Range(start + 1, end - start - 1).Any(s => shared[s] is { } later && Bits.Has(later, end))) ends.Add(end);', 'Opposing_sides_are_compared_without'),
    @('start: a point with two ways is skipped', $selection, 'if (network.Leaving(start).Count < 2) continue;', 'if (network.Leaving(start).Count < 3) continue;', $hand),
    @('start: only one more route at each end', $selection, 'foreach (var other in separate.Skip(1))', 'foreach (var other in separate.Skip(1).Take(1))', $random),
    @('start: overlapping subtotals ignored', $selection, 'network.AddLink(pair);', 'network.AddLink(pair); if (pair.One.Length > 1 && pair.Other.Length > 1) continue;', 'Case_41_uses_both_starts'),
    @('start: stops one point too early', $network, 'if (stopWhereAllMeet && point == Farthest && point > start) break;', 'if (stopWhereAllMeet && point >= Farthest - 1 && point > start) break;', $hand),

    @('sides: B is not checked by itself', $steps, 'if (!AddAll(SelectionRules.WithinNetwork(b), disputedToo)) return false;', '', $hand),
    @('sides: opposing sides only with an overall', $selection, 'if (!isKnown(start, end)) ends.Add(end);', 'if (!isKnown(start, end) && (one.Between(start, end) ?? other.Between(start, end)) is not null) ends.Add(end);', 'Opposing_sides_are_compared_without'),
    @('sides: not divided where they meet', $selection, 'if (Bits.Has(throughAnother, end)) continue;', '', $hand),
    @('sides: a label of unknown side is skipped', $steps, 'l.Side == LineSide.Unknown && !IsSettled', 'l.Side == LineSide.Unknown && l.Order < 0 && !IsSettled', $random),
    @('sides: an unresolved one is never looked at again', $steps, '(withoutDispute || disputedToo);', '(withoutDispute || !withoutDispute);', $random),
    # What production did at first. The second one is the same mistake for a label of unknown side.
    @('sides: a known answer about a disputed length settles the side', $steps, '_betweenSides[(pair.Start, pair.End)] = !disputedToo', '_betweenSides[(pair.Start, pair.End)] = !disputedToo || FollowsFromEvaluated(pair)', 'A_known_answer_about_a_disputed_overall'),
    @('sides: a known answer about a disputed length settles an unknown side', $steps, '_singles[pair.One[0]] = !disputedToo', '_singles[pair.One[0]] = !disputedToo || FollowsFromEvaluated(pair)', 'A_known_answer_about_a_disputed_route'),

    @('mixed: skipped if one side is complete', $steps, 'if (withAssumed) return true;', 'if (withAssumed || new[] { a, b }.Any(s => s.ReachableFrom(0) is { } all && Bits.Has(all, s.Points - 1))) return true;', 'Case_52_is_found_by_a_mixed'),
    @('mixed: assumed extents allowed', $steps, 'if (withAssumed) return true;', '', $hand),
    @('mixed: what is not allowed is not mentioned', $steps, 'if (_lengths.Any(l => !l.IsEstablished))', 'if (_lengths.IsEmpty)', $hand),

    @('dispute: the first value is used', $chain, 'if (disputed.Count > 0)', 'if (disputed.Count > 1000)', $hand),
    @('dispute: the value that agrees is used', $chain, 'if (disputed.Count > 0)', 'if (disputed.Count > 0 && Total(first) != Total(second))', $hand),
    @('dispute: not noticed when choosing', $lengths, 'ShowDifferentValues(used),', 'false,', $random),
    @('dispute: other side not noticed for mixed chains', $lengths, 'var isDisputedAcrossSides = ShowDifferentValues(', 'var isDisputedAcrossSides = extent.Key.From < 0 && ShowDifferentValues(', $random),
    @('dispute: unresolved comparisons left out', $steps, '&& CompareChains(withAssumed, disputedToo: true)', '', $hand),
    @('dispute: known results reported as unresolved', $steps, '!disputedToo || !FollowsFromEvaluated(pair)', '!disputedToo || pair.Start >= 0', $random),
    @('dispute: settled by results outside the stretch', $steps, ' && pair.Start <= row.Start && row.End <= pair.End)', ')', $random),

    @('values: a route is preferred for what it shows', $network, 'next.Order > _last[at]!.Order', 'next.Shown.Value.Value > _last[at]!.Shown.Value.Value', 'Other_values_give_the_same_choice'),
    @('values: coarsest precision stands for a length', $lengths, 'used.OrderByDescending(', 'used.OrderBy(', $hand),
    @('values: a difference is dropped if a longer stretch agrees', $finder, 'var comparisons = units.SelectMany(u => u.Comparisons).ToList();', 'var comparisons = units.SelectMany(u => u.Comparisons).ToList(); comparisons.RemoveAll(c => c.Evaluation is ArithmeticResult { Difference: > 0 } && comparisons.Any(o => o.Evaluation is ArithmeticResult { Difference: 0 } && line.PositionOf(o.Start) <= line.PositionOf(c.Start) && line.PositionOf(o.End) >= line.PositionOf(c.End) && o != c));', 'Errors_that_cancel_show'),

    @('assumed: established labels not searched first', $steps, 'FindEstablished() => Find(withAssumed: false)', 'FindEstablished() => true', 'Removing_every_assumed_label'),
    @('assumed: disputes an established label', $lengths, 'side.Any(l => l.IsEstablished) ? side.Where', 'side.Any(l => l.Index < 0) ? side.Where', 'Adding_assumed_labels_leaves'),
    @('assumed: used although an established route exists', $network, '(last.IsEstablished ? 0 : Assumed)', '(last.IsEstablished ? 0 : 0)', 'No_more_is_assumed_than_necessary'),
    @('assumed: disputed labels used without need', $network, '(_network.NeedsChoice(last) ? Disputed : 0)', '(_network.NeedsChoice(last) ? 0 : 0)', 'No_more_is_called_disputed_than_necessary'),

    @('evidence: repeated records count as independent', 'Lines\DimensionedLine.cs', 'accepted.Add(versions[0]);', 'accepted.AddRange(records);', 'Labels_supplied_twice'),
    @('evidence: equal labels count as separate lengths', $lengths, 'extent.GroupBy(l => l.Dimension.Side)', 'extent.GroupBy(l => l.Index)', $hand),
    @('evidence: units combined', $finder, 'labels.GroupBy(l => l.Value.Unit)', 'labels.GroupBy(l => LengthUnit.Feet)', $hand),
    @('evidence: a gap of 0.001 is bridged', $lengths, 'line.PositionOf(ends.First), line', 'Math.Max(0, Enumerable.Range(0, line.PositionOf(ends.First) + 1).First(i => line.Points[line.PositionOf(ends.First)].Station - line.Points[i].Station < 0.002)), line', 'Chains_do_not_continue_across_a_gap'),

    @('report: direct comparisons only of the first two labels', $steps, 'var routes = labels.Select(', 'var routes = labels.Take(2).Select(', $hand),
    @('report: labels of unknown extent not mentioned', $finder, 'Where(s => !usable.Contains(s))', 'Where(s => usable.Count < 0)', $hand),
    @('report: relationships that need subtraction not mentioned', $steps, 'if (relations.CountStartingWith(columns) < group.IndependentLoops)', 'if (group.IndependentLoops < 0)', $hand),
    @('report: a label in a loop is said to have nothing to compare with', 'Discovery\LabelLoops.cs', '(earliest[here.Point] > number[before] ?', '(earliest[here.Point] >= number[before] ?', $hand),
    @('report: a limit is not mentioned', $finder, 'if (!isComplete)', 'if (!isComplete && units.Count < 0)', 'Every_possible_place_to_stop'),
    @('report: assumed labels use up the limit first', $finder, '&& units.All(u => u.FindEstablished())
            && units.All(u => u.FindAssumed())', '&& units.All(u => u.FindAssumed())
            && units.All(u => u.FindEstablished())', 'Removing_every_assumed_label'),
    @('report: depends on the direction of the line', $finder, 'if (first.CompareTo(last) > 0)', 'if (first.CompareTo(last) > 1000000)', 'Direction_in_which_the_line_is_supplied')
)

$coverage = 'Assessment\CoverageRules.cs'
$grouping = 'Assessment\IssueGrouping.cs'
$locations = 'Assessment\ReviewLocations.cs'
$reviewer = 'Assessment\LineReviewer.cs'
$judged = 'It_judges_the_line_as_worked_out'
$stopped = 'Every_possible_place_to_stop'

$assessmentFaults = @(
    @('NO FAULT', $reviewer, 'public static class LineReviewer', 'public static class LineReviewer', ''),

    @('coverage: a limit is not mentioned', $coverage, '.Concat(search.Limitations)', '.Concat(search.Limitations.Where(l => l.Kind != CoverageLimitationKind.ResourceLimit))', $stopped),
    @('coverage: reasons are made up although the search stopped', $coverage, 'if (search.IsComplete)', 'if (labels.Length > 0)', $stopped),
    @('coverage: unusable annotations not mentioned', $coverage, 'in line.UnusableAnnotations.Select(', 'in line.UnusableAnnotations.Take(0).Select(', $judged),
    @('coverage: conflicting records not mentioned', $coverage, 'in line.ConflictingRecords)', 'in line.ConflictingRecords.Take(0))', $judged),
    @('coverage: unknown extents not mentioned', $coverage, 'yield return new CoverageLimitation(CoverageLimitationKind.UnknownExtent, [dimension.Source]);', 'continue;', $judged),
    @('coverage: (P) values not mentioned', $coverage, 'else if (dimension.Measured is null && ', 'else if (dimension.Measured is null && line.Points.IsEmpty && ', $judged),
    @('coverage: an assumed label stands for a (P) value', $coverage, 'Measured: not null, Extent: SpanExtent { IsEstablished: true }', 'Measured: not null, Extent: SpanExtent', $judged),
    @('coverage: two units not mentioned', $coverage, 'labels.DistinctBy(l => l.Value.Unit).Count() > 1', 'labels.DistinctBy(l => l.Value.Unit).Count() > 2', $judged),
    @('coverage: a stretch without a label not mentioned', $coverage, '(covering += change[i]) == 0', '(covering += change[i]) < 0', $judged),
    @('coverage: an annotation is mentioned twice', $coverage, '.Select(u => u.Source).Distinct()', '.Select(u => u.Source)', 'An_annotation_that_is_unusable'),
    @('coverage: a missing part not mentioned', $coverage, 'if (!hasParts) continue;', 'continue;', $judged),
    @('coverage: labels with the same end count as overlapping', $coverage, 'leftOver[j].To <= leftOver[i].To) continue;', 'leftOver[j].To < leftOver[i].To) continue;', 'Every_small_layout'),
    @('coverage: a run of overlaps is divided', $coverage, 'groups.Join(i, j);', '', 'Overlapping_labels_give_one_reason'),
    @('coverage: unresolved comparisons not mentioned', $coverage, '.Concat(Unresolved(search))', '', $judged),
    @('coverage: the same choice is mentioned twice', $coverage, '.Distinct(new SameSources())', '', 'Every_crowded_line'),
    @('coverage: warnings are no difference', $coverage, 'evaluated.Any(c => c.Evaluation is ArithmeticResult { Difference: > 0 })', 'evaluated.Any(c => c.Evaluation is ArithmeticResult { Severity: Severity.High })', $judged),
    @('coverage: points exactly at the distance are not close', $coverage, '<= settings.ClosePointDistance', '< settings.ClosePointDistance', 'Points_exactly_at'),
    @('coverage: the distance for close points is ignored', $coverage, '<= settings.ClosePointDistance', '<= 0.05', 'Another_distance'),
    @('coverage: a distance for close points that makes no sense', 'Assessment\ReviewSettings.cs', '!(closePointDistance >= 0 && double.IsFinite(closePointDistance))', 'closePointDistance < 0', 'A_distance_that_makes'),

    @('reasons: only one unresolved comparison is named', $coverage, '.Concat(Unresolved(search))', '.Concat(Unresolved(search).Take(1))', 'On_every_line'),
    @('reasons: only one mixed comparison is named', 'Discovery\UnitSearch.cs', 'if (relations.Contains(row.One, row.Other)) continue;', 'if (notAllowed.Count > 0 || relations.Contains(row.One, row.Other)) continue;', 'On_every_line'),

    @('assumed: completes the coverage of a label', $coverage, '&& !inSafe.Contains(d.Source))', '&& inSafe.Count < 0)', $judged),
    @('assumed: completes the coverage of a stretch', $coverage, '|| StretchesWithout(line, established).Count > StretchesWithout(line, labels).Count', '', 'Every_crowded_line'),
    @('assumed: completes the relationship of other labels', $coverage, '|| (!EveryRelationshipIsChecked(established, safe) && EveryRelationshipIsChecked(labels, evaluated))', '', 'An_assumed_link_between'),
    @('assumed: a few of them are not mentioned', $coverage, 'evaluated.Any(c => Issue.BasisOf(c) == IssueBasis.Assumption),', 'evaluated.All(c => Issue.BasisOf(c) == IssueBasis.Assumption),', $judged),
    @('assumed: joins established issues', $grouping, '.ToLookup(f => Issue.BasisOf(f.Comparison));', '.ToLookup(f => IssueBasis.Established);', $judged),
    @('assumed: related issues not mentioned', $grouping, 'established.Where(related.Contains)', 'established.Where(i => related.Count < 0)', 'Case_71_keeps_both'),
    @('assumed: an agreement rules out a location', $locations, ' && Issue.BasisOf(c) == IssueBasis.Established)', ')', 'Removing_every_assumed_label'),
    @('assumed: explains an established dispute', $reviewer, 'established.GetValueOrDefault(s) ?? (Issue.BasisOf(c) == IssueBasis.Assumption ? assumed.GetValueOrDefault(s) : null)', 'assumed.GetValueOrDefault(s) ?? established.GetValueOrDefault(s)', 'Removing_every_assumed_label'),

    @('pass: the missing check of consistency is not mentioned', 'Results\LineAssessment.cs', 'reservations.Add(LineReservation.ConsistencyNotChecked);', 'if (reservations.Count > 0) reservations.Add(LineReservation.ConsistencyNotChecked);', $judged),

    @('issues: a shared label does not connect', $grouping, 'groups.Join(i, usedBy[label.Source]);', 'groups.Of(i);', $judged),
    @('issues: not in order of severity', $grouping, '.OrderByDescending(i => i.Issue.Severity)', '.OrderBy(i => i.Issue.Severity)', 'Issues_are_in_order'),
    @('issues: assumptions come first', $grouping, '.ThenBy(i => i.Issue.Basis)', '.ThenByDescending(i => i.Issue.Basis)', 'Issues_are_in_order'),
    @('issues: start with the most serious comparison', $grouping, 'failing.OrderBy(f => f.End - f.Start)', 'failing.OrderByDescending(f => f.Severity).ThenBy(f => f.End - f.Start)', 'Every_random_line'),
    @('issues: depend on the direction of the line', $reviewer, 'line = line.InFixedDirection();', '', 'Direction_in_which_the_line_is_supplied'),
    @('identity: depends on severity', 'Results\LineReview.cs', 'new ComparisonIdentity(lineId, KindOf(comparison),', 'new ComparisonIdentity(lineId, comparison.Evaluation is ArithmeticResult { Difference: 0 } ? ComparisonKind.Chain : KindOf(comparison),', 'Correcting_a_label_changes_no_identity'),

    @('location: disturbs what agrees', $locations, 'corrections.Keys.Where(source => !_inAgreement.Contains(source))', 'corrections.Keys', 'Every_small_layout'),
    @('location: needs two different corrections', $locations, ' && value == c.Value)', ')', $judged),
    @('location: explains only a part of the issue', $locations, 'others.TryGetValue(c.Key, out var value) && value == c.Value', '!others.TryGetValue(c.Key, out var value) || value == c.Value', $judged),
    @('location: corrected in the wrong direction', $locations, 'Shown(label) - excess', 'Shown(label) + excess', $judged),
    @('location: a negative length', $locations, '.Where(c => c.Value >= 0)', '.Where(c => c.Value != 0.123m)', 'A_label_is_not_suggested_if'),
    @('location: one of several equal labels', $locations, 'if (own.Count() == 1) corrections.Add(own.Single().Source', 'corrections.Add(own.First().Source', 'In_a_group_only'),
    @('location: although only a warning', $grouping, 'group.Any(f => f.Severity == Severity.High) ? locations.For(comparisons) : []', 'locations.For(comparisons)', $judged),
    @('location: although the search stopped', $locations, 'if (!search.IsComplete) return [];', '', $stopped)
)

$runs = @()
if ($Area -in 'Arithmetic', 'All') { $runs += , @('Arithmetic', $arithmeticFaults, 'FullyQualifiedName~Tests.Arithmetic') }
# Leaves out what measures time, and the longest test, which repeats every layout for each of its labels.
if ($Area -in 'Discovery', 'All') { $runs += , @('Discovery', $discoveryFaults, 'FullyQualifiedName~Tests.Discovery&FullyQualifiedName!~Performance&FullyQualifiedName!~A_hundredth') }

if ($Area -in 'Assessment', 'All') { $runs += , @('Assessment', $assessmentFaults, 'FullyQualifiedName~Tests.Assessment&FullyQualifiedName!~Performance') }

if (Test-Path $work) { Remove-Item $work -Recurse -Force }
$copy = Join-Path $work 'source'
$run = Join-Path $work 'run'
New-Item -ItemType Directory -Force $copy, $run | Out-Null
Copy-Item "$source\*" $copy -Recurse
Copy-Item "$tests\*" $run -Recurse

$missed = 0
$byOthers = 0
$ran = 0
try {
    foreach ($group in $runs) {
        $areaName, $faults, $filter = $group
        foreach ($fault in $faults) {
            $name, $file, $old, $new, $detector = $fault
            if ($name -ne 'NO FAULT' -and $name -notlike "*$Only*") { continue }
            $path = Join-Path $copy $file
            $original = [IO.File]::ReadAllText($path)
            $text = $original.Replace("`r`n", "`n")
            $old = $old.Replace("`r`n", "`n")
            if (($text.Length - $text.Replace($old, '').Length) -ne $old.Length) { throw "$name`: the text to change does not occur exactly once." }

            [IO.File]::WriteAllText($path, $text.Replace($old, $new))
            # --no-restore uses the copied restore result, so nothing is looked up or downloaded.
            $build = dotnet build $copy -c Release --no-restore --no-incremental -nologo
            if ($LASTEXITCODE -ne 0) { throw "$name`: does not build.`n$($build -join "`n")" }
            Copy-Item (Join-Path $copy "bin\Release\net10.0\$library") $run -Force
            [IO.File]::WriteAllText($path, $original)

            # With an expected test: that one and the fast ones first, and all of them only if it notices nothing.
            $filters = if ($detector) { "$filter&(Category!=Exhaustive|FullyQualifiedName~$detector)", $filter } else { , $filter }
            foreach ($current in $filters) {
                # Failed tests are also written to the error stream, which would stop the script.
                $output = & {
                    $ErrorActionPreference = 'Continue'
                    dotnet test (Join-Path $run 'CivilDynamoTools.QA.Core.Tests.dll') --filter $current --blame-hang-timeout 300s --results-directory (Join-Path $work 'results') 2>$null
                }
                $failed = $LASTEXITCODE -ne 0
                # The console breaks long lines anywhere, so remove all spaces before looking for names.
                $found = [regex]::Matches((($output -join '') -replace '\s', ''), "Tests\.$areaName\.(\w+?)Tests\.(\w+)")
                if ($found | Where-Object { $detector -and $_.Groups[2].Value.StartsWith($detector) }) { break }
            }
            $names = @($found | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
            # A run that breaks down without a failed test is not a detection.
            if ($failed -and $names.Count -eq 0) { throw "$name`: the tests did not run.`n$($output -join "`n")" }

            $ran++
            $expected = $name -ne 'NO FAULT'
            $result = if ($failed) { 'caught by ' + ($names -join ', ') } else { 'all tests pass' }
            $mark = if ($failed -eq $expected) { 'ok   ' } else { 'WRONG' }
            if ($failed -ne $expected) { $missed++ }
            elseif ($detector -and -not ($found | Where-Object { $_.Groups[2].Value.StartsWith($detector) })) {
                $byOthers++
                $mark = 'OTHER'
                $result += ", but not by $detector"
            }
            Write-Output "$mark $areaName, $name`: $result"
        }
    }
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Output "$ran runs, $missed wrong, $byOthers caught only by a test that was not expected to."
# Without this, the exit code would be that of the last test run, which is supposed to fail.
exit [int]($missed -gt 0)
