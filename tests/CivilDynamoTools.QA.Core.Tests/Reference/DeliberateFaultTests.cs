using System.Collections.Immutable;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;

namespace CivilDynamoTools.QA.Core.Tests.Reference;

/// <summary>
/// Puts known mistakes back, one at a time, to show that the tests would notice them. The case named for each
/// mistake was chosen from its description in the document, before the mistake was tried.
/// </summary>
/// <remarks>
/// The start rule of the proposed production algorithm is deliberately not built here. It is step 5.
/// </remarks>
[Trait("Category", "Exhaustive")]
public class DeliberateFaultTests(ITestOutputHelper output)
{
    private static readonly ReferenceEngine Correct = new();

    // Mistakes in the rules

    private sealed class AllowsGaps : ReferenceEngine
    {
        protected override bool Continues(Length next, int position, bool isFirst) =>
            isFirst ? next.From == position : next.From >= position;
    }

    /// <summary>Takes "farther back along the line" for "leads to", which was the mistake in the first design.</summary>
    private sealed class TakesOrderForConnection : ReferenceEngine
    {
        protected override bool Continues(Length next, int position, bool isFirst) =>
            isFirst ? next.From >= position : next.From == position;
    }

    private sealed class AllowsOverlaps : ReferenceEngine
    {
        protected override bool Continues(Length next, int position, bool isFirst) =>
            next.From == position || (!isFirst && next.From < position && next.To > position);
    }

    private sealed class CountsRepeatedLabelsTwice : ReferenceEngine
    {
        protected override IEnumerable<Label> LabelsToAdd(Length length) => length.Labels;
    }

    private sealed class UsesPlattedForMissingMeasured : ReferenceEngine
    {
        protected override DisplayedValue? ValueOf(Dimension dimension) => base.ValueOf(dimension) ?? dimension.Platted;
    }

    private sealed class UsesTheFirstOfDifferentValues : ReferenceEngine
    {
        protected override bool AreDisputed(ImmutableArray<Label> labels) => false;
        protected override Label Representative(ImmutableArray<Label> labels) => labels[0];
    }

    private sealed class AllowsAssumedInMixed : ReferenceEngine
    {
        protected override bool MayBeMixed(Length length) => true;
    }

    private sealed class LetsAssumedDisputeEstablished : ReferenceEngine
    {
        protected override ImmutableArray<Label> LabelsForChains(ImmutableArray<Label> labels) => labels;
    }

    private sealed class UsesTheCoarsestPrecision : ReferenceEngine
    {
        protected override Label Representative(ImmutableArray<Label> labels) => labels.OrderBy(l => l.Places).First();
    }

    private sealed class LetsALabelConfirmItself : ReferenceEngine
    {
        protected override bool MayCompare(ImmutableArray<Length> left, ImmutableArray<Length> right) => true;
    }

    private sealed class TakesUnknownSideForA : ReferenceEngine
    {
        protected override LineSide SideOf(Dimension dimension) => dimension.Side == LineSide.Unknown ? LineSide.A : dimension.Side;
    }

    private sealed class ForgetsTheContradictionRule : ReferenceEngine
    {
        protected override bool IsContradiction(Label one, Label other) => false;
    }

    private sealed class CallsTheLimitCompatible : ReferenceEngine
    {
        protected override ArithmeticOutcome OutcomeOf(decimal difference, decimal limit) =>
            difference == limit ? ArithmeticOutcome.CompatibleWithRounding : base.OutcomeOf(difference, limit);
    }

    private sealed class IgnoresLoopsThatNeedSubtraction : ReferenceEngine
    {
        protected override bool EveryLoopIsChecked(Analysis analysis) => true;
    }

    private sealed class ForgetsTheLimitForAssumedExtents : ReferenceEngine
    {
        protected override bool MayBeHigh(IEnumerable<Label> labels) => true;
    }

    private sealed class LetsAssumedExtentsCompleteTheCoverage : ReferenceEngine
    {
        protected override bool DependsOnAssumedExtents(Analysis analysis) => false;
    }

    private sealed class LetsAssumedLabelsStandForPlatted : ReferenceEngine
    {
        protected override bool HasMeasuredCounterpart(Dimension platted, List<Dimension> measured) =>
            platted.Extent is SpanExtent own && measured.Any(d => d.Extent is SpanExtent other && other.Ends == own.Ends);
    }

