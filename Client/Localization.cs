using SmartSort.Sorting;

namespace SmartSort;

/// <summary>Menu and notification texts. English is the default; Russian is optional.</summary>
public static class Loc
{
    private static bool Ru => SmartSortSettings.Language == SortLanguage.Russian;

    public static string Title => Ru ? "Умная сортировка" : "Smart Sort";
    public static string Subtitle => Ru ? "Выберите, как сортировать, и нажмите «Сортировать»" : "Choose how to sort, then press Sort";

    public static string SectionDirection => Ru ? "НАПРАВЛЕНИЕ" : "DIRECTION";
    public static string DirTop => Ru ? "Сверху вниз" : "Top to bottom";
    public static string DirBottom => Ru ? "Снизу вверх" : "Bottom to top";
    public static string DirTopHint => Ru
        ? "Мелкие предметы сверху, крупные — ниже; свободное место остаётся внизу."
        : "Small items on top, larger items below; free space stays at the bottom.";
    public static string DirBottomHint => Ru
        ? "Мелкие предметы снизу, крупные — выше; свободное место остаётся вверху."
        : "Small items at the bottom, larger items above; free space stays at the top.";

    public static string SectionContainers => Ru ? "СКЛАДЫВАТЬ ПРЕДМЕТЫ В КОНТЕЙНЕРЫ" : "MOVE ITEMS INTO CONTAINERS";
    public static string Cases => Ru ? "Кейсы и ящики" : "Cases and boxes";
    public static string Backpacks => Ru ? "Рюкзаки" : "Backpacks";
    public static string Rigs => Ru ? "Разгрузки" : "Tactical rigs";
    public static string CompactContainers => Ru ? "Уплотнять содержимое контейнеров" : "Compact container contents";
    public static string On => Ru ? "ВКЛ" : "ON";
    public static string Off => Ru ? "ВЫКЛ" : "OFF";

    public static string LanguageToggle => Ru ? "Язык: Русский (нажмите, чтобы сменить)" : "Language: English (click to switch)";

    public static string Hint => Ru
        ? "Закреплённые контейнеры остаются на месте, но в них можно складывать. Предметы группируются по категориям. Настройки запоминаются."
        : "Pinned containers stay in place but still accept matching items. Items are grouped by category. Settings are saved.";

    public static string SortButton => Ru ? "Сортировать" : "Sort";
    public static string CancelButton => Ru ? "Отмена" : "Cancel";

    public static string Busy => Ru ? "Сортировка..." : "Sorting...";
    public static string Done => Ru ? "Готово" : "Done";
    public static string Error => Ru ? "Ошибка" : "Error";
    public static string ErrorPrefix => Ru ? "SmartSort: ошибка сортировки — " : "SmartSort: sorting failed — ";
}
