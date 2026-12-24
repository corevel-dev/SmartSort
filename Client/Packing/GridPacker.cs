using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartSort.Packing;

public enum PackOrder
{
    AreaDesc,
    MaxSideDesc,
    PerimeterDesc,
    WidthDesc,
    HeightDesc,
    Original,
    Category,
    SizeAsc,
    MaxSideAsc,
    HeightAsc,
    WidthAsc,
    CategorySizeAsc,
    CategoryMaxSideAsc,
}

public sealed class PackItem
{
    public int Id;
    public int W;
    public int H;
    public int Group;
    public int Order;
    public bool CanRotate = true;
}

public readonly struct Placement
{
    public readonly int Item;
    public readonly int X;
    public readonly int Y;
    public readonly int W;
    public readonly int H;
    public readonly bool Rotated;

    public Placement(int item, int x, int y, int w, int h, bool rotated)
    {
        Item = item;
        X = x;
        Y = y;
        W = w;
        H = h;
        Rotated = rotated;
    }
}

public sealed class PackResult
{
    public List<Placement> Placements { get; } = new();
    public List<int> Unplaced { get; } = new();
    public int RowsUsed { get; set; }
    public int SingleHoles { get; set; }
    public int EmptyRegions { get; set; }
    public int PlacedArea { get; set; }
    public int PlacedCount => Placements.Count;
    public int AttemptIndex { get; set; }

    public bool Complete => Unplaced.Count == 0;
}

public sealed class GridSpace
{
    public int Width;
    public int Height;
    /// <summary>occupied[y, x] — cells that are already taken and must not be used.</summary>
    public bool[,] Occupied;

    public GridSpace(int width, int height, bool[,] occupied = null)
    {
        Width = width;
        Height = height;
        Occupied = occupied ?? new bool[height, width];
        if (Occupied.GetLength(0) != height || Occupied.GetLength(1) != width)
        {
            throw new ArgumentException("Occupancy mask has wrong dimensions");
        }
    }

    public GridSpace CloneEmpty()
    {
        return new GridSpace(Width, Height);
    }

    public bool[,] CloneMask()
    {
        return (bool[,])Occupied.Clone();
    }
}

/// <summary>
/// Deterministic 2D bin packer. Tries a series of orderings/placement policies and keeps the layout
/// that uses the fewest rows (which for a fixed set of items also means the fewest holes).
/// Pure managed code: no game types, so it is unit-testable with a plain console project.
/// </summary>
public static class GridPacker
{
    public static readonly PackOrder[] DenseOrders =
    {
        PackOrder.AreaDesc,
        PackOrder.MaxSideDesc,
        PackOrder.PerimeterDesc,
        PackOrder.HeightDesc,
        PackOrder.WidthDesc,
        PackOrder.Original,
    };

    public static readonly PackOrder[] CategoryOrders =
    {
        PackOrder.Category,
    };

    /// <summary>Packing heuristics that place smaller items first (top-left) and larger ones later (bottom).</summary>
    public static readonly PackOrder[] AscendingOrders =
    {
        PackOrder.SizeAsc,
        PackOrder.MaxSideAsc,
        PackOrder.HeightAsc,
        PackOrder.WidthAsc,
    };

    /// <summary>
    /// Preferred order: items are grouped by category first (keys, money, meds, food, ammo, gear,
    /// weapons, containers, other), and inside each category packed from smaller to larger.
    /// </summary>
    public static readonly PackOrder[] CategoryAscendingOrders =
    {
        PackOrder.CategorySizeAsc,
        PackOrder.CategoryMaxSideAsc,
    };

    private static readonly bool[] ContactModes = { true, false };

    public static PackResult PackAll(GridSpace space, IReadOnlyList<PackItem> items, PackOrder order, bool bestContact)
    {
        var board = new Board(space.CloneMask());
        var result = TryBoard(board, items, order, bestContact, requireAll: true);
        return result;
    }

