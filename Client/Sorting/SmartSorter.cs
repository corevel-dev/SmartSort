using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using SmartSort.Packing;
using SmartSort.Utils;
using SPTushonka.Reflection.Il2Cpp;

namespace SmartSort.Sorting;

/// <summary>
/// Game-side planner/executor for the smart sort:
///   1. Specialized containers (ammo case, key tools, med cases, weapon cases, junk boxes, ...)
///      are filled first with the matching items, most specialized / smallest first.
///   2. Everything is packed from smaller items to larger items, minimizing gaps.
/// Options (direction, which container kinds to fill, whether to compact container contents)
/// come from the in-game menu / BepInEx config.
/// </summary>
public static class SmartSorter
{
    public static bool IsBusy { get; private set; }
    public static string Status { get; private set; } = "";

    private enum ContainerKind
    {
        Case,
        Backpack,
        Rig,
    }

    public static async void RunAsync(InventoryController controller, CompoundItem root, SortOptions options)
    {
        if (IsBusy || controller == null || root == null)
        {
            return;
        }

        options ??= SmartSortSettings.Snapshot();
        IsBusy = true;
        Status = Loc.Busy;
        try
        {
            var rootName = SafeName(root);
            L.Info(
                $"[SmartSort] Start sorting {rootName} ({root.Id}): direction={options.Direction}, " +
                $"cases={options.FillCases}, backpacks={options.FillBackpacks}, rigs={options.FillRigs}, " +
                $"compactContainers={options.CompactContainers}"
            );

            if (options.FillCases || options.FillBackpacks || options.FillRigs)
            {
                // Containers are processed from the most specialized (fewest accepted item categories,
                // then smallest capacity) to the most general ones (like a THICC case).
                // Pinned containers are included: they stay where they are, but still accept items.
                var containerIds = RankFillContainers(root, controller, options);
                foreach (var containerId in containerIds)
                {
                    if (!IsStillInRoot(root, containerId, out var container))
                    {
                        continue;
                    }
                    await FillContainer(root, container, controller, options);
                }
            }

            if (options.CompactContainers)
            {
                foreach (var container in GetTopLevelContainers(root).ToList())
                {
                    await RepackAllGrids(container, controller, options.Direction);
                }
            }

            // Repack the root grid(s) last: remaining items are placed smaller -> larger.
            await RepackAllGrids(root, controller, options.Direction);

            Status = Loc.Done;
            L.Info($"[SmartSort] Done sorting {rootName}");
        }
        catch (Exception ex)
        {
            Status = Loc.Error;
            L.Error("[SmartSort] Failed: " + ex);
            Notify(Loc.ErrorPrefix + ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static void Notify(string text)
    {
        try
        {
            NotificationManager.DisplayWarningNotification(text);
        }
        catch
        {
            // notifications are best-effort only
        }
    }

    private static string SafeName(Item item)
    {
        try
        {
            return item.ShortName ?? item.Name ?? item.Id;
        }
        catch
        {
            return item.Id;
        }
    }

    // ---------------------------------------------------------------------
    // Item helpers
    // ---------------------------------------------------------------------

    private static bool IsContainer(Item item)
    {
        return item is CompoundItem compound && compound.Grids != null && compound.Grids.Length > 0;
    }

    private static ContainerKind KindOf(CompoundItem container)
    {
        if (container is Backpack) return ContainerKind.Backpack;
        if (container is ChestRig) return ContainerKind.Rig;
        return ContainerKind.Case;
    }

    private static bool IsFillAllowed(ContainerKind kind, SortOptions options)
    {
        return kind switch
        {
            ContainerKind.Case => options.FillCases,
            ContainerKind.Backpack => options.FillBackpacks,
            ContainerKind.Rig => options.FillRigs,
            _ => false,
        };
    }

    private static int Capacity(CompoundItem container)
    {
        var sum = 0;
        foreach (var grid in container.Grids)
        {
            sum += grid.GridWidth * grid.GridHeight;
        }
        return sum;
    }

    private static List<CompoundItem> GetTopLevelContainers(CompoundItem root)
    {
        var result = new List<CompoundItem>();
        foreach (var item in DirectItems(root))
        {
            if (item is CompoundItem compound && compound.Id != root.Id && compound.Grids != null && compound.Grids.Length > 0)
            {
                result.Add(compound);
            }
        }
        return result;
    }

    private static bool IsStillInRoot(CompoundItem root, string containerId, out CompoundItem container)
    {
        container = null;
        foreach (var item in DirectItems(root))
        {
            if (item.Id == containerId && item is CompoundItem compound)
            {
                container = compound;
                return true;
            }
        }
        return false;
    }

    private static IEnumerable<Item> DirectItems(CompoundItem compound)
    {
        foreach (var grid in compound.Grids)
        {
            var list = grid.ItemCollection?.ItemsList;
            if (list == null) continue;
            foreach (var item in list)
            {
                yield return item;
            }
        }
    }

    private static bool IsMovable(Item item, InventoryController controller)
    {
        if (item == null || item.PinLockState != EItemPinLockState.Free)
        {
            return false;
        }
        return ItemManipulator.CanModifyItem(item, item.Parent, controller, out _);
    }

    private static (int w, int h) BaseSize(Item item)
    {
        var size = item.CalculateCellSize();
        return (size.X, size.Y);
    }

    /// <summary>Category order for packing: roughly from smaller typical items to larger ones.</summary>
    private static int Classify(Item item)
    {
        if (item is Key) return 0;
        if (item is Money) return 1;
        if (item is Meds) return 2;
        if (item is FoodDrink) return 3;
        if (item is Ammo) return 4;
        if (item is ArmoredEquipment) return 5;
        if (item is Weapon) return 6;
        if (IsContainer(item)) return 7;
        return 8;
    }

    private static bool Accepts(CompoundItem container, Item item)
    {
        foreach (var grid in container.Grids)
        {
            if (grid.CheckCompatibility(item))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Container order: the fewer different item categories a container accepts, the more specialized it is.
    /// Ammo cases, key tools, med cases and weapon cases therefore get their matching items before
    /// universal containers (THICC cases, backpacks, rigs) are considered. Ties: smaller capacity first.
    /// Pinned containers are included (they stay in place but can still receive matching items).
    /// </summary>
    private static List<string> RankFillContainers(CompoundItem root, InventoryController controller, SortOptions options)
    {
        var movableItems = new List<Item>();
        foreach (var item in DirectItems(root))
        {
            if (!IsContainer(item) && IsMovable(item, controller))
            {
                movableItems.Add(item);
            }
        }
        var categories = movableItems.Select(Classify).Distinct().ToList();

        var ranked = new List<(string id, int accepted, int capacity)>();
        foreach (var item in DirectItems(root))
        {
            if (item is not CompoundItem container || container.Id == root.Id) continue;
            if (container.Grids == null || container.Grids.Length == 0) continue;
            if (!IsFillAllowed(KindOf(container), options)) continue;

            var accepted = 0;
            foreach (var category in categories)
            {
                var any = false;
                foreach (var candidate in movableItems)
                {
                    if (candidate.Id != container.Id && Classify(candidate) == category && Accepts(container, candidate))
                    {
                        any = true;
                        break;
                    }
                }
                if (any) accepted++;
            }
            ranked.Add((container.Id, accepted == 0 ? int.MaxValue : accepted, Capacity(container)));
        }

        return ranked
            .OrderBy(r => r.accepted)
            .ThenBy(r => r.capacity)
            .ThenBy(r => r.id)
            .Select(r => r.id)
            .ToList();
    }

    private static List<PackItem> BuildPackItems(IReadOnlyList<Item> items)
    {
        var packItems = new List<PackItem>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var (w, h) = BaseSize(items[i]);
            packItems.Add(new PackItem
            {
                Id = i,
                W = w,
                H = h,
                Group = Classify(items[i]),
                Order = i,
                CanRotate = true,
            });
        }
        return packItems;
    }

    // ---------------------------------------------------------------------
    // Direction handling: packer always works "from its origin edge",
    // for BottomToTop the real grid is vertically flipped while packing.
    // ---------------------------------------------------------------------

    private static int RealY(int gridHeight, int placementY, int placementH, bool flip)
    {
        return flip ? gridHeight - placementY - placementH : placementY;
    }

    private static void MarkCells(bool[,] mask, int maskWidth, int maskHeight, int x, int y, int w, int h, bool flip)
    {
        // (x, y, w, h) are real-grid coordinates.
        for (var realY = y; realY < y + h; realY++)
        {
            var py = flip ? maskHeight - 1 - realY : realY;
            if (py < 0 || py >= maskHeight) continue;
            for (var px = x; px < x + w; px++)
            {
                if (px >= 0 && px < maskWidth) mask[py, px] = true;
            }
        }
    }

    private static bool[,] BuildMask(Grid grid, bool flip)
    {
        var w = grid.GridWidth;
        var h = grid.GridHeight;
        var mask = new bool[h, w];
        var list = grid.ItemCollection?.ItemsList;
        if (list == null) return mask;
        foreach (var item in list)
        {
            var loc = grid.GetItemLocation(item);
            if (loc == null) continue;
            var (bw, bh) = BaseSize(item);
            var (fw, fh) = loc.r == ItemRotation.Vertical ? (bh, bw) : (bw, bh);
            MarkCells(mask, w, h, loc.x, loc.y, fw, fh, flip);
        }
        return mask;
    }

    // ---------------------------------------------------------------------
    // Repacking of a single grid in place (smaller items -> larger items)
    // ---------------------------------------------------------------------

    private static async System.Threading.Tasks.Task RepackAllGrids(CompoundItem container, InventoryController controller, SortDirection direction)
    {
        foreach (var grid in container.Grids)
        {
            await RepackGrid(container, grid, controller, direction);
        }
    }

    private static async System.Threading.Tasks.Task<bool> RepackGrid(CompoundItem container, Grid grid, InventoryController controller, SortDirection direction)
    {
        var w = grid.GridWidth;
        var h = grid.GridHeight;
        var list = grid.ItemCollection?.ItemsList;
        if (list == null || list.Count == 0 || w <= 0 || h <= 0)
        {
            return true;
        }
        var flip = direction == SortDirection.BottomToTop;

        var movable = new List<Item>();
        var fixedItems = new List<Item>();
        foreach (var item in list)
        {
            if (IsMovable(item, controller)) movable.Add(item);
            else fixedItems.Add(item);
        }
        if (movable.Count == 0)
        {
            return true;
        }

        // Pinned/locked/otherwise immovable items (for example pinned cases at the top of the stash)
        // stay in place and are treated as obstacles.
        var baseMask = new bool[h, w];
        foreach (var item in fixedItems)
        {
            var loc = grid.GetItemLocation(item);
            if (loc == null) continue;
            var (bw, bh) = BaseSize(item);
            var (fw, fh) = loc.r == ItemRotation.Vertical ? (bh, bw) : (bw, bh);
            MarkCells(baseMask, w, h, loc.x, loc.y, fw, fh, flip);
        }

        // "Original order" tie-breaker: current top-left scan order.
        var ordered = movable
            .Select(item => (item, loc: grid.GetItemLocation(item)))
            .OrderBy(t => t.loc?.y ?? 0)
            .ThenBy(t => t.loc?.x ?? 0)
            .Select(t => t.item)
            .ToList();

        var packItems = BuildPackItems(ordered);
        var space = new GridSpace(w, h, baseMask);
        // Prefer category grouping (smaller -> larger inside each category); fall back to plain size order
        // if no category-grouped layout can place all items.
        var result = GridPacker.PackAllBest(space, packItems, GridPacker.CategoryAscendingOrders)
            ?? GridPacker.PackAllBest(space, packItems, GridPacker.AscendingOrders);
        if (result == null)
        {
            L.Warning($"[SmartSort] Cannot pack a grid of {SafeName(container)} without touching immovable items; skipped");
            return false;
        }

        // Skip the transaction when the layout is already the same.
        var same = true;
        foreach (var p in result.Placements)
        {
            var item = ordered[p.Item];
            var loc = grid.GetItemLocation(item);
            var rotation = loc != null && loc.r == ItemRotation.Vertical;
            var realY = RealY(h, p.Y, p.H, flip);
            if (loc == null || loc.x != p.X || loc.y != realY || rotation != p.Rotated)
            {
                same = false;
                break;
            }
        }
        if (same)
        {
            return true;
        }

        var removes = new Il2CppSystem.Collections.Generic.List<ContainerRemoveResult>();
        var adds = new Il2CppSystem.Collections.Generic.List<GridAddResult>();
        var error = (string)null;

        if (!TryRemoveAll(grid, ordered, removes, ref error))
        {
            Rollback(adds, removes);
            L.Warning($"[SmartSort] Remove failed in {SafeName(container)}: {error}");
            return false;
        }

        foreach (var p in result.Placements)
        {
            var item = ordered[p.Item];
            var realY = RealY(h, p.Y, p.H, flip);
            var location = new LocationInGrid(p.X, realY, p.Rotated ? ItemRotation.Vertical : ItemRotation.Horizontal);
            var added = grid.Add(item, location, simulate: false);
            if (added.Failed)
            {
                error = DescribeError(added.Error);
                break;
            }
            adds.Add(added.Value);
        }

        // Restore the live state; the actual change is delivered by the network transaction below.
        Rollback(adds, removes);
        if (error != null)
        {
            L.Warning($"[SmartSort] Add failed in {SafeName(container)}: {error}");
            return false;
        }

        var operation = new Diz.LanguageExtensions.OperationResult(new ApplySortItemsPositionResult(container, removes, adds, controller));
        var tx = await controller.TryRunNetworkTransaction(operation).AsManaged();
        if (tx == null || tx.Failed)
        {
            L.Warning($"[SmartSort] Transaction failed in {SafeName(container)}: {tx?.Error}");
            return false;
        }
        L.Debug($"[SmartSort] Repacked {SafeName(container)}: {result.Placements.Count} items, rows {result.RowsUsed}");
        return true;
    }

    private static bool TryRemoveAll(Grid grid, List<Item> items, Il2CppSystem.Collections.Generic.List<ContainerRemoveResult> removes, ref string error)
    {
        foreach (var item in items)
        {
            var removed = grid.Remove(item, simulate: false);
            if (removed.Failed)
            {
                error = DescribeError(removed.Error);
                return false;
            }
            removes.Add(removed.Value);
        }
        return true;
    }

    private static void Rollback(Il2CppSystem.Collections.Generic.List<GridAddResult> adds, Il2CppSystem.Collections.Generic.List<ContainerRemoveResult> removes)
    {
        for (var i = adds.Count - 1; i >= 0; i--)
        {
            try { adds[i].RollBack(); } catch (Exception ex) { L.Error("[SmartSort] Rollback add: " + ex.Message); }
        }
        for (var i = removes.Count - 1; i >= 0; i--)
        {
            try { removes[i].RollBack(); } catch (Exception ex) { L.Error("[SmartSort] Rollback remove: " + ex.Message); }
        }
    }

    private static string DescribeError(Error error)
    {
        if (error == null) return "unknown error";
        try
        {
            if (error is InventoryError inventoryError)
            {
                return inventoryError.GetLocalizedDescription();
            }
        }
        catch
        {
            // fall through to ToString
        }
        return error.ToString();
    }

    // ---------------------------------------------------------------------
    // Putting matching items into containers
    // ---------------------------------------------------------------------

    private static async System.Threading.Tasks.Task FillContainer(CompoundItem root, CompoundItem container, InventoryController controller, SortOptions options)
    {
        var flip = options.Direction == SortDirection.BottomToTop;

        // 1. Compact what is already inside, freeing as much contiguous space as possible.
        if (options.CompactContainers)
        {
            await RepackAllGrids(container, controller, options.Direction);
        }

        // 2. Collect movable non-container items from the root that this container accepts by its filters.
        var candidates = new List<Item>();
        foreach (var grid in root.Grids)
        {
            if (grid == null) continue;
            var list = grid.ItemCollection?.ItemsList;
            if (list == null) continue;
            foreach (var item in list)
            {
                if (item.Id == container.Id) continue;
                if (IsContainer(item)) continue;
                if (!IsMovable(item, controller)) continue;
                if (Accepts(container, item))
                {
                    candidates.Add(item);
                }
            }
        }
        if (candidates.Count == 0)
        {
            return;
        }

        // 3. Build occupancy masks of the container (in packing orientation) and plan the best subset of candidates.
        var spaces = new List<GridSpace>();
        foreach (var grid in container.Grids)
        {
            spaces.Add(new GridSpace(grid.GridWidth, grid.GridHeight, BuildMask(grid, flip)));
        }

        candidates = candidates
            .Select(item => (item, loc: item.Parent is GridItemAddress gridAddress ? gridAddress.LocationInGrid : null))
            .OrderBy(t => t.loc?.y ?? 0)
            .ThenBy(t => t.loc?.x ?? 0)
            .Select(t => t.item)
            .ToList();

        var packItems = BuildPackItems(candidates);
        var plan = GridPacker.PackSomeAcrossBoardsBest(spaces, packItems, GridPacker.CategoryAscendingOrders);
        if (plan == null || plan.PlacedCount == 0)
        {
            plan = GridPacker.PackSomeAcrossBoardsBest(spaces, packItems, GridPacker.AscendingOrders);
        }
        if (plan == null || plan.PlacedCount == 0)
        {
            return;
        }

        L.Debug($"[SmartSort] {SafeName(container)}: planning to absorb {plan.PlacedCount}/{candidates.Count} items");
        var moved = 0;

        // 4. Move items into the free cells we planned. Each move is an independent valid transaction:
        //    the destination cell is empty in the container, the source is the root grid.
        for (var gi = 0; gi < spaces.Count; gi++)
        {
            var grid = container.Grids[gi];
            foreach (var p in plan.PerBoard[gi])
            {
                var item = candidates[p.Item];
                var realY = RealY(grid.GridHeight, p.Y, p.H, flip);
                var address = grid.CreateItemAddress(new LocationInGrid(p.X, realY, p.Rotated ? ItemRotation.Vertical : ItemRotation.Horizontal));
                var move = ItemManipulator.Move(item, address, controller, simulate: true);
                if (move.Failed)
                {
                    L.Warning($"[SmartSort] Plan/Move mismatch for {SafeName(item)} into {SafeName(container)}: {DescribeError(move.Error)}");
                    continue;
                }
                var tx = await controller.TryRunNetworkTransaction(move).AsManaged();
                if (tx == null || tx.Failed)
                {
                    L.Warning($"[SmartSort] Move failed for {SafeName(item)} into {SafeName(container)}: {tx?.Error}");
                    continue;
                }
                moved++;
            }
        }

        L.Debug($"[SmartSort] {SafeName(container)}: moved {moved} items inside");
    }
}
