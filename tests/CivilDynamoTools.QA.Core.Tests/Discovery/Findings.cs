using System.Globalization;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>Writes comparisons as text, so that two results can be compared and an expected one can be read.</summary>
internal static class Findings
{
    /// <summary>Everything a comparison says, down to which label is the evidence. In the order of the result.</summary>
    public static List<string> Exact(IEnumerable<Comparison> comparisons) => [.. comparisons.Select(c =>
    {
        static string Name(Dimension d) => d.Source.ObjectId;
        var routes = string.Join(" = ", c.Routes.Select(r => string.Join(" ", r.Dimensions.Select(Name))));
        return $"{routes}: {c.IsMixed} {c.Confidence} {c.AdjustmentBlockers} " + (c.Evaluation switch
        {
            ArithmeticResult a => Text($"{a.SignedDifference:0.####} {a.RoundingLimit:0.####} {a.Outcome} {a.Severity} {a.IsContradiction} {a.SeverityLimitedByAssumption} ")
                + string.Join(" ", a.Pairs.Select(p => Text($"{p.First.ObjectId}/{p.Second.ObjectId}/{p.Result.SignedDifference:0.####}/{p.Result.Severity}")))
                + " also " + string.Join(" ", a.AlsoShownBy.Select(s => s.ObjectId)),
            UnresolvedResult u => "unresolved " + string.Join(" ", u.DisputedSources.Select(s => s.ObjectId)),
            _ => throw new NotSupportedException(),
        });
    })];

    /// <summary>
    /// The same, but a label is named by its side, extent, text, unit and status. Equal labels of one side are then the
    /// same, and it does not matter how a source is called. Sorted, because the order of the result may follow the sources.
    /// In an unresolved route the disputed labels are named without a text: any of them may stand there.
    /// </summary>
    public static List<string> ByPlace(DimensionedLine line, IEnumerable<Comparison> comparisons)
    {
        var bySource = line.Dimensions.ToDictionary(d => d.Source);
        return [.. comparisons.Select(c => $"{Routes(c)}: {c.IsMixed} {c.Confidence} {c.AdjustmentBlockers} " + (c.Evaluation switch
        {
            ArithmeticResult a => Text($"{a.Difference:0.####} {a.RoundingLimit:0.####} {a.Outcome} {a.Severity} {a.IsContradiction}"),
            UnresolvedResult u => "unresolved " + string.Join(" ", u.DisputedSources.Select(s => Place(bySource[s])).Distinct().Order(StringComparer.Ordinal)),
            _ => throw new NotSupportedException(),
        })).Order(StringComparer.Ordinal)];

        static string Routes(Comparison c)
        {
            if (c.Evaluation is not UnresolvedResult unresolved) return RoutesByPlace(c);
            return string.Join(" = ", c.Routes.Select(r => string.Join(" ", r.Dimensions
                .Select(d => unresolved.DisputedSources.Contains(d.Source) ? $"{d.Side}{((SpanExtent)d.Extent).Ends} disputed" : Place(d))
                .Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal));
        }
    }

    public static string RoutesByPlace(Comparison comparison) => RoutesByPlace(comparison.Routes.Select(r => r.Dimensions.AsEnumerable()));

    public static string RoutesByPlace(IEnumerable<IEnumerable<Dimension>> routes) => string.Join(" = ", routes
        .Select(r => string.Join(" ", r.Select(Place).Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal));

    private static string Place(Dimension d) => d.Extent is SpanExtent { Ends: var ends } && d.Measured is { Displayed: var shown }
        ? $"{d.Side}{ends.First}-{ends.Second}[{shown.OriginalText} {shown.Unit}{(ComparesAs(d) ? "" : " assumed")}]"
        : throw new ArgumentException($"{d.Source} takes no part in arithmetic.", nameof(d));

    private static bool ComparesAs(Dimension d) => d.Extent is SpanExtent { IsEstablished: true };

    /// <summary>
    /// Short enough to write down by hand: "A0-1 A1-2 = B0-2: 0.01 Warning" or "...: unresolved A1-2 A1-2b". Routes, and
    /// then lines, in alphabetical order. " mixed" and " assumed" follow where they apply.
    /// </summary>
    public static string[] Short(IEnumerable<Comparison> comparisons) => [.. comparisons.Select(c =>
    {
        var routes = string.Join(" = ", c.Routes.Select(r => string.Join(" ", r.Dimensions.Select(d => d.Source.ObjectId))).Order(StringComparer.Ordinal));
        return routes + ": " + (c.Evaluation switch
        {
            ArithmeticResult { Difference: 0 } => "agrees",
            ArithmeticResult a => Text($"{a.Difference:0.00##} {a.Severity}"),
            UnresolvedResult u => "unresolved " + string.Join(" ", u.DisputedSources.Select(s => s.ObjectId)),
            _ => throw new NotSupportedException(),
        }) + (c.IsMixed ? " mixed" : "") + (c.Dimensions.All(ComparesAs) ? "" : " assumed");
    }).Order(StringComparer.Ordinal)];

    public static bool ReliesOnAssumed(Comparison comparison) => !comparison.Dimensions.All(ComparesAs);

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