    /// <summary>Pack as many items as possible into one board (unplaced items are skipped and reported).</summary>
    public static PackResult PackSome(GridSpace space, IReadOnlyList<PackItem> items, PackOrder order, bool bestContact)
    {
        var board = new Board(space.CloneMask());
        return TryBoard(board, items, order, bestContact, requireAll: false);
    }

    /// <summary>Full packing: returns null when some item could not be placed for this policy.</summary>
    public static PackResult PackAllBest(GridSpace space, IReadOnlyList<PackItem> items, PackOrder[] orders, int originalCount = 0)
    {
        PackResult best = null;
        var attempt = 0;
        foreach (var order in orders ?? DenseOrders)
        {
            foreach (var contact in ContactModes)
            {
                var r = PackAll(space, items, order, contact);
                if (r != null)
                {
                    r.RowsUsed = ComputeRowsUsed(space.Width, space.Occupied, r);
                    ComputeHoles(space, r);
                    if (best == null || BetterFull(r, best))
                    {
                        best = r;
                        best.AttemptIndex = attempt;
                    }
                }
                attempt++;
            }
        }
        return best;
    }

    /// <summary>Greedy partial packing with several policies; keeps the one that places the most area.</summary>
    public static PackResult PackSomeBest(GridSpace space, IReadOnlyList<PackItem> items, PackOrder[] orders)
    {
        PackResult best = null;
        var attempt = 0;
        foreach (var order in orders ?? DenseOrders)
        {
            foreach (var contact in ContactModes)
            {
                var r = PackSome(space, items, order, contact);
                r.RowsUsed = ComputeRowsUsed(space.Width, space.Occupied, r) ;
                r.AttemptIndex = attempt;
                if (best == null || BetterPartial(r, best))
                {
                    best = r;
                }
                attempt++;
            }
        }
        return best;
    }

    /// <summary>
    /// Partial packing across several boards (a container with several grids).
    /// Each item is placed into the board where it gets the best placement.
    /// </summary>
    public static MultiPackResult PackSomeAcrossBoards(IReadOnlyList<GridSpace> spaces, IReadOnlyList<PackItem> items, PackOrder order, bool bestContact)
    {
        var boards = new Board[spaces.Count];
        for (var i = 0; i < spaces.Count; i++)
        {
            boards[i] = new Board(spaces[i].CloneMask());
        }
        var ordered = OrderItems(items, order);
        var result = new MultiPackResult(spaces.Count);
        foreach (var item in ordered)
        {
            Board bestBoard = null;
            Candidate best = default;
            var bestIndex = -1;
            for (var i = 0; i < boards.Length; i++)
            {
                var c = boards[i].FindBest(item, bestContact);
                if (c == null)
                {
                    continue;
                }
                if (bestBoard == null || BetterCandidate(c.Value, best, bestContact))
                {
                    bestBoard = boards[i];
                    best = c.Value;
                    bestIndex = i;
                }
            }
            if (bestBoard == null)
            {
                result.Unplaced.Add(item.Id);
                continue;
            }
            bestBoard.Set(best.X, best.Y, best.W, best.H, true);
            var p = new Placement(item.Id, best.X, best.Y, best.W, best.H, best.Rotated);
            result.PerBoard[bestIndex].Add(p);
            result.PlacedArea += best.W * best.H;
            result.PlacedCount++;
        }
        return result;
    }

    public static MultiPackResult PackSomeAcrossBoardsBest(IReadOnlyList<GridSpace> spaces, IReadOnlyList<PackItem> items, PackOrder[] orders)
    {
        MultiPackResult best = null;
        var attempt = 0;
        foreach (var order in orders ?? DenseOrders)
        {
            foreach (var contact in ContactModes)
            {
                var r = PackSomeAcrossBoards(spaces, items, order, contact);
                r.AttemptIndex = attempt;
                if (best == null || r.PlacedArea > best.PlacedArea || (r.PlacedArea == best.PlacedArea && r.PlacedCount > best.PlacedCount))
                {
                    best = r;
                }
                attempt++;
            }
        }
        return best;
    }

