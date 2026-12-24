using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SmartSort.Sorting;
using SmartSort.UI;
using SPTushonka.Reflection.Patching;

namespace SmartSort.Patches;

/// <summary>
/// The stock "Sort" button on the stash/container grid panel opens the Smart Sort menu
/// (direction, which containers to fill, whether to compact container contents).
/// </summary>
public class GridSortPanelButtonPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(GridSortPanel), "ButtonClickHandler");
    }

    [PatchPrefix]
    private static bool Prefix(GridSortPanel __instance)
    {
        if (SmartSorter.IsBusy)
        {
            return false;
        }
        if (__instance._controller == null || __instance._item == null)
        {
            return true;
        }
        SortMenuBehaviour.Open(__instance._controller, __instance._item);
        return false;
    }
}

/// <summary>
/// Fallback in case something calls GridSortPanel.Sort directly (bypassing ButtonClickHandler).
/// </summary>
public class GridSortPanelSortPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(GridSortPanel), "Sort");
    }

    [PatchPrefix]
    private static bool Prefix(GridSortPanel __instance)
    {
        if (SmartSorter.IsBusy)
        {
            return false;
        }
        if (__instance._controller == null || __instance._item == null)
        {
            return true;
        }
        SortMenuBehaviour.Open(__instance._controller, __instance._item);
        return false;
    }
}

/// <summary>
/// Remember the panel so the F9 hotkey can open the menu for the stash / open container.
/// </summary>
[IgnoreAutoPatch] // enabled manually in plugin Load after the UI exists
public class GridSortPanelShowPatch : ModulePatch
{
    protected override MethodBase GetTargetMethod()
    {
        return AccessTools.Method(typeof(GridSortPanel), "Show");
    }

    [PatchPostfix]
    private static void Postfix(GridSortPanel __instance)
    {
        SortMenuBehaviour.RememberPanel(__instance);
    }
}
