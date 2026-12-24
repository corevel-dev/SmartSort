using System.Diagnostics;
using SmartSort.Packing;

var rng = new Random(12345);
(int w, int h)[] sizes =
{
    (1, 1), (1, 1), (1, 1), (1, 2), (2, 1), (2, 2), (1, 3), (3, 1), (2, 3), (3, 2),
    (4, 1), (1, 4), (4, 2), (2, 4), (3, 3), (5, 2), (2, 5), (4, 3), (3, 4), (6, 2), (2, 6), (5, 3), (3, 5),
};

foreach (var (name, orders) in new[]
{
    ("dense", GridPacker.DenseOrders),
    ("ascending", GridPacker.AscendingOrders),
    ("category", GridPacker.CategoryAscendingOrders),
})
{
    var r = new Random(12345);
    int trials = 200, failed = 0, improved = 0, equal = 0, worse = 0;
    long totalMs = 0, totalRowsBefore = 0, totalRowsAfter = 0, totalSingleHolesAfter = 0, totalRegionsAfter = 0;
    for (var t = 0; t < trials; t++)
    {
        int W = r.Next(8, 13);
        int H = r.Next(30, 61);
        var occ = new bool[H, W];
        var items = new List<PackItem>();
        var targetFill = 0.35 + r.NextDouble() * 0.45;
        int attempts = 0;
        while (attempts++ < 4000 && occ.Cast<bool>().Count(b => b) < targetFill * W * H)
        {
            var (w, h) = sizes[r.Next(sizes.Length)];
            if (r.NextDouble() < 0.35) (w, h) = (h, w);
            if (w > W || h > H) continue;
            var x = r.Next(0, W - w + 1);
            var y = r.Next(0, H - h + 1);
            var fits = true;
            for (var yy = y; yy < y + h && fits; yy++)
                for (var xx = x; xx < x + w; xx++)
                    if (occ[yy, xx]) { fits = false; break; }
            if (!fits) continue;
            for (var yy = y; yy < y + h; yy++)
                for (var xx = x; xx < x + w; xx++) occ[yy, xx] = true;
            items.Add(new PackItem { Id = items.Count, W = w, H = h, Order = items.Count, Group = r.Next(4) });
        }
        if (items.Count < 4) { t--; continue; }
        int rowsBefore = 0;
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                if (occ[y, x]) { rowsBefore = y + 1; break; }

        var sw = Stopwatch.StartNew();
        var res = GridPacker.PackAllBest(new GridSpace(W, H), items, orders);
        sw.Stop();
        if (name == "ascending" && res != null && t < 2)
        {
            Console.WriteLine($"sample trial {t} {W}x{H} items={items.Count} rows {rowsBefore} -> {res.RowsUsed} singleHoles={res.SingleHoles} regions={res.EmptyRegions}");
            var ch = new char[H, W];
            for (var y = 0; y < H; y++) for (var x = 0; x < W; x++) ch[y, x] = '.';
            for (var i = 0; i < res.Placements.Count; i++)
            {
                var p = res.Placements[i];
                var c = (char)('A' + (i % 26));
                for (var y = p.Y; y < p.Y + p.H; y++) for (var x = p.X; x < p.X + p.W; x++) ch[y, x] = c;
            }
            for (var y = 0; y < res.RowsUsed + 2 && y < H; y++)
            {
                var line = "";
                for (var x = 0; x < W; x++) line += ch[y, x];
                Console.WriteLine("  " + line);
            }
        }
        totalMs += sw.ElapsedMilliseconds;
        totalRowsBefore += rowsBefore;
        if (res == null) { failed++; continue; }
        totalRowsAfter += res.RowsUsed;
        totalSingleHolesAfter += res.SingleHoles;
        totalRegionsAfter += res.EmptyRegions;
        if (res.RowsUsed < rowsBefore) improved++;
        else if (res.RowsUsed == rowsBefore) equal++;
        else worse++;
    }
    Console.WriteLine($"[{name}] trials={trials} failed={failed} improved={improved} equal={equal} worse={worse} avgMs={totalMs / (double)trials:F1}");
    Console.WriteLine($"[{name}] avg rows {totalRowsBefore / (double)trials:F2} -> {totalRowsAfter / (double)Math.Max(1, trials - failed):F2}, singleHoles={totalSingleHolesAfter / (double)Math.Max(1, trials - failed):F2}, regions={totalRegionsAfter / (double)Math.Max(1, trials - failed):F2}");
}