    private static bool BetterCandidate(Candidate c, Candidate best, bool bestContact)
    {
        if (!bestContact)
        {
            return c.Rank < best.Rank;
        }
        if (c.Contact != best.Contact) return c.Contact > best.Contact;
        if (c.Y != best.Y) return c.Y < best.Y;
        if (c.X != best.X) return c.X < best.X;
        return c.Rank < best.Rank;
    }

    private static bool BetterFull(PackResult a, PackResult b)
    {
        if (a.RowsUsed != b.RowsUsed) return a.RowsUsed < b.RowsUsed;
        if (a.SingleHoles != b.SingleHoles) return a.SingleHoles < b.SingleHoles;
        return a.EmptyRegions < b.EmptyRegions;
    }

    private static bool BetterPartial(PackResult a, PackResult b)
    {
        if (a.PlacedArea != b.PlacedArea) return a.PlacedArea > b.PlacedArea;
        if (a.PlacedCount != b.PlacedCount) return a.PlacedCount > b.PlacedCount;
        return a.RowsUsed < b.RowsUsed;
    }

    private static PackResult TryBoard(Board board, IReadOnlyList<PackItem> items, PackOrder order, bool bestContact, bool requireAll)
    {
        var ordered = OrderItems(items, order);
        var result = new PackResult();
        foreach (var item in ordered)
        {
            var c = board.FindBest(item, bestContact);
            if (c == null)
            {
                if (requireAll)
                {
                    return null;
                }
                result.Unplaced.Add(item.Id);
                continue;
            }
            var candidate = c.Value;
            board.Set(candidate.X, candidate.Y, candidate.W, candidate.H, true);
            result.Placements.Add(new Placement(item.Id, candidate.X, candidate.Y, candidate.W, candidate.H, candidate.Rotated));
            result.PlacedArea += candidate.W * candidate.H;
        }
        result.RowsUsed = board.RowsUsed();
        ComputeHoles(board, result);
        return result;
    }

    private static void ComputeHoles(Board board, PackResult result)
    {
        // metrics are recomputed by the caller with the full (fixed + placed) mask
        result.SingleHoles = board.CountSingleHoles(result.RowsUsed);
        result.EmptyRegions = board.CountEmptyRegions(result.RowsUsed);
    }

    private static void ComputeHoles(GridSpace space, PackResult result)
    {
        var board = new Board(space.CloneMask());
        foreach (var p in result.Placements)
        {
            board.Set(p.X, p.Y, p.W, p.H, true);
        }
        result.RowsUsed = board.RowsUsed();
        result.SingleHoles = board.CountSingleHoles(result.RowsUsed);
        result.EmptyRegions = board.CountEmptyRegions(result.RowsUsed);
    }