    private static readonly Dictionary<string, (ReferenceEngine Engine, string CaughtBy)> Rules = new()
    {
        ["forgets that an assumed extent limits the severity"] = (new ForgetsTheLimitForAssumedExtents(), "68a"),
        ["lets an assumed extent complete the coverage"] = (new LetsAssumedExtentsCompleteTheCoverage(), "46"),
        ["lets an assumed label stand for a (P) value"] = (new LetsAssumedLabelsStandForPlatted(), "72"),
        ["allows a gap"] = (new AllowsGaps(), "27"),
        ["takes order for connection"] = (new TakesOrderForConnection(), "41a"),
        ["allows an overlap"] = (new AllowsOverlaps(), "30"),
        ["counts repeated labels twice"] = (new CountsRepeatedLabelsTwice(), "19"),
        ["uses (P) for a missing (M)"] = (new UsesPlattedForMissingMeasured(), "24"),
        ["uses the first of different values"] = (new UsesTheFirstOfDifferentValues(), "20"),
        ["allows assumed extents in mixed comparisons"] = (new AllowsAssumedInMixed(), "45c"),
        ["lets an assumed label dispute an established one"] = (new LetsAssumedDisputeEstablished(), "57"),
        ["uses the coarsest precision"] = (new UsesTheCoarsestPrecision(), "55a"),
        ["lets a label confirm itself"] = (new LetsALabelConfirmItself(), "49"),
        ["takes an unknown side for A"] = (new TakesUnknownSideForA(), "45a"),
        ["forgets the contradiction rule"] = (new ForgetsTheContradictionRule(), "21a"),
        ["calls the limit compatible"] = (new CallsTheLimitCompatible(), "40a"),
        ["ignores loops that need subtraction"] = (new IgnoresLoopsThatNeedSubtraction(), "58"),
    };

    public static TheoryData<string> RuleNames => [.. Rules.Keys];

