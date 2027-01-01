using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Discovery;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using static CivilDynamoTools.QA.Core.Results.CoverageLimitationKind;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>
/// The reference names every unresolved comparison and every mixed one that is not allowed. Production leaves out those that
/// follow from others. That may only shorten the list: whoever acts on what is named must be done.
/// </summary>
public class ReasonsAreEnoughTests
{
    private static readonly ReferenceEngine Reference = new();

    private static string[] Named(LineReview review, CoverageLimitationKind kind) =>
        [.. review.Assessment.Limitations.Where(l => l.Kind == kind).Select(l => string.Join(" ", l.Sources.Select(s => s.ObjectId)))];

    private static string[] NamedByReference(TestLine line, CoverageLimitationKind kind) =>
        [.. Reference.Assess(Reference.Analyze(line.ToLine())).Reasons.Where(r => r.Kind == kind).Select(r => string.Join(" ", r.Sources.Select(s => s.ObjectId)))];

    [Fact]
    public void Of_two_assumed_labels_that_would_do_one_is_named()
    {
        // The overall needs 1-2, which only assumed labels show: one of side B, and one whose side is unknown.
        var line = new TestLine([.. At(0, 50, 110)],
            [A(0, 1, "50.00"), B(1, 2, "60.00").Assumed(), new CaseLabel("U1-2", LineSide.Unknown, 1, 2, "60.00").Assumed(), new CaseLabel("U0-2", LineSide.Unknown, 0, 2, "110.00")]);
        string[] both = ["A0-1 B1-2 U0-2", "A0-1 U0-2 U1-2"];
        Assert.Equal(both, NamedByReference(line, MixedNeedsEstablishedExtents).Order(StringComparer.Ordinal));

        var review = LineReviewer.Review(line.ToLine());
        Assert.Contains(Assert.Single(Named(review, MixedNeedsEstablishedExtents)), both);
        // The other one is not hidden: it is compared with the one named, and that is marked as relying on an assumption.
        var agreement = Assert.Single(review.Agreements);
        Assert.Equal(["B1-2", "U1-2"], agreement.Dimensions.Select(d => d.Source.ObjectId).Order(StringComparer.Ordinal));
        Assert.Equal(IssueBasis.Assumption, Issue.BasisOf(agreement));

        // Establishing either of them is enough.
        foreach (var key in new[] { "B1-2", "U1-2" })
            Assert.Equal(EvaluationCoverage.Full, LineReviewer.Review(Establish(line, [key]).ToLine()).Assessment.Coverage);
    }

