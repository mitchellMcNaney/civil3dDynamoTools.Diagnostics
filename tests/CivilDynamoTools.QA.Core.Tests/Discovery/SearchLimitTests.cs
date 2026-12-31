using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>A search that stops at a limit must say so, and must not say anything that is wrong.</summary>
public class SearchLimitTests
{
    /// <summary>Uses a limit that is one higher each time, until the search is complete.</summary>
    [Fact]
    public void Every_possible_place_to_stop_is_reported_and_leaves_only_correct_comparisons()
    {
        var stopped = 0;
        foreach (var line in Enumerable.Range(0, 150).Select(seed => Layouts.Random(seed).Line.ToLine()))
        {
            var complete = ComparisonFinder.Find(line);
            Assert.True(complete.IsComplete);
            var all = Findings.Exact(complete.Comparisons);
            var established = Findings.Exact(complete.Comparisons.Where(c => !Findings.ReliesOnAssumed(c)));

            foreach (var limitsOf in new Func<int, SearchLimits>[]
            {
                i => SearchLimits.Default with { Comparisons = i },
                i => SearchLimits.Default with { Labels = i },
            })
                for (var limit = 0; ; limit++)
                {
                    var search = ComparisonFinder.Find(line, limitsOf(limit));
                    var found = Findings.Exact(search.Comparisons);
                    if (search.IsComplete)
                    {
                        Assert.Equal(all, found);
                        break;
                    }
                    stopped++;
                    Assert.Single(search.Limitations, l => l.Kind == CoverageLimitationKind.ResourceLimit);
                    Assert.Subset(all.ToHashSet(), found.ToHashSet());
                    // Assumed labels must not use up what the established ones need.
                    if (search.Comparisons.Any(Findings.ReliesOnAssumed)) Assert.Subset(found.ToHashSet(), established.ToHashSet());
                    // Every label is either in a comparison or named as not compared.
                    var named = search.Comparisons.SelectMany(c => c.Dimensions).Select(d => d.Source)
                        .Concat(search.Comparisons.Select(c => c.Evaluation).OfType<UnresolvedResult>().SelectMany(u => u.DisputedSources))
                        .Concat(search.NotCompared).Concat(search.NotUsable);
                    Assert.Equal(line.Dimensions.Select(d => d.Source), named.Distinct().Order());
                }
        }
        Assert.True(stopped > 1_000, $"{stopped}");
    }

    [Fact]
    public void Too_many_points_give_no_comparisons_and_say_why()
    {
        var line = Cases.All.Single(c => c.Id == "1").ToLine();
        var search = ComparisonFinder.Find(line, SearchLimits.Default with { Points = line.Points.Length - 1 });

        Assert.False(search.IsComplete);
        Assert.Empty(search.Comparisons);
        Assert.Equal(line.Dimensions.Select(d => d.Source), search.NotCompared);
        Assert.True(ComparisonFinder.Find(line, SearchLimits.Default with { Points = line.Points.Length }).IsComplete);
    }

    [Fact]
    public void A_complete_search_has_to_give_a_reason_for_every_label_it_did_not_compare()
    {
        var source = CaseLabel.SourceOf("A0-1");
        Assert.Throws<ArgumentException>(() => new ComparisonSearch([], [source], [], []));
        Assert.Equal(source, Assert.Single(new ComparisonSearch([], [source], [],
            [new CoverageLimitation(CoverageLimitationKind.NothingToCompareWith, [source])]).NotCompared));
    }
}
