using CivilDynamoTools.QA.Core.Arithmetic;
using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>
/// The result of production for the whole line: against every hand-worked case, and on small lines worked out here.
/// </summary>
public class HandCaseReviewTests
{
    public static TheoryData<string> Ids => [.. Cases.All.Select(c => c.Id)];

    public static TheoryData<string> IdsWithAnotherList => [.. Cases.All.Where(c => c.EquivalentList is not null).Select(c => c.Id)];

    private static ReferenceCase Get(string id) => Cases.All.Single(c => c.Id == id);

    private static List<string> Keys(string text) => [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];

    private static List<string> Names(IEnumerable<SourceId> sources) => [.. sources.Select(s => s.ObjectId).Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void It_judges_the_line_as_worked_out_by_hand(string id) => Check(Get(id), Get(id).Comparisons, LineReviewer.Review(Get(id).ToLine()));

    /// <summary>The document says that another list is just as valid. Then the line must be judged in the same way.</summary>
    [Theory]
    [MemberData(nameof(IdsWithAnotherList))]
    public void It_judges_the_line_in_the_same_way_with_the_other_list(string id)
    {
        var line = Get(id).ToLine();
        Check(Get(id), Get(id).EquivalentList!, LineReviewer.Review(line, SearchWith(line, Get(id).EquivalentList!)));
    }

    [Fact]
    public void Cases_49_69_and_71_are_checked_with_both_lists() => Assert.Superset(
        new HashSet<string> { "49", "69", "71" }, Cases.All.Where(c => c.EquivalentList is not null).Select(c => c.Id).ToHashSet());

    /// <summary>The comparisons written in the case, instead of those that the finder would choose.</summary>
    private static ComparisonSearch SearchWith(DimensionedLine line, ExpectedComparison[] list)
    {
        var found = ComparisonFinder.Find(line);
        return new ComparisonSearch(
            list.Select(x => ComparisonArithmetic.Evaluate(line, HandCaseCheck.RoutesOf(line, x.Start, x.End, x.Routes)))
                .Concat(found.Comparisons.Where(c => c.Evaluation is UnresolvedResult)),
            found.NotCompared, found.NotUsable, found.Limitations);
    }

    private static void Check(ReferenceCase c, ExpectedComparison[] list, LineReview review)
    {
        static PointPair Stretch((int One, int Other) s) => new(CaseLabel.PointOf(s.One), CaseLabel.PointOf(s.Other));
        var assessment = review.Assessment;
        Assert.Equal((c.Coverage, c.Differences, c.ReliesOnAssumedExtents),
            (assessment.Coverage, assessment.Differences, assessment.ReliesOnAssumedExtents));
        Assert.Equal(c.ClosePoints.Select(Stretch).ToHashSet(), assessment.ClosePoints.ToHashSet());

        foreach (var x in c.Limitations)
        {
            var given = assessment.Limitations.Where(l => l.Kind == x.Kind && (x.Stretch is not { } s || l.Stretch == Stretch(s))).ToList();
            // One reason for all labels named, or one for each. The document names no label where one is missing.
            Assert.True(x.Labels.Length == 0 ? given.Count > 0
                : given.Any(l => Names(l.Sources).SequenceEqual(Keys(x.Labels))) || Keys(x.Labels).All(key => given.Any(l => Names(l.Sources).SequenceEqual([key]))),
                $"{x.Kind} {x.Labels}");
        }

        // Nothing passes before step 6B.
        Assert.False(assessment.AgreesWithoutReservation);
        Assert.Contains(LineReservation.ConsistencyNotChecked, assessment.Reservations);

        if (c.Issues is not null) Assert.Equal(c.Issues, review.Issues.Length);
        if (c.SuggestedReview is not null) Assert.Equal(Keys(c.SuggestedReview), Names(review.Issues.SelectMany(i => i.SuggestedReviewLocations)));
        // Two equally valid lists can differ in this (case 64a). That is why it is not the severity of the line.
        Assert.Equal(list.Any(x => x.Severity == Severity.High), review.Issues.Any(i => i.Severity == Severity.High));
        Assert.Equal(c.Comparisons.Length == 0, review.HighestListedSeverity is null);

        static List<string> Disputed(Comparison comparison) => Names(((UnresolvedResult)comparison.Evaluation).DisputedSources);
        Assert.Equal(c.Unresolved.Select(x => string.Join(" ", Keys(x.Disputed))).Order(StringComparer.Ordinal),
            review.Unresolved.Select(u => string.Join(" ", Disputed(u.Comparison))).Order(StringComparer.Ordinal));
        // The reason is an issue that compares the disputed labels with each other.
        Assert.All(review.Unresolved, u => Assert.All(u.BecauseOf, issue => Assert.Contains(issue.Comparisons, x =>
            x.Routes.All(r => r.Dimensions.Length == 1) && x.Dimensions.Count(d => Disputed(u.Comparison).Contains(d.Source.ObjectId)) > 1)));
    }

    // Issues

    /// <summary>"Stretch, severity, basis, number of comparisons: locations; related to", in the order of the result.</summary>
    private static string[] Describe(LineReview review) => [.. review.Issues.Select(i =>
        $"{i.Identity.First.Ends.First}-{i.Identity.First.Ends.Second}, {i.Severity}, {i.Basis}, {i.Comparisons.Length}: {string.Join(" ", Names(i.SuggestedReviewLocations))}"
        + (i.Related.IsEmpty ? "" : $"; related to {string.Join(" ", i.Related.Select(r => $"{r.Identity.First.Ends.First}-{r.Identity.First.Ends.Second}"))}"))];

    private static LineReview Review(double[] stations, params CaseLabel[] labels) =>
        LineReviewer.Review(new TestLine([.. At(stations)], [.. labels]).ToLine());

    [Fact]
    public void Case_69_keeps_its_review_location_with_either_route()
    {
        var line = Get("69").ToLine();
        LineReview With(ExpectedComparison[] list) => LineReviewer.Review(line, SearchWith(line, list));

        // The chain against A shares nothing with the contradiction. Against the unknown side, it does.
        string[] against_A = ["P0-P3, High, Established, 1: B0-3b", "P0-P3, Warning, Assumption, 1: "];
        string[] against_U = ["P0-P3, High, Established, 1: B0-3b", "P0-P3, Warning, Assumption, 1: ; related to P0-P3"];
        Assert.Equal(against_A, Describe(With(Get("69").Comparisons)));
        Assert.Equal(against_U, Describe(With(Get("69").EquivalentList!)));
        Assert.Contains(Describe(LineReviewer.Review(line)), new[] { against_A, against_U });
    }

    [Fact]
    public void Case_71_keeps_both_issues_and_their_locations_with_either_route()
    {
        var line = Get("71").ToLine();
        LineReview With(ExpectedComparison[] list) => LineReviewer.Review(line, SearchWith(line, list));
        string[] expected =
        [
            "P0-P1, High, Established, 1: A0-1 B0-1", "P1-P2, High, Established, 1: A1-2 B1-2",
            "P0-P2, Warning, Assumption, 1: ; related to P0-P1 P1-P2",
        ];
        Assert.Equal(expected, Describe(LineReviewer.Review(line)));
        Assert.Equal(expected, Describe(With(Get("71").Comparisons)));
        Assert.Equal(expected, Describe(With(Get("71").EquivalentList!)));
        // Without the assumed label there are more established comparisons to choose from, but the same issues.
        Assert.Equal(expected[..2], Describe(LineReviewer.Review((TestLine.Of(Get("71")) with { Labels = [.. Get("71").Labels[..4]] }).ToLine())));
    }

    [Fact]
    public void A_rounding_warning_can_suppress_a_location() =>
        // Accepted for step 6, and to be looked at again with step 6B. Lots 225.02, A's overall 225.01, B's overall 225.11.
        Assert.Equal(["P0-P4, High, Established, 2: "], Describe(Review([0, 50, 110, 185, 225],
            [.. Lots("50.00", "60.01", "75.01", "40.00"), A(0, 4, "225.01"), B(0, 4, "225.11")])));

    [Fact]
    public void Issues_are_in_order_of_severity_then_of_place_and_established_ones_come_first() =>
        Assert.Equal(
            [
                "P2-P3, High, Established, 1: A2-3 B2-3", "P3-P4, High, Established, 1: A3-4 B3-4",
                // 30.0 and 30.01 are a Warning. So is 30.5 on the same extent, because it relies on an assumption.
                "P0-P1, Warning, Established, 1: ", "P0-P1, Warning, Assumption, 1: ; related to P0-P1",
                "P1-P2, Warning, Assumption, 1: ",
            ],
            Describe(Review([0, 30, 60, 90, 120],
                A(3, 4, "30.00"), B(3, 4, "30.01"), A(2, 3, "30.00"), B(2, 3, "30.05"),
                A(1, 2, "30.00"), B(1, 2, "30.01").Assumed(),
                A(0, 1, "30.0"), B(0, 1, "30.01"), new CaseLabel("Z0-1", LineSide.Unknown, 0, 1, "30.5").Assumed())));

    [Fact]
    public void A_label_is_not_suggested_if_it_would_have_to_become_negative() =>
        // 25.00 against 11.00. A 0-1 would have to show -9.00. The other lot could be 6.00, and the overall 25.00.
        Assert.Equal(["P0-P2, High, Established, 1: A1-2 B0-2"], Describe(Review([0, 5, 25], A(0, 1, "5.00"), A(1, 2, "20.00"), B(0, 2, "11.00"))));

    [Fact]
    public void In_a_group_only_the_label_that_differs_from_all_others_is_suggested()
    {
        Assert.Equal(["P0-P1, High, Established, 1: B0-1"], Describe(Review([0, 60], A(0, 1, "60.01"), A(0, 1, "60.01", "A2"), B(0, 1, "60.02"))));
        Assert.Equal(["P0-P1, High, Established, 1: "], Describe(Review([0, 60], A(0, 1, "60.01"), A(0, 1, "60.03", "A2"), B(0, 1, "60.02"))));
    }

    [Fact]
    public void Correcting_a_label_changes_no_identity()
    {
        // A contradiction on 0-1, and side A against B's overall. Each goes from agreement over a Warning to High.
        static ComparisonIdentity[] Identities(string lot, string overall)
        {
            var review = Review([0, 50, 110], A(0, 1, "50.00"), B(0, 1, lot), A(1, 2, "60.00"), B(0, 2, overall));
            return [.. review.Issues.SelectMany(i => i.Comparisons).Concat(review.Agreements)
                .Select(c => ComparisonIdentity.Of(review.LineId, c)).OrderBy(i => i.Kind).ThenBy(i => i.Ends.Second)];
        }
        var agreed = Identities("50.00", "110.00");
        Assert.Equal([ComparisonKind.SameExtent, ComparisonKind.Chain], agreed.Select(i => i.Kind));
        Assert.Equal(agreed, Identities("50.00", "110.01"));
        Assert.Equal(agreed, Identities("50.00", "110.50"));

        // A dispute can change which route the overall is compared with, so this looks only at the contradiction itself.
        static ComparisonIdentity OnFirst(string lot) => Assert.Single(Identities(lot, "110.00"), i => i.Kind == ComparisonKind.SameExtent);
        Assert.Equal(agreed[0], OnFirst("50.01"));
        Assert.Equal(agreed[0], OnFirst("50.50"));
    }

    // Reasons

    /// <summary>"Kind stretch: labels", in the order of the result.</summary>
    private static string[] Reasons(LineReview review) => [.. review.Assessment.Limitations.Select(l =>
        $"{l.Kind}{(l.Stretch is { } s ? $" {s.First}-{s.Second}" : "")}: {string.Join(" ", l.Sources.Select(x => x.ObjectId))}")];

    [Fact]
    public void A_missing_part_is_told_apart_from_a_stretch_without_any_label() =>
        // B spans 1-2, but no lot does. Nothing at all spans 3-4.
        Assert.Equal(
            [
                "StretchNotDimensioned P1-P2: B0-3", "StretchNotDimensioned P3-P4: ",
                "NothingToCompareWith: A0-1", "NothingToCompareWith: A2-3", "NothingToCompareWith: B0-3",
            ],
            Reasons(Review([0, 10, 20, 30, 40], A(0, 1, "10.00"), A(2, 3, "10.00"), B(0, 3, "30.00"))));

    [Fact]
    public void Overlapping_labels_give_one_reason_for_each_run()
    {
        // 1-3 overlaps with 0-2 and with 2-4, which only meet. 5-7 and 6-8 are another run.
        var reasons = Reasons(Review([0, 10, 20, 30, 40, 50, 60, 70, 80],
            A(0, 2, "20.00"), B(1, 3, "20.00"), A(2, 4, "20.00"), A(5, 7, "20.00"), B(6, 8, "20.00")));
        Assert.Equal(["LabelsDoNotFitTogether P1-P3: A0-2 A2-4 B1-3", "LabelsDoNotFitTogether P6-P7: A5-7 B6-8"],
            reasons.Where(r => r.StartsWith("LabelsDoNotFit", StringComparison.Ordinal)));
        Assert.Contains("StretchNotDimensioned P4-P5: ", reasons);
    }

    [Fact]
    public void An_annotation_that_is_unusable_for_two_reasons_is_mentioned_once()
    {
        var line = Get("73").ToLine();
        var source = Assert.Single(line.UnusableAnnotations).Source;
        var twice = DimensionedLine.Create(line.Id, line.Points, line.Dimensions,
            [new UnusableAnnotation(source, UnusableReason.TextNotUnderstood), new UnusableAnnotation(source, UnusableReason.AmbiguousValues)]);
        Assert.Equal(["UnusableAnnotation: A-unreadable"], Reasons(LineReviewer.Review(twice)));
    }

    [Fact]
    public void A_platted_value_needs_an_established_measured_one_on_the_same_extent()
    {
        var platted = A(0, 1, "10.02", "P") with { PlattedOnly = true };
        Assert.Equal(EvaluationCoverage.Full, Review([0, 10], A(0, 1, "10.00"), B(0, 1, "10.00"), platted).Assessment.Coverage);
        // The same with an assumed label.
        Assert.Equal(["PlattedValueOnly P0-P2: B0-2"], Reasons(LineReviewer.Review(Get("72").ToLine())));
    }

    [Fact]
    public void An_assumed_link_between_labels_that_are_all_compared_is_named()
    {
        // Case 58: A and B agree on all four extents, but how the extents relate needs subtraction. The assumed 0-1 makes it an
        // addition: with 1-2 it gives 0-2, and with 1-3 it gives 0-3. Then only the established labels alone show what it was needed for.
        double[] stations = [0, 50, 110.006, 185.006];
        Assert.Equal(["NeedsSubtraction: A0-2 A0-3 A1-2 A1-3 B0-2 B0-3 B1-2 B1-3"], Reasons(Review(stations, Get("58").Labels)));
        Assert.Equal(["AssumedExtent: X"], Reasons(Review(stations, [.. Get("58").Labels, A(0, 1, "50.00", "X").Assumed()])));
    }

    [Fact]
    public void A_line_without_labels_was_not_checked()
    {
        var review = Review([0, 10, 20]);
        Assert.Equal((EvaluationCoverage.None, DifferenceStatus.NotTested), (review.Assessment.Coverage, review.Assessment.Differences));
        Assert.Null(review.HighestListedSeverity);
        Assert.Equal(["StretchNotDimensioned P0-P1: ", "StretchNotDimensioned P1-P2: "], Reasons(review));
    }
}
