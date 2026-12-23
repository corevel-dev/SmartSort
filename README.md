# Smart Sort

**One-click smart stash sorting for SPT 5** — click the stock **Sort** button and your stash is instantly reorganized: matching items go into their containers, and everything else is packed from smaller items to larger ones with minimal gaps.

- **Author:** corevel
- **Version:** 1.1.0
- **Mod GUID:** `com.corevel.smartsort`
- **Tested with:** SPT 5.0.0 (EFT 1.3.5.1.48982), client-only (no server mod)
- **License:** MIT

## Features

- **No menu, no extra clicks.** The built-in Sort button on the stash / container grid panel is replaced by one deterministic smart sort.
- **Specialized containers first.** Items are put into the containers that accept them by their grid filters:
  - junk → junk box,
  - ammo → ammo case,
  - keys → key tool / key holder,
  - weapons → weapon case,
  - meds → med case, and so on.
  - Containers are ranked by how specialized they are: the fewer different item categories a container accepts, the earlier it is filled. Universal containers (THICC cases, backpacks, rigs) are filled last, with whatever a specialized container could not take.
- **From smaller to larger.** Items are arranged so smaller items occupy the top/left and larger items follow below. The packer tries several ascending-size heuristics with rotation and best-contact placement, and keeps the layout that uses the fewest rows — i.e. leaves the fewest gaps.
- **Containers are sorted too.** Existing content of every container is compacted first, then new matching items are placed into its free cells, and finally the whole container is re-packed. The root grid is packed last.
- **Safe by design:** only standard inventory moves (the same transactions the game uses for drag & drop and the stock sort); items are never deleted, split or merged; containers are never put inside containers; pinned/locked/immovable items stay in place and are treated as obstacles; grid filters and item rotations are respected.
- **Zero dependencies, no configuration, no network access, client-only.** Nothing on the server needs to be installed.

## Installation

1. Download `corevel-SmartSort-1.1.0.zip`.
2. Extract it into your SPT root folder (the folder with `EscapeFromTarkov.exe`), merging folders.
3. Start SPT as usual.

The archive contains an installation-ready layout:

```
BepInEx/plugins/corevel-SmartSort/SmartSort.dll
README.md
LICENSE
```

After starting the game, `BepInEx\LogOutput.log` should contain:

```
[Info   :  BepInXDX] Loading [corevel-SmartSort 1.1.0]
[Info   :corevel-SmartSort PatchManager] Enabled 2 patches
[Info   :corevel-SmartSort] [SmartSort] Loaded: smart sorting (containers first, small to large, minimum gaps)
```

## Usage

- Open your stash (or any container) and press the **Sort** button.
- A small **«Сортировка...»** box is shown in the top center while the sort is running (usually well under a second).
- That's it. Pressing the button again simply re-sorts the current layout.

## Important notes and limitations (v1.1.0)

- **No stack merging.** Separate stacks of the same item stay separate.
- **Multi-grid containers:** inside one container that has several grids, items are not moved between its grids; each grid is packed separately. (A container as a whole is still moved into the stash grid normally.)
- **Containers are never nested:** cases, backpacks, rigs and other items with grids are not put inside other containers; they stay in the root grid.
- **Untouchable items:** if some movable items in a grid cannot be placed around pinned/locked items by any heuristic, that grid is left unchanged and a warning is written to the log.
- **Scope:** only the direct contents of the panel you clicked are processed; nested containers inside items are not touched (their own contents are compacted only for direct container items of the root). Items attached inside weapons/armor (mods, magazines, plates) are not modified.
- **No value/weight sorting options:** the order is always containers first, then smaller → larger.

## Building from source

Requirements: Windows, .NET SDK 10, SPT 5.0.0 installed at `C:\SPT` (or pass `-p:SPTPath=<your SPT folder>\`).

```powershell
dotnet build .\Client\SmartSort.Client.csproj -c Release
```

The project output is copied to `<SPTPath>\BepInEx\plugins\corevel-SmartSort\`.

NuGet packages: `BepInEx.Unity.IL2CPP` 6.0.0-be.94, `EscapeFromTushonka.GameLibs` 1.3.5.1-48982.8, `SPTushonka.Modules` 5.0.0.

Offline packer tests (no game needed):

```powershell
dotnet run --project .\tools\PackerTest\PackerTest.csproj -c Release
```

## How it works (technical)

- Harmony prefixes on `EFT.UI.DragAndDrop.GridSortPanel.ButtonClickHandler` and `GridSortPanel.Sort` replace the stock sorting with `SmartSorter.RunAsync(controller, root)`.
- Container specialization is derived at runtime from `Grid.CheckCompatibility` and the actual movable items: a container accepting fewer item categories is processed first, smaller capacity first on ties.
- Container filling: compact container → collect movable non-container items from the root accepted by `CheckCompatibility` → plan the best subset into the currently free cells with the ascending-size packer → move items one by one with `ItemManipulator.Move(..., simulate: true)` and `InventoryController.TryRunNetworkTransaction` → re-pack the container.
- Re-packing a grid: remove movable items with `Grid.Remove(item, simulate: false)`, add them at planned `LocationInGrid(x, y, rotation)` with `Grid.Add(..., simulate: false)`, roll the live state back, then send one `ApplySortItemsPositionResult` (wrapped in `OperationResult`) through `TryRunNetworkTransaction`; the server applies it via the standard `ApplyInventoryChanges` action.
- Packer (`Client/Packing/GridPacker.cs`) is pure managed C#: orders `SizeAsc`, `MaxSideAsc`, `HeightAsc`, `WidthAsc` × placement policies best-contact / first-fit, scored by fewest rows used and fewest single-cell holes.

## Credits

- Author: **corevel**.
- Built for SPT 5 (Single Player Tushonka). Thanks to the SPT/Tushonka team for the modding API and to the community for tooling.

## License

MIT — see [LICENSE](LICENSE).
