using System.Diagnostics;
using CivilDynamoTools.QA.Core.Discovery;
using CivilDynamoTools.QA.Core.Lines;
using CivilDynamoTools.QA.Core.Results;
using CivilDynamoTools.QA.Core.Tests.Reference;
using CivilDynamoTools.QA.Core.Tests.ReferenceCases;
using Xunit.Abstractions;
using static CivilDynamoTools.QA.Core.Tests.ReferenceCases.Notation;

namespace CivilDynamoTools.QA.Core.Tests.Discovery;

/// <summary>
/// Lines made to mislead the finder. The complete list of comparisons was worked out by hand for each. What the hand-worked
/// reference cases already protect is not repeated.
/// </summary>
public class AdversarialLineTests(ITestOutputHelper output)
{
    /// <summary>The list has to be exactly this one, and pass the check against the reference implementation.</summary>
    private static ComparisonSearch Expect((int, double)[] points, CaseLabel[] labels, params string[] expected)
    {
        var line = new TestLine([.. points], [.. labels]);
        var search = ComparisonFinder.Find(line.ToLine());
        Assert.Equal(expected.Order(StringComparer.Ordinal), Findings.Short(search.Comparisons));
        Assert.Null(DiscoveryCheck.Problem(line));
        return search;
    }

    [Fact]
    public void Sides_without_an_overall_or_a_common_division_point_are_compared() => Expect(
        At(0, 50, 100, 110.006, 185.006, 225.006),
        [A(0, 1, "50.00"), A(1, 3, "60.01"), A(3, 4, "75.00"), A(4, 5, "40.00"), B(0, 2, "100.00"), B(2, 5, "125.02")],
        "A0-1 A1-3 A3-4 A4-5 = B0-2 B2-5: 0.01 Warning");

    /// <summary>
    /// With established labels, the search across sides would also find what the search between sides misses. With an assumed
    /// one it is not allowed to, so these two depend on the search between sides alone.
    /// </summary>
    [Fact]
    public void Opposing_sides_are_compared_without_the_help_of_mixed_chains()
    {
        Expect(At(0, 50, 100, 110.006, 185.006, 225.006),
            [A(0, 1, "50.00"), A(1, 3, "60.01").Assumed(), A(3, 4, "75.00"), A(4, 5, "40.00"), B(0, 2, "100.00"), B(2, 5, "125.02")],
            "A0-1 A1-3 A3-4 A4-5 = B0-2 B2-5: 0.01 Warning assumed");

        // Reference case 41a: two starts that do not lead to each other.
        Expect(At(0, 50, 100, 150, 200),
            [A(0, 2, "100.00"), A(1, 2, "50.00"), A(2, 4, "100.00").Assumed(), B(0, 3, "150.01"), B(1, 3, "100.00"), B(3, 4, "50.00")],
            "A1-2 A2-4 = B1-3 B3-4: agrees assumed",
            "A0-2 A2-4 = B0-3 B3-4: 0.01 Warning assumed");
    }

    // A: errors that cancel

    [Fact]
    public void Errors_that_cancel_show_as_soon_as_anything_separates_them()
    {
        var stations = At(0, 50, 100, 175, 225);
        // 50.01 + 49.99 + 75.02 + 49.98 = 225.00. Four errors, but no arithmetic can find them without another label.
        CaseLabel[] labels = [.. Lots("50.01", "49.99", "75.02", "49.98"), B(0, 4, "225.00")];
        Expect(stations, labels, "A0-1 A1-2 A2-3 A3-4 = B0-4: agrees");

        Expect(stations, [.. labels, B(1, 3, "125.00")],
            "A0-1 A1-2 A2-3 A3-4 = B0-4: agrees",
            "A1-2 A2-3 = B1-3: 0.01 Warning");

        Expect(stations, [.. labels, B(0, 1, "50.00")],
            "A0-1 A1-2 A2-3 A3-4 = B0-4: agrees",
            "A0-1 = B0-1: 0.01 High");
    }

    // B: several overalls and subtotals

