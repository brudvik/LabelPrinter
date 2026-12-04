namespace LabelPrinter;

/// <summary>How the chosen layers move in the order: all the way to the front or back, or one step.</summary>
public enum OrderMove
{
    ToFront,
    Forward,
    Backward,
    ToBack,
}

/// <summary>
/// The order of the layers (later in the list lies in front) and groups. A group is the elements sharing a
/// <see cref="LabelElement.Group"/> number; its members always lie together in the order, so it can be shown
/// as one row and moved as one. Every change here keeps that so: a member moved away from its group leaves it,
/// and a group left with one member is no group.
/// </summary>
public static class LayerOrder
{
    /// <summary>
    /// The list with the elements at <paramref name="selected"/> moved as <paramref name="move"/> says. A step
    /// forward or back passes a whole group at once; a group chosen whole moves whole.
    /// </summary>
    public static List<LabelElement> Move(IReadOnlyList<LabelElement> list, IReadOnlyCollection<int> selected, OrderMove move)
    {
        var chosen = new HashSet<int>(selected.Where(i => i >= 0 && i < list.Count));
        if (chosen.Count == 0) return [.. list];
        List<LabelElement> result;
        switch (move)
        {
            case OrderMove.ToFront:
                result = [.. list.Where((_, i) => !chosen.Contains(i)), .. list.Where((_, i) => chosen.Contains(i))];
                break;
            case OrderMove.ToBack:
                result = [.. list.Where((_, i) => chosen.Contains(i)), .. list.Where((_, i) => !chosen.Contains(i))];
                break;
            default:
                var units = Units(list, chosen);
                if (move == OrderMove.Forward)
                {
                    for (int u = units.Count - 2; u >= 0; u--)
                        if (units[u].Chosen && !units[u + 1].Chosen) (units[u], units[u + 1]) = (units[u + 1], units[u]);
                }
                else
                {
                    for (int u = 1; u < units.Count; u++)
                        if (units[u].Chosen && !units[u - 1].Chosen) (units[u], units[u - 1]) = (units[u - 1], units[u]);
                }
                result = [.. units.SelectMany(u => u.Items)];
                break;
        }
        return Normalize(result);
    }

    /// <summary>
    /// The list with the elements at <paramref name="moving"/> (in their order) put just in front of the
    /// element at <paramref name="after"/>, or at the very back for −1: dragging rows in the layers list.
    /// A single element dropped between two members of a group joins it; dropped elsewhere it leaves its
    /// group. A group moved whole stays one, and never lands inside another (it goes in front of it).
    /// </summary>
    public static List<LabelElement> MoveAfter(IReadOnlyList<LabelElement> list, IReadOnlyCollection<int> moving, int after)
    {
        var set = new HashSet<int>(moving.Where(i => i >= 0 && i < list.Count));
        if (set.Count == 0 || set.Contains(after)) return [.. list];
        var items = list.Where((_, i) => set.Contains(i)).ToList();
        var rest = list.Where((_, i) => !set.Contains(i)).ToList();
        var anchor = after >= 0 ? list[after] : null;
        int at = anchor is null ? 0 : rest.FindIndex(e => ReferenceEquals(e, anchor)) + 1;

        int below = at > 0 ? rest[at - 1].Group : 0, above = at < rest.Count ? rest[at].Group : 0;
        bool inside = below != 0 && below == above;
        bool wholeGroup = items.Count > 1 && items.All(e => e.Group != 0 && e.Group == items[0].Group)
            && list.Count(e => e.Group == items[0].Group) == items.Count;
        if (wholeGroup)
        {
            // Not inside another group: in front of it.
            if (inside) while (at < rest.Count && rest[at].Group == below) at++;
        }
        else if (items.Count == 1)
            items[0] = items[0] with { Group = inside ? below : 0 };
        rest.InsertRange(at, items);
        return Normalize(rest);
    }

    /// <summary>
    /// Makes the elements at <paramref name="selected"/> one group: they come together where the frontmost
    /// of them lies, in their order, under a new group number. Groups are not nested: members of other
    /// groups join the new one.
    /// </summary>
    public static List<LabelElement> Group(IReadOnlyList<LabelElement> list, IReadOnlyCollection<int> selected)
    {
        var set = new HashSet<int>(selected.Where(i => i >= 0 && i < list.Count));
        if (set.Count < 2) return [.. list];
        int id = list.Count == 0 ? 1 : list.Max(e => e.Group) + 1;
        int front = set.Max();
        var members = list.Where((_, i) => set.Contains(i)).Select(e => e with { Group = id }).ToList();
        var rest = list.Where((_, i) => !set.Contains(i)).ToList();
        int at = list.Take(front + 1).Where((_, i) => !set.Contains(i)).Count();
        rest.InsertRange(at, members);
        return Normalize(rest);
    }

    /// <summary>Breaks up every group any of the elements at <paramref name="selected"/> belongs to.</summary>
    public static List<LabelElement> Ungroup(IReadOnlyList<LabelElement> list, IReadOnlyCollection<int> selected)
    {
        var groups = selected.Where(i => i >= 0 && i < list.Count).Select(i => list[i].Group).Where(g => g != 0).ToHashSet();
        return [.. list.Select(e => groups.Contains(e.Group) ? e with { Group = 0 } : e)];
    }

    /// <summary>The indices of every element in the same group as the one at <paramref name="index"/> (itself alone if none).</summary>
    public static List<int> GroupOf(IReadOnlyList<LabelElement> list, int index)
    {
        if (index < 0 || index >= list.Count) return [];
        int g = list[index].Group;
        return g == 0 ? [index] : [.. Enumerable.Range(0, list.Count).Where(i => list[i].Group == g)];
    }

    /// <summary>
    /// Keeps groups together: of a group's members, those apart from its largest unbroken run leave it, and
    /// a group with one member left is dissolved.
    /// </summary>
    public static List<LabelElement> Normalize(List<LabelElement> list)
    {
        foreach (int g in list.Select(e => e.Group).Where(g => g != 0).Distinct().ToList())
        {
            int bestStart = -1, bestLength = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Group != g || (i > 0 && list[i - 1].Group == g)) continue;
                int length = 0;
                while (i + length < list.Count && list[i + length].Group == g) length++;
                if (length > bestLength) (bestStart, bestLength) = (i, length);
            }
            for (int i = 0; i < list.Count; i++)
                if (list[i].Group == g && (bestLength < 2 || i < bestStart || i >= bestStart + bestLength))
                    list[i] = list[i] with { Group = 0 };
        }
        return list;
    }

    /// <summary>One thing that moves as a whole when stepping: a group not split by the choice, or a single element.</summary>
    private sealed record Unit(List<LabelElement> Items, bool Chosen);

    private static List<Unit> Units(IReadOnlyList<LabelElement> list, HashSet<int> chosen)
    {
        var units = new List<Unit>();
        for (int i = 0; i < list.Count;)
        {
            int g = list[i].Group, end = i + 1;
            if (g != 0) while (end < list.Count && list[end].Group == g) end++;
            var range = Enumerable.Range(i, end - i).ToList();
            int picked = range.Count(chosen.Contains);
            if (picked == 0 || picked == range.Count)
                units.Add(new Unit([.. range.Select(k => list[k])], picked > 0));
            else
                units.AddRange(range.Select(k => new Unit([list[k]], chosen.Contains(k)))); // split by the choice: members step alone
            i = end;
        }
        return units;
    }
}