    private static int ComputeRowsUsed(int width, bool[,] fixedMask, PackResult result)
    {
        var rows = 0;
        for (var y = 0; y < fixedMask.GetLength(0); y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (fixedMask[y, x])
                {
                    if (y + 1 > rows) rows = y + 1;
                    break;
                }
            }
        }
        foreach (var p in result.Placements)
        {
            if (p.Y + p.H > rows) rows = p.Y + p.H;
        }
        return rows;
    }

    private static List<PackItem> OrderItems(IReadOnlyList<PackItem> items, PackOrder order)
    {
        IEnumerable<PackItem> q = items;
        switch (order)
        {
            case PackOrder.AreaDesc:
                q = items.OrderByDescending(i => i.W * i.H).ThenByDescending(i => Math.Max(i.W, i.H)).ThenByDescending(i => Math.Min(i.W, i.H)).ThenBy(i => i.Order);
                break;
            case PackOrder.MaxSideDesc:
                q = items.OrderByDescending(i => Math.Max(i.W, i.H)).ThenByDescending(i => i.W * i.H).ThenByDescending(i => Math.Min(i.W, i.H)).ThenBy(i => i.Order);
                break;
            case PackOrder.PerimeterDesc:
                q = items.OrderByDescending(i => i.W + i.H).ThenByDescending(i => i.W * i.H).ThenBy(i => i.Order);
                break;
            case PackOrder.WidthDesc:
                q = items.OrderByDescending(i => i.W).ThenByDescending(i => i.H).ThenBy(i => i.Order);
                break;
            case PackOrder.HeightDesc:
                q = items.OrderByDescending(i => i.H).ThenByDescending(i => i.W).ThenBy(i => i.Order);
                break;
            case PackOrder.Original:
                q = items.OrderBy(i => i.Order);
                break;
            case PackOrder.Category:
                q = items.OrderBy(i => i.Group).ThenByDescending(i => i.W * i.H).ThenByDescending(i => Math.Max(i.W, i.H)).ThenBy(i => i.Order);
                break;
            case PackOrder.SizeAsc:
                q = items.OrderBy(i => i.W * i.H).ThenBy(i => Math.Max(i.W, i.H)).ThenBy(i => Math.Min(i.W, i.H)).ThenBy(i => i.Order);
                break;
            case PackOrder.MaxSideAsc:
                q = items.OrderBy(i => Math.Max(i.W, i.H)).ThenBy(i => i.W * i.H).ThenBy(i => Math.Min(i.W, i.H)).ThenBy(i => i.Order);
                break;
            case PackOrder.HeightAsc:
                q = items.OrderBy(i => i.H).ThenBy(i => i.W * i.H).ThenBy(i => i.W).ThenBy(i => i.Order);
                break;
            case PackOrder.WidthAsc:
                q = items.OrderBy(i => i.W).ThenBy(i => i.W * i.H).ThenBy(i => i.H).ThenBy(i => i.Order);
                break;
            case PackOrder.CategorySizeAsc:
                q = items.OrderBy(i => i.Group).ThenBy(i => i.W * i.H).ThenBy(i => Math.Max(i.W, i.H)).ThenBy(i => Math.Min(i.W, i.H)).ThenBy(i => i.Order);
                break;
            case PackOrder.CategoryMaxSideAsc:
                q = items.OrderBy(i => i.Group).ThenBy(i => Math.Max(i.W, i.H)).ThenBy(i => i.W * i.H).ThenBy(i => Math.Min(i.W, i.H)).ThenBy(i => i.Order);
                break;
        }
        return q.ToList();
    }

    private sealed class Board
    {
        public readonly int Width;
        public readonly int Height;
        public readonly bool[,] Occ; // [y, x]

        public Board(bool[,] occ)
        {
            Occ = occ;
            Height = occ.GetLength(0);
            Width = occ.GetLength(1);
        }

        public bool Fits(int x, int y, int w, int h)
        {
            if (x < 0 || y < 0 || x + w > Width || y + h > Height) return false;
            for (var yy = y; yy < y + h; yy++)
            {
                for (var xx = x; xx < x + w; xx++)
                {
                    if (Occ[yy, xx]) return false;
                }
            }
            return true;
        }

        public void Set(int x, int y, int w, int h, bool value)
        {
            for (var yy = y; yy < y + h; yy++)
            {
                for (var xx = x; xx < x + w; xx++)
                {
                    Occ[yy, xx] = value;
                }
            }
        }

        public Candidate? FindBest(PackItem item, bool bestContact)
        {
            Candidate? best = null;
            bool rotated = false;
            for (var rot = 0; rot < 2; rot++)
            {
                int w, h;
                if (rot == 0)
                {
                    w = item.W;
                    h = item.H;
                }
                else
                {
                    if (!item.CanRotate || item.W == item.H) continue;
                    w = item.H;
                    h = item.W;
                    rotated = true;
                }
                if (w > Width || h > Height) continue;

                for (var y = 0; y <= Height - h; y++)
                {
                    for (var x = 0; x <= Width - w; x++)
                    {
                        if (!Fits(x, y, w, h)) continue;
                        if (!bestContact)
                        {
                            var c = new Candidate { X = x, Y = y, W = w, H = h, Rotated = rotated, Rank = rot };
                            if (best == null || BetterCandidate(c, best.Value, false))
                            {
                                best = c;
                            }
                            continue;
                        }
                        var contact = Contact(x, y, w, h);
                        var cand = new Candidate { X = x, Y = y, W = w, H = h, Rotated = rotated, Rank = rot, Contact = contact };
                        if (best == null || BetterCandidate(cand, best.Value, true))
                        {
                            best = cand;
                        }
                    }
                }
            }
            return best;
        }

        private int Contact(int x, int y, int w, int h)
        {
            var contact = 0;
            for (var xx = x; xx < x + w; xx++)
            {
                if (y == 0 || Occ[y - 1, xx]) contact++;
                if (y + h == Height || Occ[y + h, xx]) contact++;
            }
            for (var yy = y; yy < y + h; yy++)
            {
                if (x == 0 || Occ[yy, x - 1]) contact++;
                if (x + w == Width || Occ[yy, x + w]) contact++;
            }
            return contact;
        }

        public int RowsUsed()
        {
            for (var y = Height - 1; y >= 0; y--)
            {
                for (var x = 0; x < Width; x++)
                {
                    if (Occ[y, x]) return y + 1;
                }
            }
            return 0;
        }

        public int CountSingleHoles(int rowsUsed)
        {
            var count = 0;
            for (var y = 0; y < rowsUsed; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    if (Occ[y, x]) continue;
                    var n = 0;
                    if (y == 0 || Occ[y - 1, x]) n++;
                    if (y == rowsUsed - 1 || Occ[y + 1, x]) n++;
                    if (x == 0 || Occ[y, x - 1]) n++;
                    if (x == Width - 1 || Occ[y, x + 1]) n++;
                    if (n == 4) count++;
                }
            }
            return count;
        }

        public int CountEmptyRegions(int rowsUsed)
        {
            var seen = new bool[rowsUsed, Width];
            var regions = 0;
            for (var y = 0; y < rowsUsed; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    if (Occ[y, x] || seen[y, x]) continue;
                    regions++;
                    var stack = new Stack<(int, int)>();
                    stack.Push((x, y));
                    seen[y, x] = true;
                    while (stack.Count > 0)
                    {
                        var (cx, cy) = stack.Pop();
                        if (cx > 0 && !Occ[cy, cx - 1] && !seen[cy, cx - 1]) { seen[cy, cx - 1] = true; stack.Push((cx - 1, cy)); }
                        if (cx + 1 < Width && !Occ[cy, cx + 1] && !seen[cy, cx + 1]) { seen[cy, cx + 1] = true; stack.Push((cx + 1, cy)); }
                        if (cy > 0 && !Occ[cy - 1, cx] && !seen[cy - 1, cx]) { seen[cy - 1, cx] = true; stack.Push((cx, cy - 1)); }
                        if (cy + 1 < rowsUsed && !Occ[cy + 1, cx] && !seen[cy + 1, cx]) { seen[cy + 1, cx] = true; stack.Push((cx, cy + 1)); }
                    }
                }
            }
            return regions;
        }
    }

    private struct Candidate
    {
        public int X, Y, W, H;
        public bool Rotated;
        public int Rank;
        public int Contact;
    }
}

public sealed class MultiPackResult
{
    public List<Placement>[] PerBoard { get; }
    public List<int> Unplaced { get; } = new();
    public int PlacedArea { get; set; }
    public int PlacedCount { get; set; }
    public int AttemptIndex { get; set; }

    public MultiPackResult(int boards)
    {
        PerBoard = new List<Placement>[boards];
        for (var i = 0; i < boards; i++) PerBoard[i] = new List<Placement>();
    }
}
