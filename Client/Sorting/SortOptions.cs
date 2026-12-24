namespace SmartSort.Sorting;

public enum SortDirection
{
    TopToBottom,
    BottomToTop,
}

public enum SortLanguage
{
    English,
    Russian,
}

public sealed class SortOptions
{
    public SortDirection Direction { get; set; } = SortDirection.TopToBottom;
    public bool FillCases { get; set; } = true;
    public bool FillBackpacks { get; set; } = true;
    public bool FillRigs { get; set; } = true;
    public bool CompactContainers { get; set; } = true;

    public SortOptions Clone()
    {
        return new SortOptions
        {
            Direction = Direction,
            FillCases = FillCases,
            FillBackpacks = FillBackpacks,
            FillRigs = FillRigs,
            CompactContainers = CompactContainers,
        };
    }
}
