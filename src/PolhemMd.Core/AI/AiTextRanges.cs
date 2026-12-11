namespace PolhemMd.AI;

/// <summary>
/// The parts of a document that came from the AI and that the user has not changed since: a sorted list of ranges
/// that do not touch. Text the user types or deletes inside a range is taken out of it.
/// </summary>
internal sealed class AiTextRanges
{
    private readonly List<(int Start, int Length)> _ranges = [];

    public IReadOnlyList<(int Start, int Length)> Ranges => _ranges;

    public void Clear() => _ranges.Clear();

    /// <summary>Replaces the ranges with ones known to be sorted and apart, such as an earlier copy of <see cref="Ranges"/>.</summary>
    public void Set(IEnumerable<(int Start, int Length)> ranges)
    {
        _ranges.Clear();
        _ranges.AddRange(ranges);
    }

    /// <summary>Adds text the AI wrote, joining it with ranges it overlaps or touches.</summary>
    public void Add(int start, int length)
    {
        if (length <= 0)
        {
            return;
        }
        var end = start + length;
        var index = 0;
        while (index < _ranges.Count && _ranges[index].Start + _ranges[index].Length < start)
        {
            index++;
        }
        while (index < _ranges.Count && _ranges[index].Start <= end)
        {
            start = Math.Min(start, _ranges[index].Start);
            end = Math.Max(end, _ranges[index].Start + _ranges[index].Length);
            _ranges.RemoveAt(index);
        }
        _ranges.Insert(index, (start, end - start));
    }

    /// <summary>
    /// Follows an edit by the user that replaced <paramref name="removed"/> characters at <paramref name="start"/> with
    /// <paramref name="inserted"/> new ones: the edited part leaves the ranges, and the ranges after it move.
    /// </summary>
    public void Edit(int start, int removed, int inserted)
    {
        var delta = inserted - removed;
        var changeEnd = start + removed;
        var result = new List<(int Start, int Length)>(_ranges.Count + 1);
        foreach (var (rangeStart, length) in _ranges)
        {
            var rangeEnd = rangeStart + length;
            if (rangeEnd <= start)
            {
                result.Add((rangeStart, length));
            }
            else if (rangeStart >= changeEnd)
            {
                result.Add((rangeStart + delta, length));
            }
            else
            {
                if (rangeStart < start)
                {
                    result.Add((rangeStart, start - rangeStart));
                }
                if (rangeEnd > changeEnd)
                {
                    result.Add((changeEnd + delta, rangeEnd - changeEnd));
                }
            }
        }
        _ranges.Clear();
        _ranges.AddRange(result);
    }

    /// <summary>
    /// Finds the one edit that turns <paramref name="before"/> into <paramref name="after"/>, as the start, the
    /// characters removed and the characters inserted; <see langword="null"/> when they are the same.
    /// </summary>
    public static (int Start, int Removed, int Inserted)? Difference(string before, string after)
    {
        if (string.Equals(before, after, StringComparison.Ordinal))
        {
            return null;
        }
        var prefix = before.AsSpan().CommonPrefixLength(after);
        var maxSuffix = Math.Min(before.Length, after.Length) - prefix;
        var suffix = 0;
        while (suffix < maxSuffix && before[before.Length - 1 - suffix] == after[after.Length - 1 - suffix])
        {
            suffix++;
        }
        return (prefix, before.Length - prefix - suffix, after.Length - prefix - suffix);
    }
}
