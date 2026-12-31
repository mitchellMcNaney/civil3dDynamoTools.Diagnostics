using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.ReferenceCases;

/// <summary>
/// Checks that the reference data is complete, well formed and copied without mistakes. A pass here says
/// NOTHING about whether any engine gives these results: there is no engine yet.
/// </summary>
/// <remarks>
/// The sums below check numbers that were written by hand against the labels that the same case names. They
/// never supply an expected result, and nothing here looks for comparisons that a case left out.
/// </remarks>
public class ReferenceCaseDataTests
{
    public static TheoryData<string> Ids => [.. Cases.All.Select(c => c.Id)];

    private static ReferenceCase Get(string id) => Cases.All.Single(c => c.Id == id);

    private static string[] Keys(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static CaseLabel[] LabelsOf(ReferenceCase c, string route) =>
        [.. Keys(route).Select(key => c.Labels.First(label => label.Key == key))];

    // Completeness

    [Fact(Skip = "Not implemented. Choosing the comparisons is Milestone 1 step 5 and needs approval first.")]
    public void The_engine_gives_the_expected_results() => throw new NotImplementedException();

    [Fact]
    public void All_68_numbers_are_present_once_and_match_the_document()
    {
        var ids = Cases.All.Select(c => c.Id).ToList();
        Assert.Equal(101, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 68), ids.Select(id => int.Parse(id.TrimEnd('a', 'b', 'c', 'd', 'e', 'f'))).Distinct());

        var documented = Regex.Matches(File.ReadAllText(DocumentPath()), @"^\| (\d+[a-f]?) \|", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value);
        Assert.Equal(documented, ids);
    }

