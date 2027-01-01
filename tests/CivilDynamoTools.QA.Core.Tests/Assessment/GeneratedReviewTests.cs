using System.Diagnostics;
using System.Globalization;
using CivilDynamoTools.QA.Core.Assessment;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;

namespace CivilDynamoTools.QA.Core.Tests.Assessment;

/// <summary>How production judges every generated line, against the reference implementation and the written rules.</summary>
[Trait("Category", "Exhaustive")]
public class GeneratedReviewTests(ITestOutputHelper output)
{
    private static readonly decimal[] Positions = [0m, 31.27m, 58.90m, 97.41m, 140.06m];

    private ReviewCheck.Counts Check(string what, IEnumerable<(string, TestLine)> lines)
    {
        var counts = new ReviewCheck.Counts();
        var watch = Stopwatch.StartNew();
        TestLine.AssertNone(lines, line => ReviewCheck.Problem(line, counts));
        output.WriteLine($"{what}. {counts}. {watch.Elapsed.TotalSeconds:F1} s");
        return counts;
    }

    private static IEnumerable<(string, TestLine)> Random(Func<TestLine, TestLine>? change = null) => Enumerable.Range(0, Layouts.RandomCount)
        .Select(seed => ($"Seed {seed}", change is null ? Layouts.Random(seed).Line : change(Layouts.Random(seed).Line)));

    [Fact]
    public void Every_small_layout()
    {
        Check("Five points, two errors", Enumerable.Range(0, Layouts.FivePointCount).Select(i =>
        {
            var line = Layouts.FivePoints(i);
            var errors = new decimal[Math.Max(line.Labels.Length, 1)];
            errors[i % errors.Length] += 0.50m;
            errors[(i + 3) % errors.Length] += 0.03m;
            return ($"Five points, layout {i}", line.Show(Positions, errors));
        }));
        Check("Four points, sides contradict each other", Enumerable.Range(0, Layouts.FourPointCount).Select(i =>
        {
            var line = Layouts.FourPoints(i);
            return ($"Four points, layout {i}", line.Show(Positions[..4], [.. line.Labels.Select(l => l.Side == LineSide.B ? 0.01m : 0m)]));
        }));
    }

    [Fact]
    public void Every_random_line_in_one_and_in_two_units()
    {
        Check("Random", Random());
        Check("Random, two units", Random(line => line with
        {
            Labels = [.. line.Labels.Select((label, i) => i % 3 == 2 ? label with { Unit = LengthUnit.Meters } : label)],
        }));
    }

    [Fact]
    public void Every_crowded_line()
    {
        var counts = Check("Crowded", Enumerable.Range(0, Layouts.CrowdedCount).Select(seed => ($"Crowded, seed {seed}", Layouts.Crowded(seed))));
        Assert.True(counts.ComparedWithReference > 1_000 && counts.Related > 1_000 && counts.Unresolved > 1_000, $"{counts}");
    }

    [Fact]
    public void Every_line_with_labels_that_cannot_be_used()
    {
        var lines = Enumerable.Range(0, Layouts.RandomCount).Select(seed => ($"Unused labels, seed {seed}", Layouts.WithUnusedLabels(seed))).ToList();
        Check("Labels that cannot be used", lines);

        var reasons = lines.AsParallel().SelectMany(l => LineReviewer.Review(l.Item2.ToLine()).Assessment.Limitations.Select(x => x.Kind).Distinct())
            .GroupBy(k => k).ToDictionary(g => g.Key, g => g.Count());
        output.WriteLine(string.Join(", ", reasons.OrderBy(r => r.Key).Select(r => $"{r.Key} {r.Value}")));
        Assert.All(new[]
        {
            CoverageLimitationKind.UnusableAnnotation, CoverageLimitationKind.ConflictingRecords,
            CoverageLimitationKind.UnknownExtent, CoverageLimitationKind.PlattedValueOnly,
        }, kind => Assert.True(reasons.GetValueOrDefault(kind) >= 100, $"{kind}"));
    }

    /// <summary>
    /// Applies each suggested correction and reviews the line again. Every comparison of the issue that is still made agrees, and
    /// so does every established one that agreed before.
    /// </summary>
    [Fact]
    public void Correcting_a_suggested_label_settles_its_issue_and_disturbs_nothing()
    {
        var corrected = 0;
        TestLine.AssertNone([.. Cases.All.Select(c => ($"Case {c.Id}", TestLine.Of(c))), .. Random()], line =>
        {
            var before = LineReviewer.Review(line.ToLine());
            var agreed = before.Agreements.Where(c => Issue.BasisOf(c) == IssueBasis.Established).Select(c => ComparisonIdentity.Of(before.LineId, c)).ToHashSet();
            foreach (var issue in before.Issues)
                foreach (var label in issue.SuggestedReviewLocations)
                {
                    var value = Assert.Single(ReviewCheck.CorrectionsOf(label, issue, before));
                    var places = Math.Max(line.Labels.First(l => l.Key == label.ObjectId).DecimalPlaces, 3);
                    var after = LineReviewer.Review((line with
                    {
                        Labels = [.. line.Labels.Select(l => l.Key == label.ObjectId ? l with { Shown = value.ToString("F" + places, CultureInfo.InvariantCulture) } : l)],
                    }).ToLine());
                    var settled = issue.Comparisons.Select(c => ComparisonIdentity.Of(before.LineId, c)).Concat(agreed).ToHashSet();
                    if (after.Issues.SelectMany(i => i.Comparisons).Any(c => settled.Contains(ComparisonIdentity.Of(before.LineId, c))))
                        return $"{label.ObjectId} corrected to {value} does not settle the issue";
                    Interlocked.Increment(ref corrected);
                }
            return null;
        });
        output.WriteLine($"{corrected:N0} corrections");
        Assert.True(corrected > 1_000, $"{corrected}");
    }
}