    [Fact]
    public void A_dispute_that_is_not_named_as_a_reason_is_an_issue()
    {
        // Two overalls on side A, and two different values for 1-2. Side A alone needs a choice only between its overalls.
        var line = new TestLine([.. At(0, 50, 110)],
            [A(0, 1, "50.00"), A(1, 2, "60.00"), new CaseLabel("U1-2", LineSide.Unknown, 1, 2, "60.01"), A(0, 2, "110.03"), A(0, 2, "110.05", "A0-2b")]);
        Assert.Contains("A0-2 A0-2b A1-2 U1-2", NamedByReference(line, UnresolvedComparison));

        var review = LineReviewer.Review(line.ToLine());
        Assert.Equal(["A0-2 A0-2b"], Named(review, UnresolvedComparison));
        Assert.Equal(["A0-2 A0-2b", "A1-2 U1-2"], review.Issues.Select(i => string.Join(" ", i.Comparisons.SelectMany(c => c.Dimensions).Select(d => d.Source.ObjectId).Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal));

        Assert.Empty(Named(LineReviewer.Review(Settle(line, ["A0-2"]).ToLine()), UnresolvedComparison));
    }

    /// <summary>
    /// The correction of the reference: it called 0-2 and 1-3 labels that do not fit, and 1-2 a missing part of 0-2, because no
    /// evaluated comparison uses them. But 0-1 and 1-3 add up to the same as 0-2 and 2-3. Only the choice for 2-3 is open.
    /// </summary>
    [Fact]
    public void Labels_that_only_wait_for_a_choice_do_fit()
    {
        var line = new TestLine([.. At(0, 50, 110, 185)],
            [A(0, 1, "50.00"), A(1, 3, "135.00"), A(0, 2, "110.00"), A(2, 3, "75.00"), A(2, 3, "75.05", "A2-3b")]);
        string[] expected = ["UnresolvedComparison: A2-3 A2-3b"];
        Assert.Equal(expected, Reference.Assess(Reference.Analyze(line.ToLine())).Reasons.Select(r => $"{r.Kind}: {string.Join(" ", r.Sources.Select(s => s.ObjectId))}"));
        Assert.Equal(expected, LineReviewer.Review(line.ToLine()).Assessment.Limitations.Select(l => $"{l.Kind}: {string.Join(" ", l.Sources.Select(s => s.ObjectId))}"));
    }

    private static TestLine Establish(TestLine line, IReadOnlyCollection<string> keys) =>
        line with { Labels = [.. line.Labels.Select(l => keys.Contains(l.Key) && l.Status == ExtentStatus.Assumed ? l with { Status = ExtentStatus.Established } : l)] };

    /// <summary>Gives one value to all labels on the extents of these.</summary>
    private static TestLine Settle(TestLine line, IReadOnlyCollection<string> keys)
    {
        static (int, int, LengthUnit) Extent(CaseLabel l) => (Math.Min(l.From, l.To), Math.Max(l.From, l.To), l.Unit);
        var values = line.Labels.Where(l => keys.Contains(l.Key)).GroupBy(Extent).ToDictionary(g => g.Key, g => g.First().Shown);
        return line with { Labels = [.. line.Labels.Select(l => values.TryGetValue(Extent(l), out var value) ? l with { Shown = value } : l)] };
    }

    [Fact]
    [Trait("Category", "Exhaustive")]
    public void On_every_line() => TestLine.AssertNone(
        [
            .. Cases.All.Select(c => ($"Case {c.Id}", TestLine.Of(c))),
            .. Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Seed {seed}", Layouts.Random(seed).Line)),
            .. Enumerable.Range(0, Layouts.CrowdedCount).Select(seed => ($"Crowded, seed {seed}", Layouts.Crowded(seed))),
        ], testLine =>
        {
            var line = testLine.ToLine();
            var review = LineReviewer.Review(line);
            var analysis = Reference.Analyze(line);
            HashSet<SourceId> Of(CoverageLimitationKind kind) => [.. review.Assessment.Limitations.Where(l => l.Kind == kind).SelectMany(l => l.Sources)];
            HashSet<string> Keys(CoverageLimitationKind kind) => [.. Of(kind).Select(s => s.ObjectId)];

            // Every label concerned can be seen, and why.
            var contradictions = review.Issues.SelectMany(i => i.Comparisons).Where(c => c.Routes.All(r => r.Dimensions.Length == 1)).SelectMany(c => c.Dimensions).Select(d => d.Source);
            if (analysis.Unresolved.SelectMany(p => p.Disputed).Select(l => l.Source).Except(Of(UnresolvedComparison)).Except(contradictions).Any())
                return "a disputed label is in no reason and in no contradiction";
            var compared = review.Issues.SelectMany(i => i.Comparisons).Concat(review.Agreements).Concat(review.Unresolved.Select(u => u.Comparison)).SelectMany(c => c.Dimensions).Select(d => d.Source);
            if (analysis.Labels.Where(l => !l.Established).Select(l => l.Source).Except(review.Assessment.Limitations.SelectMany(l => l.Sources)).Except(compared).Any())
                return "an assumed label is in no reason and in no comparison";

            // What is left out follows from what is listed.
            if (Of(MixedNeedsEstablishedExtents).Count > 0 && !EveryMixedOneFollows(line, review, analysis)) return "a mixed comparison that is not named does not follow from the others";

            // Doing what is named is enough.
            if (Named(LineReviewer.Review(Establish(testLine, Keys(MixedNeedsEstablishedExtents)).ToLine()), MixedNeedsEstablishedExtents).Length > 0)
                return "a mixed comparison needs another extent that was not named";
            return Named(LineReviewer.Review(Settle(testLine, Keys(UnresolvedComparison)).ToLine()), UnresolvedComparison).Length > 0
                ? "a comparison stays unresolved because of something that was not named" : null;
        });

    private static bool EveryMixedOneFollows(DimensionedLine line, LineReview review, Analysis analysis)
    {
        // As physical lengths, because any label of one side and extent may stand for the others.
        var labels = analysis.Labels.ToDictionary(l => l.Source);
        string Lengths(IEnumerable<SourceId> sources) => string.Join(" ", sources.Select(s => labels[s]).Select(l => $"{l.Side}{l.From}-{l.To}{l.Unit}").Order(StringComparer.Ordinal));

        var known = new RowSpan();
        foreach (var pair in analysis.Evaluated.Concat(analysis.Unresolved)) known.Add(pair.Row);
        foreach (var named in review.Assessment.Limitations.Where(l => l.Kind == MixedNeedsEstablishedExtents))
            known.Add(analysis.Ineligible.First(p => new PointPair(line.Points[p.Start].Id, line.Points[p.End].Id) == named.Stretch && Lengths(p.Labels.Select(l => l.Source)) == Lengths(named.Sources)).Row);
        return analysis.Ineligible.All(p => known.Contains(p.Row));
    }
}