    [Fact]
    public void Each_overall_and_subtotal_keeps_its_own_difference() => Expect(
        At(0, 50, 110.006, 185.006, 225.006),
        [
            .. Lots("50.00", "60.01", "75.00", "40.00"), A(0, 2, "110.01"), A(2, 4, "115.02"), A(0, 4, "225.01"),
            B(0, 2, "110.01"), B(0, 4, "225.02"),
        ],
        "A0-1 A1-2 = A0-2: agrees",
        "A0-2 = B0-2: agrees",
        "A2-3 A3-4 = A2-4: 0.02 High",
        "A0-2 A2-4 = A0-4: 0.02 High",
        "A0-4 = B0-4: 0.01 High");

    // C: a contradiction somewhere else

    [Fact]
    public void A_contradiction_stops_only_what_needs_it() => Expect(
        At(0, 10, 30, 60, 100, 150, 210),
        [
            .. Lots("10.00", "20.00", "30.00", "40.00", "50.00", "60.00"), A(1, 2, "20.01", "A1-2b"),
            B(0, 3, "60.00"), B(3, 6, "150.05"), B(0, 6, "210.00"),
        ],
        "A1-2 = A1-2b: 0.01 High",
        "A0-1 A1-2 A2-3 = B0-3: unresolved A1-2 A1-2b",
        "A3-4 A4-5 A5-6 = B3-6: 0.05 High",
        "B0-3 B3-6 = B0-6: 0.05 High");

    // D: assumed labels that would make things look better, or worse

    [Fact]
    public void Assumed_labels_cannot_touch_an_established_error()
    {
        const string error = "A0-1 A1-2 A2-3 A3-4 = B0-4: 0.10 High";
        CaseLabel[] labels = [.. Lots("50.00", "60.01", "75.00", "40.00"), B(0, 4, "225.11")];
        void With(CaseLabel[] assumed, params string[] added) =>
            Expect(At(0, 50, 110.006, 185.006, 225.006), [.. labels, .. assumed.Select(l => l.Assumed())], [error, .. added]);

        With([]);
        // An overall that agrees with the lots.
        With([B(0, 4, "225.01", "X")], "B0-4 = X: 0.10 Warning assumed");
        // A lot that would balance the wrong overall.
        With([A(1, 2, "60.11", "X")], "A1-2 = X: 0.10 Warning assumed");
        // Two assumptions that confirm each other.
        With([A(1, 2, "60.11", "X"), A(1, 2, "60.11", "Y")], "A1-2 = X = Y: 0.10 Warning assumed");
        // More decimals than the established label.
        With([A(1, 2, "60.110", "X")], "A1-2 = X: 0.10 Warning assumed");
        // One that agrees with everything does not make the line look better either.
        With([A(1, 2, "60.01", "X")], "A1-2 = X: agrees assumed");
    }

    [Fact]
    public void An_established_question_is_not_answered_by_an_assumed_label()
    {
        var points = At(0, 50, 110);
        CaseLabel[] established = [A(0, 1, "50.00"), A(0, 1, "50.02", "A0-1b"), B(1, 2, "60.00"), B(0, 2, "110.00")];
        string[] expected = ["A0-1 = A0-1b: 0.02 High", "A0-1 B1-2 = B0-2: unresolved A0-1 A0-1b mixed"];
        Expect(points, established, expected);

        // By arithmetic, the assumed label tells which value fits. The established question stays open.
        Expect(points, [.. established, B(0, 1, "50.00").Assumed()],
            [.. expected, "A0-1 = A0-1b = B0-1: 0.02 Warning assumed", "B0-1 B1-2 = B0-2: agrees assumed"]);
    }

