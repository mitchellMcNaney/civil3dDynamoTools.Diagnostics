using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>What must hold for the reference implementation on any line. Each returns a problem, or null.</summary>
internal static class LineChecks
{
    private static readonly ReferenceEngine Correct = new();

    /// <summary>The comparisons are complete and carry the right information, according to the second method.</summary>
    public static string? AgreesWithSecondMethod(TestLine line, ReferenceEngine? engine = null)
    {
        var analysis = (engine ?? Correct).Analyze(line.ToLine());
        var second = new SecondMethod(line);

        var chains = analysis.Pairs.Count(p => !p.SameExtent);
        if (second.PairsOfChains(line.Points.Length) is var expected && expected != chains)
            return $"{chains} pairs of routes instead of {expected}";

        foreach (var (start, end) in analysis.Stretches)
        {
            var inside = analysis.Pairs.Where(p => p.IsInside(start, end)).ToList();
            var evaluated = RowSpan.RankOf(inside.Where(p => p.Verdict == Verdict.Evaluated).Select(p => p.Row));
            var withDisputed = RowSpan.RankOf(inside.Where(p => p.Verdict != Verdict.Ineligible).Select(p => p.Row));
            if (evaluated != second.RankInside(start, end, includeDisputed: false))
                return $"P{start}-P{end}: rank {evaluated} instead of {second.RankInside(start, end, false)}";
            if (withDisputed != second.RankInside(start, end, includeDisputed: true))
                return $"P{start}-P{end}, disputed included: rank {withDisputed} instead of {second.RankInside(start, end, true)}";
        }
        return null;
    }

    /// <summary>Coverage is incomplete exactly when there is a reason, and never claims more than was compared.</summary>
    public static string? CoverageHasReasons(TestLine line, ReferenceEngine? engine = null)
    {
        engine ??= Correct;
        var analysis = engine.Analyze(line.ToLine());
        var assessment = engine.Assess(analysis);

        if ((assessment.Coverage == EvaluationCoverage.Full) != assessment.Reasons.IsEmpty)
            return $"coverage {assessment.Coverage} with reasons {string.Join(", ", assessment.Reasons.Select(r => r.Kind))}";
        if (RowSpan.RankOf(analysis.Pairs.Select(p => p.Row)) > ReferenceEngine.IndependentLoops(analysis.Labels))
            return "more independent comparisons than closed loops";
        if (assessment.PassesLocalChecks && analysis.Evaluated.Any(p => p.Fails))
            return "passes with a difference";
        return null;
    }

    /// <summary>
    /// A difference comes only from errors in the labels. The true lengths cancel, because both routes have the
    /// same ends. This does not use the totals: it needs only the true positions.
    /// </summary>
    public static string? DifferencesComeFromErrors(TestLine line, decimal[] positions)
    {
        var errors = line.Labels.ToDictionary(l => l.Key, l => l.Value - (positions[l.To] - positions[l.From]));
        foreach (var pair in Correct.Analyze(line.ToLine()).Evaluated)
        {
            var error = pair.Left.Sum(l => errors[l.Source.ObjectId]) - pair.Right.Sum(l => errors[l.Source.ObjectId]);
            if (Math.Abs(error) != pair.Arithmetic!.Difference)
                return $"{ReportChecker.Describe(pair)}: difference {pair.Arithmetic.Difference}, but the errors give {Math.Abs(error)}";
        }
        return null;
    }

    /// <summary>
    /// The complete list and a reduced one are both accepted as reports, and nothing can be left out of the
    /// reduced one.
    /// </summary>
    public static string? ReportsAreJudgedCorrectly(TestLine line, bool leaveOutEach)
    {
        var analysis = Correct.Analyze(line.ToLine());
        List<Comparison> Convert(IEnumerable<PairOfRoutes> pairs) => [.. pairs.Select(p => HandCaseCheck.ToComparison(analysis.Line, p))];

        var complete = analysis.Pairs.Where(p => p.Verdict is Verdict.Evaluated or Verdict.Unresolved);
        if (ReportChecker.Check(analysis, Convert(complete)) is [var first, ..])
            return $"complete list: {first}";
        var reduced = Convert(Reduced(analysis));
        if (ReportChecker.Check(analysis, reduced) is [var second, ..])
            return $"reduced list: {second}";
        if (leaveOutEach)
            for (var i = 0; i < reduced.Count; i++)
                if (ReportChecker.Check(analysis, reduced.Where((_, j) => j != i)).Count == 0)
                    return $"nobody notices that comparison {i} of the reduced list is missing";
        return null;
    }

    /// <summary>
    /// A list without anything that follows from the rest, found by trying: start with everything, shortest
    /// stretches first, and keep what is new. NOT how a production engine could work, because it needs the
    /// complete list first.
    /// </summary>
    public static List<PairOfRoutes> Reduced(Analysis analysis)
    {
        static bool OnOneSide(PairOfRoutes p) =>
            p.Labels.All(l => l.Side == LineSide.A) || p.Labels.All(l => l.Side == LineSide.B);
        static bool IsNew(PairOfRoutes pair, IEnumerable<PairOfRoutes> kept)
        {
            var known = new RowSpan();
            foreach (var other in kept.Where(p => p.IsInside(pair.Start, pair.End))) known.Add(other.Row);
            return !known.Contains(pair.Row);
        }

        var kept = new List<PairOfRoutes>();
        // Established comparisons first, so that none is left out because it follows from an assumption.
        foreach (var assumed in new[] { false, true })
        {
            foreach (var pair in analysis.Evaluated.Where(p => p.ReliesOnAssumedExtent == assumed)
                .OrderBy(p => p.End - p.Start).ThenBy(p => p.SameExtent ? 0 : OnOneSide(p) ? 1 : p.Mixed ? 3 : 2).ThenBy(p => p.Labels.Count()))
            {
                var evaluated = kept.Where(k => k.Verdict == Verdict.Evaluated);
                var ownSide = OnOneSide(pair) ? evaluated.Where(k => k.Labels.All(l => l.Side == pair.Left[0].Side)) : evaluated;
                if (pair.SameExtent || IsNew(pair, ownSide)) kept.Add(pair);
            }
            foreach (var pair in analysis.Unresolved.Where(p => p.ReliesOnAssumedExtent == assumed).OrderBy(p => p.End - p.Start).ThenBy(p => p.Labels.Count()))
                if (IsNew(pair, kept)) kept.Add(pair);
        }
        return kept;
    }
}