    /// <summary>
    /// With a mistake, a line can have too many routes to list. Being refused for that reason does not count.
    /// </summary>
    private static bool IsCaught(Func<bool> check)
    {
        try
        {
            return check();
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    [Theory]
    [MemberData(nameof(RuleNames))]
    public void A_mistake_in_a_rule_is_caught_by_a_hand_worked_case(string mistake)
    {
        var (engine, expected) = Rules[mistake];

        var caughtBy = Cases.All.Where(c => IsCaught(() =>
        {
            var analysis = engine.Analyze(c.ToLine());
            return HandCaseCheck.Differences(c, analysis, engine.Assess(analysis)).Count > 0;
        })).Select(c => c.Id).ToList();

        output.WriteLine($"Caught by {caughtBy.Count} cases: {string.Join(", ", caughtBy)}");
        Assert.Contains(expected, caughtBy);
    }

    /// <summary>
    /// The second method must notice mistakes as well, or its agreement would mean nothing. It looks at which
    /// comparisons there are, so mistakes in arithmetic and severity are outside its reach.
    /// </summary>
    [Theory]
    [InlineData("allows a gap")]
    [InlineData("takes order for connection")]
    [InlineData("allows an overlap")]
    [InlineData("counts repeated labels twice")]
    [InlineData("uses the first of different values")]
    [InlineData("allows assumed extents in mixed comparisons")]
    [InlineData("lets an assumed label dispute an established one")]
    [InlineData("lets a label confirm itself")]
    [InlineData("takes an unknown side for A")]
    public void A_mistake_in_choosing_comparisons_is_caught_by_the_second_method(string mistake)
    {
        var caught = Enumerable.Range(0, 500).AsParallel()
            .Count(seed => IsCaught(() => LineChecks.AgreesWithSecondMethod(Layouts.Random(seed).Line, Rules[mistake].Engine) is not null));

        output.WriteLine($"Caught on {caught} of 500 random lines");
        Assert.True(caught > 0);
    }

    [Fact]
    public void Ignoring_loops_that_need_subtraction_is_also_caught_by_the_coverage_check() =>
        Assert.NotNull(LineChecks.CoverageHasReasons(
            new TestLine([.. Cases.All.Single(c => c.Id == "58").Points], [.. Cases.All.Single(c => c.Id == "58").Labels]),
            Rules["ignores loops that need subtraction"].Engine));

    // Mistakes in choosing what to report, applied to the complete list. These test the checker for later.

    private static readonly Dictionary<string, (Func<IEnumerable<PairOfRoutes>, IEnumerable<PairOfRoutes>> Report, string CaughtBy, Fault As)> Choices = new()
    {
        ["compares only from the last common start"] = (LastCommonStart, "41a", Fault.LostInformation),
        ["stops at the first agreement"] = (pairs => pairs.GroupBy(p => (p.Start, p.End))
            .SelectMany(g => g.Where(p => p is { Verdict: Verdict.Evaluated, Fails: false }).Take(1).DefaultIfEmpty().SelectMany(agrees => agrees is null ? g : Enumerable.Repeat(agrees, 1))),
            "18", Fault.HiddenDifference),
        ["reports only the first difference"] = (pairs =>
        {
            var first = pairs.FirstOrDefault(p => p.Fails);
            return pairs.Where(p => !p.Fails || p == first);
        }, "8", Fault.HiddenDifference),
        ["skips an identical extent that follows from others"] = (pairs => pairs.Where(p => !p.SameExtent || p.Start + 1 == p.End),
            "54", Fault.MissingSameExtent),
        ["uses mixed comparisons only if no side is complete"] = (pairs => pairs.Where(p => !p.Mixed
            || !pairs.Any(o => !o.Mixed && (o.Start, o.End) == (p.Start, p.End))), "52", Fault.LostInformation),
        ["checks a side only against the other side"] = (pairs => pairs.Where(p => p.SameExtent
            || p.Labels.Select(l => l.Side).Distinct().Count() > 1), "15", Fault.LostInformationOnOneSide),
        ["drops what is unresolved"] = (pairs => pairs.Where(p => p.Verdict == Verdict.Evaluated), "16", Fault.LostUnresolved),
    };

    public static TheoryData<string> ChoiceNames => [.. Choices.Keys];

    /// <summary>
    /// The rule of the first design: two labels that end at the same point are compared only from the last start
    /// that leads to both. Every such comparison is kept, which is more than that design asked for.
    /// </summary>
    private static IEnumerable<PairOfRoutes> LastCommonStart(IEnumerable<PairOfRoutes> pairs) => pairs
        .GroupBy(p => (p.End, Math.Min(p.Left[^1].Column, p.Right[^1].Column), Math.Max(p.Left[^1].Column, p.Right[^1].Column)))
        .SelectMany(g => g.Where(p => p.Start == g.Max(o => o.Start)));

    private static List<Problem> ProblemsWith(Func<IEnumerable<PairOfRoutes>, IEnumerable<PairOfRoutes>> report, DimensionedLine line)
    {
        var analysis = Correct.Analyze(line);
        var complete = analysis.Pairs.Where(p => p.Verdict is Verdict.Evaluated or Verdict.Unresolved).ToList();
        return ReportChecker.Check(analysis, report(complete).Select(p => HandCaseCheck.ToComparison(line, p)));
    }

    [Theory]
    [MemberData(nameof(ChoiceNames))]
    public void A_mistake_in_choosing_what_to_report_is_caught(string mistake)
    {
        var (report, expected, fault) = Choices[mistake];

        var caughtBy = Cases.All.Where(c => ProblemsWith(report, c.ToLine()).Count > 0).Select(c => c.Id).ToList();

        output.WriteLine($"Caught by {caughtBy.Count} cases: {string.Join(", ", caughtBy)}");
        Assert.Contains(expected, caughtBy);
        Assert.Contains(fault, ProblemsWith(report, Cases.All.Single(c => c.Id == expected).ToLine()).Select(p => p.Fault));
    }

    [Fact]
    public void The_first_design_fails_on_small_layouts_and_reduces_to_case_41()
    {
        // Only information that is lost altogether. This rule also skips comparisons of one side with itself, if they
        // follow from mixed ones, and that shows on layouts with four points already.
        static bool Fails(TestLine line) => ProblemsWith(LastCommonStart, line.ToLine()).Any(p => p.Fault == Fault.LostInformation);

        var failing = Enumerable.Range(0, Layouts.FivePointCount).AsParallel().AsOrdered()
            .Select(Layouts.FivePoints).Where(Fails).ToList();
        var oneSide = failing.Count(l => l.Labels.All(label => label.Side == LineSide.A));
        var smallest = failing.AsParallel().AsOrdered().Select(l => l.Reduce(Fails)).ToList();
        var shapes = smallest.Select(l => string.Join(" ", l.Labels.Select(label => $"{label.From}-{label.To}"))).Distinct().Order(StringComparer.Ordinal).ToList();

        output.WriteLine($"{failing.Count} of {Layouts.FivePointCount} layouts fail, {oneSide} of the 1,024 with labels on A only");
        output.WriteLine($"Extents of the smallest examples: {string.Join(" | ", shapes)}");
        output.WriteLine($"First: {smallest[0]}");
        Assert.Equal("0-2 0-3 1-2 1-3 2-4 3-4", Assert.Single(shapes));
        // With fewer points there is no such example.
        Assert.DoesNotContain(Enumerable.Range(0, Layouts.FourPointCount).Select(Layouts.FourPoints), Fails);
    }
}
