namespace CivilDynamoTools.QA.Core.Assessment;

/// <summary>Items by number, joined into groups.</summary>
internal sealed class Groups(int count)
{
    private readonly int[] _next = [.. Enumerable.Range(0, count)];

    public int Of(int item)
    {
        while (_next[item] != item) item = _next[item] = _next[_next[item]];
        return item;
    }

    // The lower number represents the group, so the order in which items are joined has no effect.
    public void Join(int one, int other)
    {
        (one, other) = (Of(one), Of(other));
        _next[Math.Max(one, other)] = Math.Min(one, other);
    }
}
