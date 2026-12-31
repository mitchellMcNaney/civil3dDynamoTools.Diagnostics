using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

internal enum Fault
{
    /// <summary>The written rules do not allow this comparison, or it was evaluated when it should be unresolved.</summary>
    NotAllowed = 1,
    WrongNumbers,
    WrongDispute,
    /// <summary>A pair of labels with the same extent was not compared directly.</summary>
    MissingSameExtent,
    /// <summary>In some stretch, an allowed comparison does not follow from the reported ones inside that stretch.</summary>
    LostInformation,
    /// <summary>The same, looking only at the labels of one side.</summary>
    LostInformationOnOneSide,
    /// <summary>In some stretch, an allowed comparison fails but no reported one does.</summary>
    HiddenDifference,
    /// <summary>A comparison that needs a disputed value is neither reported nor follows from the reported ones.</summary>
    LostUnresolved,
    /// <summary>
    /// The established comparisons alone do not carry the information of all established ones. It may still follow from
    /// comparisons with assumed labels, but then it has lost its confidence and possibly its severity.
    /// </summary>
    LostEstablishedInformation,
    HiddenEstablishedDifference,
    LostEstablishedUnresolved,
}

internal sealed record Problem(Fault Fault, string Text);

/// <summary>
/// Checks a short list of comparisons against the complete one. This is how the production comparison finder is
/// tested. It does not care which of several equivalent comparisons were chosen.
/// </summary>
/// <remarks>
/// <para>Equal rank alone would prove nothing. It is enough here because every listed comparison is first looked up in the
/// complete list, so the listed rows lie inside the complete ones.</para>
/// <para>It says nothing about severity across equivalent lists, coverage, grouping or order.</para>
/// </remarks>
internal static class ReportChecker
{
    public static List<Problem> Check(Analysis analysis, IEnumerable<Comparison> report)
    {
        var problems = new List<Problem>();
        var bySource = analysis.Labels.ToDictionary(l => l.Source);
        var allowed = analysis.Pairs.Where(p => p.Verdict != Verdict.Ineligible).ToLookup(p => Key(p.Row));
        var reported = new List<PairOfRoutes>();

        foreach (var comparison in report)
        {
            var routes = comparison.Routes.Select(r => r.Dimensions.Select(d => bySource[d.Source]).ToList()).ToList();
            var isGroup = routes.All(r => r.Count == 1);
            var text = string.Join(" = ", routes.Select(r => string.Join(" ", r.Select(l => l.Source.ObjectId))));

            var found = new List<PairOfRoutes>();
            for (var i = 0; i < routes.Count; i++)
                for (var j = i + 1; j < routes.Count; j++)
                {
                    // This group says itself that it leaves these out. They must be reported elsewhere.
                    if (comparison.Evaluation is ArithmeticResult { EstablishedPairsLeftOut: true }
                        && routes[i][0].Established && routes[j][0].Established) continue;
                    // In a chain, labels of one side that show the same value and precision are interchangeable.
                    var match = allowed[Key(RowOf(analysis, routes[i], routes[j], isGroup))].FirstOrDefault();
                    if (match is null || match.Verdict != (comparison.Evaluation is ArithmeticResult ? Verdict.Evaluated : Verdict.Unresolved))
                        problems.Add(new Problem(Fault.NotAllowed, text));
                    else
                        found.Add(match);
                }
            if (found.Count == 0) continue;
            reported.AddRange(found);

            if (comparison.Evaluation is ArithmeticResult result && !HasNumbersOf(result, found))
                problems.Add(new Problem(Fault.WrongNumbers, text));
            if (comparison.Evaluation is UnresolvedResult unresolved
                && !unresolved.DisputedSources.SequenceEqual(found[0].Disputed.Select(l => l.Source).Order()))
                problems.Add(new Problem(Fault.WrongDispute, text));
        }

        foreach (var pair in analysis.Evaluated.Where(p => p.SameExtent && !reported.Contains(p)))
            problems.Add(new Problem(Fault.MissingSameExtent, Describe(pair)));

        foreach (var (start, end) in analysis.Stretches)
        {
            var all = analysis.Pairs.Where(p => p.IsInside(start, end)).ToList();
            var listed = reported.Where(p => p.IsInside(start, end)).ToList();
            var where = $"P{start}-P{end}";

            bool SameRank(Func<PairOfRoutes, bool> which) => RowSpan.RankOf(listed.Where(which).Select(p => p.Row))
                == RowSpan.RankOf(all.Where(p => p.Verdict != Verdict.Ineligible).Where(which).Select(p => p.Row));

            if (!SameRank(IsEvaluated))
                problems.Add(new Problem(Fault.LostInformation, where));
            foreach (var side in new[] { LineSide.A, LineSide.B })
                if (!SameRank(p => IsEvaluated(p) && p.Labels.All(l => l.Side == side)))
                    problems.Add(new Problem(Fault.LostInformationOnOneSide, $"{where} side {side}"));
            if (all.Any(p => p.Fails) && !listed.Any(p => p.Fails))
                problems.Add(new Problem(Fault.HiddenDifference, where));
            if (!SameRank(_ => true))
                problems.Add(new Problem(Fault.LostUnresolved, where));

            if (!all.Any(p => p.ReliesOnAssumedExtent)) continue;
            if (!SameRank(p => IsEvaluated(p) && !p.ReliesOnAssumedExtent))
                problems.Add(new Problem(Fault.LostEstablishedInformation, where));
            foreach (var side in new[] { LineSide.A, LineSide.B })
                if (!SameRank(p => IsEvaluated(p) && p.Labels.All(l => l.Side == side && l.Established)))
                    problems.Add(new Problem(Fault.LostEstablishedInformation, $"{where} side {side}"));
            if (all.Any(p => p.Fails && !p.ReliesOnAssumedExtent) && !listed.Any(p => p.Fails && !p.ReliesOnAssumedExtent))
                problems.Add(new Problem(Fault.HiddenEstablishedDifference, where));
            if (!SameRank(p => !p.ReliesOnAssumedExtent))
                problems.Add(new Problem(Fault.LostEstablishedUnresolved, where));
        }
        return problems;
    }

