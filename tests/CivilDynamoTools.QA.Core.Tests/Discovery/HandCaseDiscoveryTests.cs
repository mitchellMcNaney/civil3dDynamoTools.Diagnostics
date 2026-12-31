using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>
/// The production finder against every hand-worked case. It chooses the comparisons and evaluates them, so this is the
/// first test that goes from the labels to the expected comparisons without help.
/// </summary>
/// <remarks>Coverage, consistency and grouping of the line are not checked here. They are step 6.</remarks>
public class HandCaseDiscoveryTests
{
    public static TheoryData<string> Ids => [.. Cases.All.Select(c => c.Id)];

    private static string[] Keys(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    [Theory]
    [MemberData(nameof(Ids))]
    public void It_finds_what_was_worked_out_by_hand(string id)
    {
        var c = Cases.All.Single(x => x.Id == id);
        var line = c.ToLine();
        var search = ComparisonFinder.Find(line);
        Dimension Get(string key) => line.Dimensions.Single(d => d.Source.ObjectId == key);
        string Routes(string[] routes) => Findings.RoutesByPlace(routes.Select(r => Keys(r).Select(Get)));

        // Nothing false, nothing lost in any stretch, and the right labels reported as unchecked.
        Assert.Null(DiscoveryCheck.Problem(line));

        var rest = search.Comparisons.ToList();
        var mayDiffer = 0;
        foreach (var x in c.Comparisons)
        {
            if (x.Choice == Choice.OrEquivalent)
            {
                mayDiffer++;
                continue;
            }

            // Written as pairs in the document. Production keeps labels of one extent together if one is assumed.
            var labels = x.Routes.Select(Keys).ToList();
            var isPart = labels.All(l => l.Length == 1) && x.Confidence == RelationshipConfidence.Low;
            var found = isPart
                ? search.Comparisons.Single(f => Findings.ReliesOnAssumed(f) && f.Routes.All(r => r.Dimensions.Length == 1)
                    && labels.All(l => f.Dimensions.Contains(Get(l[0]))))
                : Assert.Single(rest, f => Findings.RoutesByPlace(f) == Routes(x.Routes));
            rest.Remove(found);

            var result = Assert.IsType<ArithmeticResult>(found.Evaluation);
            Assert.Equal((x.Severity, x.Contradiction, x.Mixed, x.Confidence, x.Blockers),
                (result.Severity, result.IsContradiction, found.IsMixed, found.Confidence, found.AdjustmentBlockers));
            if (found.Routes.Length == x.Routes.Length)
                Assert.Equal((x.Difference, x.Limit, x.Outcome), (result.Difference, result.RoundingLimit, result.Outcome));
        }

        // A dispute has no right label, so the one that is named in the route means nothing. All of them are reported.
        static string Lengths(IEnumerable<IEnumerable<Dimension>> routes) => string.Join(" = ", routes
            .Select(r => string.Join(" ", r.Select(d => $"{d.Side}{((SpanExtent)d.Extent).Ends}").Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal));
        foreach (var x in c.Unresolved)
        {
            var found = Assert.Single(rest, f => Lengths(f.Routes.Select(r => r.Dimensions.AsEnumerable())) == Lengths(x.Routes.Select(r => Keys(r).Select(Get))));
            rest.Remove(found);
            Assert.Equal(Keys(x.Disputed).Order(StringComparer.Ordinal),
                Assert.IsType<UnresolvedResult>(found.Evaluation).DisputedSources.Select(s => s.ObjectId));
            Assert.Equal(x.Mixed, found.IsMixed);
        }

        // No others, except where the document says that another choice is just as good.
        Assert.Equal(mayDiffer, rest.Count);

        Assert.Equal(Keys(c.Unchecked).Order(StringComparer.Ordinal),
            search.NotCompared.Concat(search.NotUsable).Select(s => s.ObjectId).Order(StringComparer.Ordinal));

        CoverageLimitationKind[] own =
            [CoverageLimitationKind.NothingToCompareWith, CoverageLimitationKind.NeedsSubtraction, CoverageLimitationKind.MixedNeedsEstablishedExtents];
        foreach (var x in c.Limitations.Where(l => own.Contains(l.Kind)))
            Assert.Subset(search.Limitations.Where(l => l.Kind == x.Kind).SelectMany(l => l.Sources).Select(s => s.ObjectId).ToHashSet(), Keys(x.Labels).ToHashSet());
    }

    [Fact]
    public void Case_41_uses_both_starts_on_two_sides_on_one_side_and_across_sides()
    {
        // The first design compared from P1 only, and reported that everything agrees.
        foreach (var id in new[] { "41a", "41b", "41c" })
        {
            var search = ComparisonFinder.Find(Cases.All.Single(c => c.Id == id).ToLine());
            Assert.Equal(["P0-P4 0.01", "P1-P4 0.00"], search.Comparisons
                .Select(c => FormattableString.Invariant($"{c.Start}-{c.End} {((ArithmeticResult)c.Evaluation).Difference:0.00}")).Order());
        }
    }

    [Fact]
    public void Case_52_is_found_by_a_mixed_comparison_only()
    {
        var search = ComparisonFinder.Find(Cases.All.Single(c => c.Id == "52").ToLine());
        var different = Assert.Single(search.Comparisons, c => c.Evaluation is ArithmeticResult { Difference: > 0 });
        Assert.True(different.IsMixed);
        Assert.Equal(0.09m, ((ArithmeticResult)different.Evaluation).Difference);
    }
}