    private static string DocumentPath([CallerFilePath] string thisFile = "") => Path.GetFullPath(
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "..", "docs", "milestone-1-reference-cases.md"));

    // Input: this uses the implemented models

    [Theory]
    [MemberData(nameof(Ids))]
    public void The_input_is_a_valid_line_and_repeated_records_are_handled(string id)
    {
        var c = Get(id);
        var line = c.ToLine();

        // Without this, a mistyped second label would silently become a repeated record.
        var sharedKeys = c.Labels.GroupBy(label => label.Key).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.Equal(sharedKeys, Keys(c.RepeatedSources).Concat(Keys(c.ConflictingSources)));

        Assert.Equal(Keys(c.RepeatedSources).Select(CaseLabel.SourceOf), [.. line.RepeatedSources]);
        Assert.Equal(Keys(c.ConflictingSources).Select(CaseLabel.SourceOf), [.. line.ConflictingRecords.Select(r => r.Source)]);
        Assert.Equal(
            c.Labels.Select(label => label.Key).Distinct().Except(Keys(c.ConflictingSources)).Order(StringComparer.Ordinal),
            line.Dimensions.Select(d => d.Source.ObjectId));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Displayed_text_becomes_the_exact_value_and_precision(string id) =>
        Assert.All(Get(id).Labels, label =>
        {
            var dimension = label.ToDimension();
            var displayed = dimension.Measured?.Displayed ?? dimension.Platted!;
            Assert.Equal(label.Shown, displayed.OriginalText);
            Assert.Equal(label.Shown,
                displayed.Value.ToString("F" + displayed.DecimalPlaces, System.Globalization.CultureInfo.InvariantCulture));
        });

    [Fact]
    public void Case_36_gives_the_same_line_in_all_5040_input_orders()
    {
        var c = Get("36");
        var expected = c.ToLine().Dimensions.ToList();
        var orders = 0;
        foreach (var order in Orders([.. c.Labels]))
        {
            Assert.Equal(expected, c.ToLine(order).Dimensions.ToList());
            orders++;
        }
        Assert.Equal(5040, orders);
    }

    private static IEnumerable<IEnumerable<CaseLabel>> Orders(List<CaseLabel> labels) =>
        labels.Count == 0
            ? [[]]
            : labels.SelectMany(first => Orders([.. labels.Where(l => l != first)]).Select(rest => rest.Prepend(first)));

    [Fact]
    public void Case_34_is_case_4_read_from_the_other_end()
    {
        var original = Get("4").ToLine();
        var reversed = Get("34").ToLine();

        Assert.Equal(original.Reversed().Points.Select(p => p.Id), reversed.Points.Select(p => p.Id));
        Assert.Equal(original.Dimensions.ToList(), reversed.Dimensions.ToList());
    }

    // Expected results: written consistently

    [Theory]
    [MemberData(nameof(Ids))]
    public void Every_label_is_accounted_for_exactly_once(string id)
    {
        var c = Get(id);
        var compared = c.Comparisons.SelectMany(x => x.Routes).SelectMany(Keys).ToHashSet();
        var unresolved = c.Unresolved.SelectMany(x => x.Routes.SelectMany(Keys).Concat(Keys(x.Disputed))).ToHashSet();
        var notChecked = Keys(c.Unchecked).ToHashSet();
        var usable = c.Labels.Select(label => label.Key).Except(Keys(c.ConflictingSources)).ToHashSet();

        Assert.Empty(notChecked.Intersect(compared.Union(unresolved)));
        Assert.Equal(usable.Order(), compared.Union(unresolved).Union(notChecked).Order());
        Assert.All(
            c.Limitations.Select(l => l.Labels).Append(c.Duplicates).Append(c.SuggestedReview ?? "").SelectMany(Keys),
            key => Assert.Contains(key, c.Labels.Select(label => label.Key)));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Hand_written_totals_differences_and_limits_match_the_labels_named(string id) =>
        Assert.All(Get(id).Comparisons, x =>
        {
            var routes = x.Routes.Select(route => LabelsOf(Get(id), route)).ToList();

            Assert.Equal(routes.Select(route => route.Sum(label => label.Value)), x.Totals);
            // In a group, the difference and the limit belong to the pair named.
            Assert.Equal(routes.Count > 2, x.DecidingPair is not null);
            var pair = x.DecidingPair is null
                ? routes
                : [.. Keys(x.DecidingPair).Select(key => LabelsOf(Get(id), key))];
            Assert.Equal(2, pair.Count);
            Assert.Equal(
                Math.Abs(pair[0].Sum(label => label.Value) - pair[1].Sum(label => label.Value)), x.Difference);
            Assert.Equal(pair.SelectMany(route => route).Sum(label => 0.5m * Unit(label.DecimalPlaces)), x.Limit);

            // The meaning of the words, as written in the design.
            var outcome = x.Difference == 0 ? ArithmeticOutcome.Agrees
                : x.Difference < x.Limit ? ArithmeticOutcome.CompatibleWithRounding
                : x.Difference == x.Limit ? ArithmeticOutcome.MidpointUncertain
                : ArithmeticOutcome.NotExplainedByRounding;
            Assert.Equal(outcome, x.Outcome);
        });

    private static decimal Unit(int decimalPlaces) => new(1, 0, 0, false, (byte)decimalPlaces);

    [Theory]
    [MemberData(nameof(Ids))]
    public void Labels_that_show_the_same_extent_are_expected_to_be_compared(string id)
    {
        var c = Get(id);
        var sameExtent = c.Labels
            .Where(l => !l.ExtentUnknown && !l.PlattedOnly && !Keys(c.ConflictingSources).Contains(l.Key))
            .DistinctBy(l => l.Key)
            .GroupBy(l => (l.From, l.To, l.Unit))
            .Where(g => g.Count() > 1);

        // Established labels as one group. An assumed one is compared with each of the others.
        Assert.All(sameExtent, group =>
        {
            var established = group.Where(l => l.Status == ExtentStatus.Established).Select(l => l.Key).Order().ToList();
            if (established.Count > 1)
                Assert.Contains(c.Comparisons, x => x.Routes.Order().SequenceEqual(established));
            Assert.All(group.Where(l => l.Status == ExtentStatus.Assumed), assumed =>
                Assert.All(group.Where(l => l != assumed), other => Assert.Contains(c.Comparisons, x =>
                    x.Routes.Order().SequenceEqual(new[] { assumed.Key, other.Key }.Order()))));
        });
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void The_result_models_accept_the_expected_results_and_derive_the_same_trust(string id)
    {
        var c = Get(id);
        var line = c.ToLine();
        Route[] RoutesOf(int start, string[] routes) => [.. routes.Select(route => Route.Create(
            line, CaseLabel.PointOf(start), Keys(route).Select(key => line.Dimensions.Single(d => d.Source.ObjectId == key))))];

        // Case 34 runs from P4 to P0, so its routes start at the other end and list their labels in reverse.
        if (id == "34") line = line.Reversed();

        foreach (var x in c.Comparisons)
        {
            var comparison = Comparison.Create(RoutesOf(x.Start, x.Routes),
                new ArithmeticResult(x.Difference, x.Limit, x.Outcome, x.Severity, x.Contradiction,
                    severityLimitedByAssumption: x.Outcome == ArithmeticOutcome.NotExplainedByRounding && x.Severity == Severity.Warning));

            Assert.Equal(CaseLabel.PointOf(x.End), comparison.End);
            Assert.Equal(x.Mixed, comparison.IsMixed);
            Assert.Equal(x.Confidence, comparison.Confidence);
            Assert.Equal(x.Blockers, comparison.AdjustmentBlockers);
        }

        foreach (var x in c.Unresolved)
        {
            var comparison = Comparison.Create(RoutesOf(x.Start, x.Routes),
                new UnresolvedResult(Keys(x.Disputed).Select(CaseLabel.SourceOf)));

            Assert.Equal(CaseLabel.PointOf(x.End), comparison.End);
            Assert.Equal(x.Mixed, comparison.IsMixed);
            var usesAssumed = x.Routes.SelectMany(route => LabelsOf(c, route)).Any(l => l.Status == ExtentStatus.Assumed);
            Assert.Equal(AdjustmentBlockers.Unresolved | (usesAssumed ? AdjustmentBlockers.AssumedExtent : 0), comparison.AdjustmentBlockers);
        }

        static PointPair Pair((int One, int Other) p) => new(CaseLabel.PointOf(p.One), CaseLabel.PointOf(p.Other));
        var assessment = new LineAssessment(
            c.Coverage,
            c.Differences,
            c.ReliesOnAssumedExtents,
            c.Limitations.Select(l => new CoverageLimitation(
                l.Kind, Keys(l.Labels).Select(CaseLabel.SourceOf), l.Stretch is { } s ? Pair(s) : null)),
            c.ClosePoints.Select(Pair));

        // The current model knows nothing about consistency, so on these lines it would allow a pass.
        if (c.Consistency is null or { Status: LineConsistency.Possible })
            Assert.Equal(c.AgreesWithoutReservation, assessment.AgreesWithoutReservation);
        else
            Assert.False(c.AgreesWithoutReservation);
        Assert.Equal(FalsePassesOfTheCurrentModel.Contains(id), assessment.AgreesWithoutReservation && !c.AgreesWithoutReservation);
    }

    /// <summary>
    /// Cases that must not pass, but would if only the current <see cref="LineAssessment"/> decided. Step 6B
    /// has to empty this list.
    /// </summary>
    private static readonly string[] FalsePassesOfTheCurrentModel = ["59a", "59b", "59c", "59d", "63b"];

    // Expected consistency (step 6B): only the hand-written proofs are checked. Nothing here searches for one.

    [Fact]
    public void Every_case_that_passes_has_a_proof_that_its_labels_can_all_be_right() =>
        Assert.All(Cases.All.Where(c => c.AgreesWithoutReservation),
            c => Assert.Equal(LineConsistency.Possible, c.Consistency?.Status));

    [Theory]
    [MemberData(nameof(Ids))]
    public void Consistency_proofs_hold(string id)
    {
        var c = Get(id);
        var measured = c.Labels.Where(l => !l.ExtentUnknown && !l.PlattedOnly).DistinctBy(l => l.Key).ToList();
        var established = measured.Where(l => l.Status == ExtentStatus.Established).ToList();

        if (c.Consistency is not null) Check(c.Consistency, established);
        if (c.ConsistencyWithAssumed is not null) Check(c.ConsistencyWithAssumed, measured);

        void Check(ExpectedConsistency expected, List<CaseLabel> labels)
        {
            Assert.Equal(expected.Status != LineConsistency.Impossible, expected.Witness.Length > 0);
            Assert.Equal(expected.Status != LineConsistency.Possible, expected.Conflicts.Length > 0);

            if (expected.Witness.Length > 0)
            {
                // Points in the order of the line, each at a later position than the one before.
                var at = c.Points.Select((p, i) => (p.Number, Position: expected.Witness[i])).ToDictionary(p => p.Number, p => p.Position);
                Assert.Equal(c.Points.Length, expected.Witness.Length);
                Assert.All(expected.Witness.Zip(expected.Witness.Skip(1)), pair => Assert.True(pair.First < pair.Second));
                Assert.All(labels, label =>
                {
                    var length = Math.Abs(at[label.To] - at[label.From]);
                    var error = Math.Abs(length - label.Value);
                    var half = 0.5m * Unit(label.DecimalPlaces);
                    Assert.True(expected.Status == LineConsistency.Possible ? error < half : error <= half, label.Key);
                    if (expected.PossibleIfHalfToEven)
                        Assert.Equal(label.Value, Math.Round(length, label.DecimalPlaces, MidpointRounding.ToEven));
                });
            }

            foreach (var conflict in expected.Conflicts)
            {
                var needs = Keys(conflict.Needs).Select(key => labels.Single(l => l.Key == key)).ToList();
                var allows = Keys(conflict.Allows).Select(key => labels.Single(l => l.Key == key)).ToList();

                // Each stretch between neighbors must be covered by the second set at least as often as by the first.
                var spare = Enumerable.Range(0, c.Points.Length - 1).Select(stretch =>
                    allows.Count(l => l.From <= stretch && stretch < l.To) - needs.Count(l => l.From <= stretch && stretch < l.To)).ToList();
                Assert.All(spare, count => Assert.True(count >= 0));

                var excess = needs.Sum(l => l.Value) - allows.Sum(l => l.Value);
                var limit = needs.Concat(allows).Sum(l => 0.5m * Unit(l.DecimalPlaces));
                if (expected.Status == LineConsistency.MidpointDependent)
                {
                    Assert.Equal(limit, excess);
                    // An odd last digit never comes from rounding a midpoint to even.
                    var allEven = needs.Concat(allows).All(l => (int)(l.Shown[^1] - '0') % 2 == 0);
                    Assert.Equal(expected.PossibleIfHalfToEven, allEven);
                }
                else
                {
                    // At the limit it is still impossible if the second set covers more, because every stretch has a length.
                    Assert.True(excess > limit || (excess == limit && spare.Any(count => count > 0)));
                }
            }

            // Separate conflicts share no label.
            var used = expected.Conflicts.SelectMany(x => Keys(x.Needs).Concat(Keys(x.Allows))).ToList();
            Assert.Equal(used.Count, used.Distinct().Count());
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void The_line_result_fits_its_comparisons(string id)
    {
        var c = Get(id);

        Assert.Equal(c.Comparisons.Length == 0, c.Coverage == EvaluationCoverage.None);
        Assert.Equal(c.Comparisons.Any(x => x.Difference != 0), c.Differences == DifferenceStatus.Found);
        Assert.Equal(c.Comparisons.Any(x => x.Confidence == RelationshipConfidence.Low), c.ReliesOnAssumedExtents);
        Assert.Equal(c.Unresolved.Length > 0, c.Limitations.Any(l => l.Kind == CoverageLimitationKind.UnresolvedComparison));
        if (c.Coverage == EvaluationCoverage.Full)
            Assert.Empty(Keys(c.Unchecked));
        if (c.SuggestedReview is not null)
            Assert.Contains(c.Comparisons, x => x.Severity == Severity.High);
        Assert.False(string.IsNullOrWhiteSpace(c.Why));
    }

    [Fact]
    public void Cases_that_must_match_another_case_expect_the_same_results()
    {
        var pairs = Cases.All.Where(c => c.SameResultAs is not null).ToList();

        Assert.Equal(["34", "35", "36", "66"], pairs.Select(c => c.Id));
        Assert.All(pairs, c =>
        {
            var other = Get(c.SameResultAs!);
            Assert.Same(other.Comparisons, c.Comparisons);
            Assert.Equal((other.Coverage, other.Differences), (c.Coverage, c.Differences));
        });
    }

    [Fact]
    public void Open_questions_stay_visible() =>
        Assert.Empty(Cases.All.Where(c => c.OpenQuestion is not null).Select(c => c.Id));

    [Fact]
    public void Full_coverage_never_rests_on_an_assumed_extent() =>
        // Without its assumed labels, every established label is still compared.
        Assert.All(Cases.All.Where(c => c.Coverage == EvaluationCoverage.Full), c =>
        {
            var safe = c.Comparisons.Where(x => x.Confidence == RelationshipConfidence.Normal).SelectMany(x => x.Routes).SelectMany(Keys).ToHashSet();
            Assert.All(c.Labels.Where(l => l.Status == ExtentStatus.Established && !l.PlattedOnly), l => Assert.Contains(l.Key, safe));
        });
}
