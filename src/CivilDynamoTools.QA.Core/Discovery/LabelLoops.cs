using System.Collections.Immutable;

namespace CivilDynamoTools.QA.Core.Discovery;

/// <summary>Labels that are connected through shared points.</summary>
/// <param name="IndependentLoops">
/// Ways to go around and return to the start, in any direction along the line, counted without repetition. Each is a
/// relationship between displayed values.
/// </param>
/// <param name="NotInLoop">Nothing else describes these lengths, not even by subtraction.</param>
internal sealed record LabelGroup(int IndependentLoops, ImmutableArray<UsableLabel> InLoop, ImmutableArray<UsableLabel> NotInLoop);

internal static class LabelLoops
{
    /// <remarks>
    /// A depth-first walk along the labels. A label is not part of a loop if nothing beyond it leads back to a point that
    /// was reached before it. Written without recursion, because a line can have thousands of lots in a row.
    /// </remarks>
    public static List<LabelGroup> Find(ImmutableArray<UsableLabel> labels)
    {
        var byPoint = labels.SelectMany(l => new[] { (Point: l.From, Label: l), (Point: l.To, Label: l) }).ToLookup(p => p.Point, p => p.Label);
        // The number of a point says when it was reached. Earliest is the first point that it leads back to.
        var number = new Dictionary<int, int>();
        var earliest = new Dictionary<int, int>();
        var groups = new List<LabelGroup>();

        foreach (var first in labels.Select(l => l.From).Order())
        {
            if (number.ContainsKey(first)) continue;
            var points = 0;
            var (inLoop, notInLoop) = (new List<UsableLabel>(), new List<UsableLabel>());
            var walk = new Stack<(int Point, UsableLabel? Arrived, IEnumerator<UsableLabel> Next)>();
            Enter(first, null);

            while (walk.TryPeek(out var here))
            {
                if (here.Next.MoveNext())
                {
                    var label = here.Next.Current;
                    if (label == here.Arrived) continue;
                    var other = label.From == here.Point ? label.To : label.From;
                    if (!number.TryGetValue(other, out var reached))
                    {
                        Enter(other, label);
                    }
                    else if (reached < number[here.Point])
                    {
                        // Back to an earlier point. Seen from there, the same label is skipped.
                        inLoop.Add(label);
                        earliest[here.Point] = Math.Min(earliest[here.Point], reached);
                    }
                    continue;
                }

                walk.Pop();
                if (here.Arrived is not { } arrived) continue;
                var before = walk.Peek().Point;
                earliest[before] = Math.Min(earliest[before], earliest[here.Point]);
                (earliest[here.Point] > number[before] ? notInLoop : inLoop).Add(arrived);
            }

            groups.Add(new LabelGroup(inLoop.Count + notInLoop.Count - points + 1,
                [.. inLoop.OrderBy(l => l.Index)], [.. notInLoop.OrderBy(l => l.Index)]));

            void Enter(int point, UsableLabel? arrived)
            {
                points++;
                number[point] = earliest[point] = number.Count;
                walk.Push((point, arrived, byPoint[point].GetEnumerator()));
            }
        }
        return groups;
    }
}
