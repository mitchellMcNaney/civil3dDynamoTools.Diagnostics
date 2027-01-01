using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>A search that stops at a limit must never look like a finished one, and must not suggest anything.</summary>
public class ReviewLimitTests
{
    /// <summary>Uses a limit that is one higher each time, until the search is complete.</summary>
    [Fact]
    public void Every_possible_place_to_stop_gives_an_incomplete_result_without_suggestions()
    {
        var (stopped, withHigh) = (0, 0);
        // Crowded lines have disputes and assumptions, so they stop in every part of the search.
        foreach (var line in Enumerable.Range(0, 300).Select(seed => Layouts.Crowded(seed).ToLine()))
            foreach (var limitsOf in new Func<int, SearchLimits>[]
            {
                i => SearchLimits.Default with { Comparisons = i },
                i => SearchLimits.Default with { Labels = i },
            })
                for (var limit = 0; ; limit++)
                {
                    if (ComparisonFinder.Find(line, limitsOf(limit)).IsComplete)
                    {
                        var (own, full) = (LineReviewer.Review(line, limitsOf(limit)).Assessment, LineReviewer.Review(line).Assessment);
                        Assert.Equal(full.Coverage, own.Coverage);
                        Assert.Equal(full.Limitations.Select(l => l.Kind), own.Limitations.Select(l => l.Kind));
                        break;
                    }
                    var review = LineReviewer.Review(line, limitsOf(limit));
                    stopped++;
                    if (review.HighestListedSeverity == Severity.High) withHigh++;

                    Assert.NotEqual(EvaluationCoverage.Full, review.Assessment.Coverage);
                    Assert.Contains(LineReservation.CoverageIncomplete, review.Assessment.Reservations);
                    Assert.False(review.Assessment.AgreesWithoutReservation);
                    Assert.Single(review.Assessment.Limitations, l => l.Kind == CoverageLimitationKind.ResourceLimit);
                    Assert.All(review.Issues, i => Assert.Empty(i.SuggestedReviewLocations));
                    // These would claim to know why a label was left over.
                    Assert.DoesNotContain(review.Assessment.Limitations, l =>
                        l.Kind is CoverageLimitationKind.LabelsDoNotFitTogether or CoverageLimitationKind.AssumedExtent
                        || (l.Kind == CoverageLimitationKind.StretchNotDimensioned && !l.Sources.IsEmpty));
                }
        // Otherwise the absence of suggestions would mean nothing.
        Assert.True(stopped > 1_000 && withHigh > 1_000, $"{stopped}, {withHigh}");
    }

    [Fact]
    public void Too_many_points_give_no_result_and_say_why()
    {
        var line = Cases.All.Single(c => c.Id == "1").ToLine();
        var assessment = LineReviewer.Review(line, SearchLimits.Default with { Points = line.Points.Length - 1 }).Assessment;

        Assert.Equal((EvaluationCoverage.None, DifferenceStatus.NotTested), (assessment.Coverage, assessment.Differences));
        Assert.Equal(CoverageLimitationKind.ResourceLimit, Assert.Single(assessment.Limitations).Kind);
    }
}
