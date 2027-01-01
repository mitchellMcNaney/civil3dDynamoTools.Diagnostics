using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// Compares what the reference implementation finds with what was worked out by hand. The hand-written result is
/// the authority. If they differ, find out which one is wrong. Never copy the calculated one.
/// </summary>
internal static class HandCaseCheck
{
    private static string[] Keys(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static IEnumerable<SourceId> Sources(string text) => Keys(text).Select(CaseLabel.SourceOf);

    public static List<string> Differences(ReferenceCase c, Analysis analysis, Assessment assessment)
    {
        var line = analysis.Line;
        var found = new List<string>();
        void Expect(bool holds, string text)
        {
            if (!holds) found.Add(text);
        }

        // Every comparison, whatever chose it, must be one that the accepted result model allows.
        foreach (var pair in analysis.Evaluated.Concat(analysis.Unresolved))
            if (Record.Exception(() => ToComparison(line, pair)) is { } refused)
                found.Add($"{ReportChecker.Describe(pair)}: {refused.Message}");

        // The hand-written list has to be correct and complete by the same rules as a production report.
        CheckList(c.Comparisons);
        if (c.EquivalentList is not null) CheckList(c.EquivalentList);
        void CheckList(ExpectedComparison[] list)
        {
            var report = list.Select(x => Expected(line, x)).Concat(c.Unresolved.Select(x => Expected(line, x)));
            found.AddRange(ReportChecker.Check(analysis, report).Select(p => $"{p.Fault}: {p.Text}"));
        }

        foreach (var x in c.Comparisons)
        {
            var labels = x.Routes.SelectMany(Sources).Order().ToList();
            var same = analysis.Evaluated.Where(p => x.Routes.Length > 2
                ? p.SameExtent && p.Labels.All(l => labels.Contains(l.Source))
                : p.Labels.Select(l => l.Source).Order().SequenceEqual(labels)).ToList();
            var name = string.Join(" = ", x.Routes);
            if (same.Count == 0)
            {
                found.Add($"{name}: not evaluated");
                continue;
            }

            Expect(x.Mixed == same[0].Mixed, $"{name}: mixed");
            Expect((x.Confidence == RelationshipConfidence.Low) == same.Any(p => p.ReliesOnAssumedExtent), $"{name}: confidence");
            Expect(x.Blockers.HasFlag(AdjustmentBlockers.UnknownSide) == same.Any(p => p.UsesUnknownSide), $"{name}: unknown side");
            Expect(x.Contradiction == same.Any(p => p.Arithmetic!.Contradiction), $"{name}: contradiction");
            if (x.Routes.Length == 2)
                Expect(x.Totals.Order().SequenceEqual(new[] { same[0].Arithmetic!.LeftTotal, same[0].Arithmetic!.RightTotal }.Order()),
                    $"{name}: totals");
            Expect((x.Choice == Choice.Required) == (x.Routes.Length > 2 || same[0].SameExtent || Alternatives(analysis, same[0]) == 1),
                $"{name}: whether other routes would do as well");
        }

        Expect(c.Coverage == assessment.Coverage, $"coverage is {assessment.Coverage}");
        Expect(c.Differences == assessment.Differences, $"differences are {assessment.Differences}");
        Expect(c.ReliesOnAssumedExtents == assessment.ReliesOnAssumedExtents, "relies on assumed extents");
        Expect(Sources(c.Unchecked).Order().SequenceEqual(assessment.NotCompared.Order()),
            $"not compared: {string.Join(" ", assessment.NotCompared.Select(s => s.ObjectId))}");
        Expect(c.ClosePoints.SequenceEqual(assessment.ClosePoints), "close points");

        // Step 6B is not part of this. A line that is impossible for that reason only still gets this far.
        var stoppedByConsistency = !c.AgreesWithoutReservation && c.Consistency is { Status: not LineConsistency.Possible };
        Expect(assessment.PassesLocalChecks == c.AgreesWithoutReservation || (assessment.PassesLocalChecks && stoppedByConsistency),
            $"passes local checks: {assessment.PassesLocalChecks}");

        foreach (var x in c.Limitations)
        {
            var named = Sources(x.Labels).Order().ToList();
            // The reference gives one reason per label where the document may name several labels at once.
            var given = assessment.Reasons.Where(r => r.Kind == x.Kind && (x.Stretch is null || r.Stretch == x.Stretch)).ToList();
            Expect(given.Any(r => r.Sources.SequenceEqual(named))
                || (named.Count > 0 && named.All(source => given.Any(r => r.Sources.SequenceEqual([source])))),
                $"reason {x.Kind} {x.Labels}");
        }

        // The reference can answer this only for a line with one established issue. Production is checked with every case.
        if (c.SuggestedReview is not null && IssuesOfOneBasis(c.Comparisons.Where(x => !x.Blockers.HasFlag(AdjustmentBlockers.AssumedExtent))) == 1)
            Expect(Sources(c.SuggestedReview).Order().SequenceEqual(assessment.SuggestedReview.Order()),
                $"suggested review: {string.Join(" ", assessment.SuggestedReview.Select(s => s.ObjectId))}");
        if (c.Issues is not null)
        {
            Expect(c.Issues == IssuesIn(c.Comparisons), "number of issues");
            Expect(c.EquivalentList is null || c.Issues == IssuesIn(c.EquivalentList), "number of issues with the other list");
        }
        return found;
    }

    /// <summary>
    /// How many comparisons of the same kind could stand here. Kinds, in order of preference: one side alone, side
    /// against side, mixed. One that already follows from shorter stretches or from a preferred kind does not count.
    /// Established comparisons have to be complete on their own, so one that relies on an assumption never replaces them.
    /// </summary>
    private static int Alternatives(Analysis analysis, PairOfRoutes listed)
    {
        static int Kind(PairOfRoutes p) =>
            p.SameExtent ? 0
            : p.Mixed ? 3
            : p.Labels.All(l => l.Side == LineSide.A) || p.Labels.All(l => l.Side == LineSide.B) ? 1
            : 2;

        var kind = Kind(listed);
        var side = listed.Left[0].Side;
        var inside = analysis.Evaluated
            .Where(p => p.IsInside(listed.Start, listed.End) && p.Left[0].Unit == listed.Left[0].Unit).ToList();
        // A side is always checked against itself, even if the result also follows from the other side.
        if (kind == 1) inside = [.. inside.Where(p => p.Labels.All(l => l.Side == side))];
        var assumed = listed.ReliesOnAssumedExtent;
        if (!assumed) inside = [.. inside.Where(p => !p.ReliesOnAssumedExtent)];

        bool IsHere(PairOfRoutes p) => (p.Start, p.End) == (listed.Start, listed.End);
        var known = new RowSpan();
        foreach (var pair in inside.Where(p => !IsHere(p) || Kind(p) < kind || (assumed && !p.ReliesOnAssumedExtent))) known.Add(pair.Row);
        return inside.Count(p => IsHere(p) && Kind(p) == kind && !known.Contains(p.Row));
    }

    /// <summary>
    /// Failing comparisons that share a label belong to one issue, but never established ones together with those that rely on an
    /// assumption.
    /// </summary>
    private static int IssuesIn(IEnumerable<ExpectedComparison> comparisons) =>
        comparisons.GroupBy(x => x.Blockers.HasFlag(AdjustmentBlockers.AssumedExtent)).Sum(IssuesOfOneBasis);

    private static int IssuesOfOneBasis(IEnumerable<ExpectedComparison> comparisons)
    {
        var issues = new List<HashSet<string>>();
        foreach (var x in comparisons.Where(x => x.Difference != 0))
        {
            var labels = x.Routes.SelectMany(Keys).ToHashSet();
            foreach (var other in issues.Where(issue => issue.Overlaps(labels)).ToList())
            {
                labels.UnionWith(other);
                issues.Remove(other);
            }
            issues.Add(labels);
        }
        return issues.Count;
    }

    // Conversion to the result models

    public static Route[] ToRoutes(DimensionedLine line, PairOfRoutes pair)
    {
        Route RouteOf(IEnumerable<Label> labels) => Route.Create(line, line.Points[pair.Start].Id,
            labels.Select(l => line.Dimensions.Single(d => d.Source == l.Source)));
        return [RouteOf(pair.Left), RouteOf(pair.Right)];
    }

    public static Comparison ToComparison(DimensionedLine line, PairOfRoutes pair)
    {
        return Comparison.Create(ToRoutes(line, pair), pair.Arithmetic is { } a
            ? new ArithmeticResult(a.LeftTotal - a.RightTotal, a.Limit, a.Outcome, a.Severity, a.Contradiction, IsLimited(a.Outcome, a.Severity))
            : new UnresolvedResult(pair.Disputed.Select(l => l.Source)));
    }

    private static Comparison Expected(DimensionedLine line, ExpectedComparison x) =>
        Comparison.Create(RoutesOf(line, x.Start, x.End, x.Routes),
            new ArithmeticResult(x.Difference, x.Limit, x.Outcome, x.Severity, x.Contradiction, IsLimited(x.Outcome, x.Severity)));

    /// <summary>The model wants this combination to be stated, so that it cannot be a mistake.</summary>
    public static bool IsLimited(ArithmeticOutcome outcome, Severity severity) =>
        outcome == ArithmeticOutcome.NotExplainedByRounding && severity == Severity.Warning;

    private static Comparison Expected(DimensionedLine line, ExpectedUnresolved x) =>
        Comparison.Create(RoutesOf(line, x.Start, x.End, x.Routes), new UnresolvedResult(Sources(x.Disputed)));

    public static IEnumerable<Route> RoutesOf(DimensionedLine line, int start, int end, string[] routes)
    {
        // Case 34 is drawn from the other end, so its routes are read backwards.
        var backwards = line.PositionOf(CaseLabel.PointOf(start)) > line.PositionOf(CaseLabel.PointOf(end));
        return routes.Select(route =>
        {
            var dimensions = Sources(route).Select(source => line.Dimensions.Single(d => d.Source == source));
            return Route.Create(line, CaseLabel.PointOf(backwards ? end : start), backwards ? dimensions.Reverse() : dimensions);
        });
    }
}
