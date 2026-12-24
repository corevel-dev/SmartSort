using BepInEx.Configuration;
using SmartSort.Sorting;

namespace SmartSort;

/// <summary>Persisted menu choices (BepInEx config: BepInEx/config/com.corevel.smartsort.cfg).</summary>
public static class SmartSortSettings
{
    private static ConfigEntry<SortLanguage> _language;
    private static ConfigEntry<SortDirection> _direction;
    private static ConfigEntry<bool> _fillCases;
    private static ConfigEntry<bool> _fillBackpacks;
    private static ConfigEntry<bool> _fillRigs;
    private static ConfigEntry<bool> _compactContainers;

    public static void Bind(ConfigFile config)
    {
        _language = config.Bind(
            "General",
            "Language",
            SortLanguage.English,
            "Menu language: English (default) or Russian."
        );
        _direction = config.Bind(
            "Sorting",
            "Direction",
            SortDirection.TopToBottom,
            "Sorting direction: TopToBottom (small items on top, empty space at the bottom) or BottomToTop (small items at the bottom, empty space on top)."
        );
        _fillCases = config.Bind(
            "Sorting",
            "FillCases",
            true,
            "Move matching items into cases, boxes and other non-backpack/non-rig containers (junk box, ammo cases, med cases, weapon cases, THICC cases, ...)."
        );
        _fillBackpacks = config.Bind(
            "Sorting",
            "FillBackpacks",
            true,
            "Move matching items into backpacks."
        );
        _fillRigs = config.Bind(
            "Sorting",
            "FillRigs",
            true,
            "Move matching items into tactical rigs / chest rigs."
        );
        _compactContainers = config.Bind(
            "Sorting",
            "CompactContainers",
            true,
            "Repack the contents of containers in place (also when they are not filled with new items)."
        );
    }

    public static SortLanguage Language => _language != null ? _language.Value : SortLanguage.English;

    public static void ToggleLanguage()
    {
        if (_language == null) return;
        _language.Value = _language.Value == SortLanguage.English ? SortLanguage.Russian : SortLanguage.English;
    }

    public static SortOptions Snapshot()
    {
        return new SortOptions
        {
            Direction = _direction != null ? _direction.Value : SortDirection.TopToBottom,
            FillCases = _fillCases == null || _fillCases.Value,
            FillBackpacks = _fillBackpacks == null || _fillBackpacks.Value,
            FillRigs = _fillRigs == null || _fillRigs.Value,
            CompactContainers = _compactContainers == null || _compactContainers.Value,
        };
    }

    public static void Save(SortOptions options)
    {
        if (options == null) return;
        if (_direction != null && _direction.Value != options.Direction) _direction.Value = options.Direction;
        if (_fillCases != null && _fillCases.Value != options.FillCases) _fillCases.Value = options.FillCases;
        if (_fillBackpacks != null && _fillBackpacks.Value != options.FillBackpacks) _fillBackpacks.Value = options.FillBackpacks;
        if (_fillRigs != null && _fillRigs.Value != options.FillRigs) _fillRigs.Value = options.FillRigs;
        if (_compactContainers != null && _compactContainers.Value != options.CompactContainers) _compactContainers.Value = options.CompactContainers;
    }
}