    /// <summary>
    /// Found by random lines (seed 174432) and reduced. The overalls of B are disputed, but their relationship to A is known. The
    /// finder took that to mean that A and B are settled. It then called the assumed chain of B unresolved, and hid 0.10.
    /// </summary>
    [Fact]
    public void A_known_answer_about_a_disputed_overall_does_not_settle_the_rest_of_that_side() => Expect(
        At(0, 37, 93, 181),
        [
            // 93.40 + 87.39 = 180.79, and 37.01 + 143.88 = 180.89.
            A(0, 2, "93.40"), A(2, 3, "87.39"), U(0, 3, "180.79"), B(0, 3, "180.79"), B(0, 3, "180.80", "B0-3b"),
            B(0, 1, "37.01").Assumed(), B(1, 3, "143.88"),
        ],
        "B0-3 = B0-3b = U0-3: 0.01 High",
        "A0-2 A2-3 = U0-3: agrees",
        "A0-2 A2-3 = B0-1 B1-3: 0.10 Warning assumed");

    /// <summary>
    /// The same mistake for a label of unknown side, constructed by hand because no random line showed it. That U0-4 agrees with
    /// A0-1 A1-4 follows from the four established results, although A0-1 is disputed. It says nothing about A0-3 A3-4.
    /// </summary>
    [Fact]
    public void A_known_answer_about_a_disputed_route_does_not_settle_a_label_of_unknown_side() => Expect(
        At(0, 50, 80, 100, 140),
        [
            A(0, 1, "50.00"), A(0, 1, "50.01", "A0-1b"), A(1, 4, "90.00"), A(2, 4, "60.00"), A(3, 4, "40.00"),
            B(0, 1, "50.00"), B(1, 2, "30.00"), U(0, 2, "80.00"), U(0, 4, "140.00"), A(0, 3, "100.10").Assumed(),
        ],
        "A0-1 = A0-1b = B0-1: 0.01 High",
        "B0-1 B1-2 = U0-2: agrees",
        "A1-4 = B1-2 A2-4: agrees mixed",
        "U0-2 A2-4 = U0-4: agrees mixed",
        "A0-3 A3-4 = U0-4: 0.10 Warning assumed");

    /// <summary>A route through the subtotal would be shorter, but it would rest on one more assumption.</summary>
    [Fact]
    public void No_more_is_assumed_than_necessary() => Expect(
        At(0, 50, 110, 185),
        [.. Lots("50.00", "60.00", "75.00"), A(0, 2, "110.00").Assumed(), B(0, 3, "185.00").Assumed()],
        "A0-1 A1-2 = A0-2: agrees assumed",
        "A0-1 A1-2 A2-3 = B0-3: agrees assumed");

    /// <summary>The same with a disputed subtotal. The question about the overall does not depend on it.</summary>
    [Fact]
    public void No_more_is_called_disputed_than_necessary() => Expect(
        At(0, 50, 110, 185),
        [
            .. Lots("50.00", "60.00", "75.00"), A(0, 2, "110.00"), A(0, 2, "110.02", "A0-2b"),
            A(0, 3, "185.00"), A(0, 3, "185.02", "A0-3b"),
        ],
        "A0-2 = A0-2b: 0.02 High",
        "A0-3 = A0-3b: 0.02 High",
        "A0-1 A1-2 = A0-2: unresolved A0-2 A0-2b",
        "A0-1 A1-2 A2-3 = A0-3: unresolved A0-3 A0-3b");

    // E: points that almost coincide

    [Theory]
    [InlineData(0.001)]
    [InlineData(1.00)]
    public void Chains_do_not_continue_across_a_gap(double gap)
    {
        var search = Expect(At(0, 50, 50 + gap, 100 + gap), [A(0, 1, "50.00"), A(2, 3, "50.00"), B(0, 3, "100.00")]);
        Assert.Equal(["A0-1", "A2-3", "B0-3"], search.NotCompared.Select(s => s.ObjectId));
        Assert.All(search.Limitations, l => Assert.Equal(CoverageLimitationKind.NothingToCompareWith, l.Kind));
    }

    // F: the same number at many places

    [Fact]
    public void Equal_values_never_decide_what_belongs_together() => Expect(
        At(0, 50, 100, 150, 200, 250, 300),
        [
            .. Lots("50.00", "50.00", "50.00", "50.00", "50.00", "50.00"), A(0, 3, "150.00"), A(3, 6, "150.00"),
            B(1, 4, "150.00"), B(2, 3, "50.00"),
        ],
        "A0-1 A1-2 A2-3 = A0-3: agrees",
        "A3-4 A4-5 A5-6 = A3-6: agrees",
        "A1-2 A2-3 A3-4 = B1-4: agrees",
        "A2-3 = B2-3: agrees");