    private static bool IsEvaluated(PairOfRoutes pair) => pair.Verdict == Verdict.Evaluated;

    /// <summary>
    /// A group has the numbers of its most serious pair. It is a contradiction if any of its pairs is one, even if
    /// another pair is further off.
    /// </summary>
    private static bool HasNumbersOf(ArithmeticResult result, List<PairOfRoutes> pairs)
    {
        var numbers = pairs.Select(p => p.Arithmetic!).ToList();
        var worst = numbers.Max(n => (n.Severity, n.Outcome));
        return result.IsContradiction == numbers.Any(n => n.Contradiction)
            && numbers.Any(n => (n.Severity, n.Outcome) == worst
                && (n.Severity, n.Outcome, n.Difference, n.Limit) == (result.Severity, result.Outcome, result.Difference, result.RoundingLimit));
    }

    private static int[] RowOf(Analysis analysis, List<Label> left, List<Label> right, bool isGroup)
    {
        var row = new int[analysis.Labels.Length];
        foreach (var label in left) row[Standing(label).Column]++;
        foreach (var label in right) row[Standing(label).Column]--;
        return row;

        Label Standing(Label label)
        {
            if (isGroup) return label;
            var length = analysis.Lengths.FirstOrDefault(l => l.Labels.Contains(label));
            if (length is null) return label;
            var same = (label.Value, label.Places) == (length.Shown.Value, length.Shown.Places);
            return same || length.Disputed ? length.Shown : label;
        }
    }

    /// <summary>The same for a comparison and its mirror image.</summary>
    public static string Key(int[] row)
    {
        var sign = row.FirstOrDefault(value => value != 0);
        return string.Join(",", row.Select(value => value * sign));
    }

    public static string Describe(PairOfRoutes pair) =>
        $"{string.Join(" ", pair.Left.Select(l => l.Source.ObjectId))} = {string.Join(" ", pair.Right.Select(l => l.Source.ObjectId))}";
}
