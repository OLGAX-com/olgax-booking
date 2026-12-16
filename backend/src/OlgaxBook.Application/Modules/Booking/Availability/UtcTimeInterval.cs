namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Immutable half-open UTC time interval <c>[StartAtUtc, EndAtUtc)</c> used by the
/// Module 2 availability engine (<c>M2-F02</c>).
/// </summary>
public readonly record struct UtcTimeInterval
{
    public DateTimeOffset StartAtUtc { get; }
    public DateTimeOffset EndAtUtc { get; }

    public TimeSpan Duration => EndAtUtc - StartAtUtc;

    public UtcTimeInterval(DateTimeOffset startAtUtc, DateTimeOffset endAtUtc)
    {
        var normalizedStart = startAtUtc.ToUniversalTime();
        var normalizedEnd = endAtUtc.ToUniversalTime();

        if (normalizedEnd <= normalizedStart)
        {
            throw new ArgumentException("EndAtUtc must be strictly greater than StartAtUtc.", nameof(endAtUtc));
        }

        StartAtUtc = normalizedStart;
        EndAtUtc = normalizedEnd;
    }

    /// <summary>
    /// Attempts to create a valid <see cref="UtcTimeInterval"/>; returns <c>null</c> when
    /// <paramref name="endAtUtc"/> is not strictly after <paramref name="startAtUtc"/>.
    /// </summary>
    public static UtcTimeInterval? TryCreate(DateTimeOffset startAtUtc, DateTimeOffset endAtUtc)
    {
        var normalizedStart = startAtUtc.ToUniversalTime();
        var normalizedEnd = endAtUtc.ToUniversalTime();
        return normalizedEnd > normalizedStart
            ? new UtcTimeInterval(normalizedStart, normalizedEnd)
            : null;
    }

    /// <summary>
    /// Sorts intervals ascending by <see cref="StartAtUtc"/> and merges overlapping or directly adjacent intervals.
    /// </summary>
    public static IReadOnlyList<UtcTimeInterval> NormalizeAndMerge(IEnumerable<UtcTimeInterval> intervals)
    {
        ArgumentNullException.ThrowIfNull(intervals);

        var ordered = intervals
            .OrderBy(i => i.StartAtUtc)
            .ThenBy(i => i.EndAtUtc)
            .ToList();

        if (ordered.Count <= 1)
        {
            return ordered;
        }

        var merged = new List<UtcTimeInterval>(ordered.Count) { ordered[0] };
        for (var index = 1; index < ordered.Count; index++)
        {
            var current = merged[^1];
            var next = ordered[index];

            if (next.StartAtUtc <= current.EndAtUtc)
            {
                var combinedEnd = next.EndAtUtc > current.EndAtUtc ? next.EndAtUtc : current.EndAtUtc;
                merged[^1] = new UtcTimeInterval(current.StartAtUtc, combinedEnd);
            }
            else
            {
                merged.Add(next);
            }
        }

        return merged;
    }

    /// <summary>
    /// Combines two interval sets and merges any overlaps or touching boundaries.
    /// </summary>
    public static IReadOnlyList<UtcTimeInterval> Union(
        IReadOnlyList<UtcTimeInterval> first,
        IReadOnlyList<UtcTimeInterval> second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        if (first.Count == 0)
        {
            return NormalizeAndMerge(second);
        }

        if (second.Count == 0)
        {
            return NormalizeAndMerge(first);
        }

        var combined = new List<UtcTimeInterval>(first.Count + second.Count);
        combined.AddRange(first);
        combined.AddRange(second);
        return NormalizeAndMerge(combined);
    }

    /// <summary>
    /// Computes the normalized intersection of two interval sets.
    /// </summary>
    public static IReadOnlyList<UtcTimeInterval> Intersect(
        IReadOnlyList<UtcTimeInterval> left,
        IReadOnlyList<UtcTimeInterval> right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (left.Count == 0 || right.Count == 0)
        {
            return [];
        }

        var normalizedLeft = NormalizeAndMerge(left);
        var normalizedRight = NormalizeAndMerge(right);
        var intersections = new List<UtcTimeInterval>();

        var leftIndex = 0;
        var rightIndex = 0;

        while (leftIndex < normalizedLeft.Count && rightIndex < normalizedRight.Count)
        {
            var a = normalizedLeft[leftIndex];
            var b = normalizedRight[rightIndex];

            var overlapStart = a.StartAtUtc > b.StartAtUtc ? a.StartAtUtc : b.StartAtUtc;
            var overlapEnd = a.EndAtUtc < b.EndAtUtc ? a.EndAtUtc : b.EndAtUtc;

            if (overlapEnd > overlapStart)
            {
                intersections.Add(new UtcTimeInterval(overlapStart, overlapEnd));
            }

            if (a.EndAtUtc < b.EndAtUtc)
            {
                leftIndex++;
            }
            else
            {
                rightIndex++;
            }
        }

        return intersections;
    }

    /// <summary>
    /// Subtracts all <paramref name="exclusions"/> from <paramref name="source"/> and returns
    /// sorted, non-overlapping remaining intervals.
    /// </summary>
    public static IReadOnlyList<UtcTimeInterval> Subtract(
        IReadOnlyList<UtcTimeInterval> source,
        IReadOnlyList<UtcTimeInterval> exclusions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(exclusions);

        if (source.Count == 0)
        {
            return [];
        }

        var normalizedSource = NormalizeAndMerge(source);
        if (exclusions.Count == 0)
        {
            return normalizedSource;
        }

        var normalizedExclusions = NormalizeAndMerge(exclusions);
        var remaining = new List<UtcTimeInterval>(normalizedSource.Count);

        foreach (var interval in normalizedSource)
        {
            var cursor = interval.StartAtUtc;

            foreach (var exclusion in normalizedExclusions)
            {
                if (exclusion.EndAtUtc <= cursor)
                {
                    continue;
                }

                if (exclusion.StartAtUtc >= interval.EndAtUtc)
                {
                    break;
                }

                if (exclusion.StartAtUtc > cursor)
                {
                    remaining.Add(new UtcTimeInterval(cursor, exclusion.StartAtUtc));
                }

                if (exclusion.EndAtUtc > cursor)
                {
                    cursor = exclusion.EndAtUtc;
                }

                if (cursor >= interval.EndAtUtc)
                {
                    break;
                }
            }

            if (cursor < interval.EndAtUtc)
            {
                remaining.Add(new UtcTimeInterval(cursor, interval.EndAtUtc));
            }
        }

        return remaining;
    }
}