    // H: too many routes to list

    [Fact]
    public void One_error_among_a_trillion_routes_is_found_where_it_is()
    {
        // 40 places that can be passed in two ways: 2 to the power of 40 chains from end to end.
        var labels = Enumerable.Range(0, 40).SelectMany(i => new[]
        {
            A(3 * i, 3 * i + 1, "10.00"), A(3 * i + 1, 3 * i + 3, i == 17 ? "20.05" : "20.00"),
            A(3 * i, 3 * i + 2, "20.00"), A(3 * i + 2, 3 * i + 3, "10.00"),
        });
        var line = new TestLine([.. Enumerable.Range(0, 121).Select(i => (i, 10.0 * i))], [.. labels]).ToLine();

        var watch = Stopwatch.StartNew();
        var search = ComparisonFinder.Find(line);
        output.WriteLine($"{watch.ElapsedMilliseconds} ms");

        Assert.True(search.IsComplete);
        Assert.Equal(40, search.Comparisons.Length);
        var different = Assert.Single(search.Comparisons, c => c.Evaluation is ArithmeticResult { Difference: > 0 });
        Assert.Equal(("P51", "P54"), (different.Start.ToString(), different.End.ToString()));
    }

    // J: 0.01 anywhere

    /// <summary>
    /// Every label of every five-point layout, made 0.01 longer on a line that agrees exactly. A comparison must show it, or
    /// the label must be named as not compared.
    /// </summary>
    [Fact]
    [Trait("Category", "Exhaustive")]
    public void A_hundredth_in_any_label_is_found_unless_the_label_is_reported_as_unchecked()
    {
        decimal[] positions = [0m, 31.27m, 58.90m, 97.41m, 140.06m];
        long found = 0, notChecked = 0;
        TestLine.AssertNone(Enumerable.Range(0, Layouts.FivePointCount).Select(i => ($"Layout {i}", Layouts.FivePoints(i).Show(positions))), line =>
        {
            for (var i = 0; i < line.Labels.Length; i++)
            {
                var errors = new decimal[line.Labels.Length];
                errors[i] = 0.01m;
                var search = ComparisonFinder.Find(line.Show(positions, errors).ToLine());
                var isShown = search.Comparisons.Any(c => c.Evaluation is ArithmeticResult { Difference: 0.01m }
                    && c.Dimensions.Any(d => d.Source.ObjectId == line.Labels[i].Key));
                var isUnchecked = search.NotCompared.Any(s => s.ObjectId == line.Labels[i].Key);
                if (isShown == isUnchecked) return $"{line.Labels[i].Key} is {(isShown ? "shown and also reported as unchecked" : "neither shown nor reported")}";
                Interlocked.Increment(ref isShown ? ref found : ref notChecked);
            }
            return null;
        });
        output.WriteLine($"{found:N0} errors found, {notChecked:N0} in labels reported as unchecked");
        // Each of the ten extents has a label in two of three layouts.
        Assert.Equal(Layouts.FivePointCount * 10L * 2 / 3, found + notChecked);
    }

    /// <summary>The example that the design document explains in words.</summary>
    [Fact]
    public void An_ordinary_line_with_two_rows_a_subtotal_and_an_overall() => Expect(
        At(0, 50, 80, 110, 180, 225),
        [
            A(0, 1, "50.00"), A(1, 3, "60.00"), A(3, 4, "70.00"), A(4, 5, "45.00"), A(0, 3, "110.02"), A(0, 5, "225.01"),
            B(0, 2, "80.00"), B(2, 4, "100.00"), B(4, 5, "45.01"),
        ],
        "A4-5 = B4-5: 0.01 High",
        "A0-1 A1-3 = A0-3: 0.02 High",
        "A0-3 A3-4 = B0-2 B2-4: 0.02 Warning",
        "A0-3 A3-4 A4-5 = A0-5: 0.01 Warning");
}
