using BepInEx;
using BepInEx.Unity.IL2CPP;
using SmartSort.UI;
using SmartSort.Utils;
using SPTushonka.Reflection.Patching;

namespace SmartSort;

[BepInPlugin("com.corevel.smartsort", "corevel-SmartSort", "1.3.0")]
public class SmartSortPlugin : BasePlugin
{
    public override void Load()
    {
        L.SetLogger(Log);
        SmartSortSettings.Bind(Config);
        SortMenuBehaviour.EnsureInstance();

        var patchManager = new PatchManager(this, true);
        patchManager.EnablePatches();
        patchManager.EnablePatch(new Patches.GridSortPanelShowPatch());

        L.Info("[SmartSort] Loaded 1.3.0: smart sorting by categories, English/Russian menu, direction and container options");
    }
}
