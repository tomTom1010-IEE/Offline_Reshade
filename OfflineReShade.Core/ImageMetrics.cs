using System.Text.Json;

namespace OfflineReShade.Core;

// Pixel checks for agents that edit FX: compare two renders, or measure regions of one, without Python.
// Both read PNGs row by row, so memory stays proportional to the image width.
public static class ImageMetrics
{
    public const int MaxRegions = 16;
    // A channel difference of this much or more shows as white in the heat map.
    public const int HeatmapFullScale = 64;
    private static readonly string[] Channels = ["red", "green", "blue", "alpha"];

    public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
    {
        public int Width => Right - Left;
        public int Height => Bottom - Top;
        public long Pixels => (long)Width * Height;
    }

    /// <summary>Maps [x0, y0, x1, y1] in 0..1 to a non-empty pixel rectangle; null or empty means the whole image.</summary>
    public static PixelRect ToPixels(IReadOnlyList<double>? region, int width, int height)
    {
        if (region == null || region.Count == 0) return new(0, 0, width, height);
        if (region.Count != 4 || region.Any(v => !double.IsFinite(v) || v < 0 || v > 1) || region[0] >= region[2] || region[1] >= region[3])
            throw new ArgumentException("A region is [x0, y0, x1, y1] in normalized 0..1 coordinates with x0 < x1 and y0 < y1.");
        var left = Math.Min(width - 1, (int)Math.Floor(region[0] * width));
        var top = Math.Min(height - 1, (int)Math.Floor(region[1] * height));
        var right = Math.Clamp((int)Math.Ceiling(region[2] * width), left + 1, width);
        var bottom = Math.Clamp((int)Math.Ceiling(region[3] * height), top + 1, height);
        return new(left, top, right, bottom);
    }

    public static JsonElement Compare(string pathA, string pathB, IReadOnlyList<double>? region, int threshold, string? heatmapPath, CancellationToken token = default)
    {
        if (threshold is < 0 or > 255) throw new ArgumentException("threshold is a channel difference from 0 to 255.");
        using var a = PngRowReader.Open(pathA);
        using var b = PngRowReader.Open(pathB);
        if (a.Width != b.Width || a.Height != b.Height)
            throw new ArgumentException($"The images differ in size ({a.Width}×{a.Height} and {b.Width}×{b.Height}); compare renders of the same input and output size.");
        var rect = ToPixels(region, a.Width, a.Height);
        string? heatmapTemp = null;
        if (heatmapPath != null) heatmapTemp = PrepareHeatmap(heatmapPath, pathA, pathB);
        try
        {
            var result = CompareRows(a, b, rect, threshold, heatmapTemp, token);
            if (heatmapTemp != null) File.Move(heatmapTemp, heatmapPath!, overwrite: false);
            return AutomationEngine.Json(new { width = a.Width, height = a.Height, region = Describe(rect, a.Width, a.Height), comparison = result, heatmap = heatmapPath });
        }
        finally { if (heatmapTemp != null && File.Exists(heatmapTemp)) File.Delete(heatmapTemp); }
    }

    private static object CompareRows(PngRowReader a, PngRowReader b, PixelRect rect, int threshold, string? heatmapTemp, CancellationToken token)
    {
        var rowA = new byte[a.Width * 4];
        var rowB = new byte[b.Width * 4];
        var sumAbs = new long[4]; var sumDelta = new long[4]; var maxAbs = new int[4];
        double squaredRgb = 0, lumaA = 0, lumaB = 0;
        long changed = 0;
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        FileStream? heatmapFile = null; PngWriter? heatmap = null; byte[]? heatRow = null;
        try
        {
            if (heatmapTemp != null)
            {
                heatmapFile = new FileStream(heatmapTemp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                heatmap = new PngWriter(heatmapFile, rect.Width, rect.Height, 2, 8);
                heatRow = new byte[rect.Width * 3];
            }
            for (var y = 0; y < rect.Bottom; y++)
            {
                if ((y & 63) == 0) token.ThrowIfCancellationRequested();
                if (!a.TryReadRow(rowA) || !b.TryReadRow(rowB)) throw new InvalidDataException("PNG image data ends early.");
                if (y < rect.Top) continue;
                for (var x = rect.Left; x < rect.Right; x++)
                {
                    var o = x * 4;
                    var largest = 0;
                    for (var c = 0; c < 4; c++)
                    {
                        var delta = rowB[o + c] - rowA[o + c];
                        var abs = Math.Abs(delta);
                        sumAbs[c] += abs; sumDelta[c] += delta;
                        if (abs > maxAbs[c]) maxAbs[c] = abs;
                        if (abs > largest) largest = abs;
                        if (c < 3) squaredRgb += (double)delta * delta;
                    }
                    lumaA += Luma(rowA, o); lumaB += Luma(rowB, o);
                    if (largest > threshold)
                    {
                        changed++;
                        minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                        minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                    }
                    if (heatRow != null) Heat(largest, heatRow.AsSpan((x - rect.Left) * 3, 3));
                }
                if (heatmap != null) heatmap.WriteRow(heatRow!);
            }
            heatmap?.Finish();
        }
        finally { heatmap?.Dispose(); heatmapFile?.Dispose(); }

        var pixels = (double)rect.Pixels;
        var mse = squaredRgb / (pixels * 3);
        var identical = maxAbs.All(m => m == 0);
        return new
        {
            pixels = rect.Pixels,
            identical,
            // Mean absolute and signed (b − a) difference per channel on the 0..255 scale.
            channels = Enumerable.Range(0, 4).ToDictionary(c => Channels[c], c => new { meanAbs = Round(sumAbs[c] / pixels), maxAbs = maxAbs[c], meanDelta = Round(sumDelta[c] / pixels) }),
            lumaMean = new { a = Round(lumaA / pixels), b = Round(lumaB / pixels) },
            // Peak signal-to-noise ratio over red, green and blue; null when the images are identical there.
            psnr = mse == 0 ? (double?)null : Round(10 * Math.Log10(255.0 * 255.0 / mse)),
            threshold,
            changedPixels = changed,
            changedShare = Round(changed / pixels, 6),
            changedBounds = changed == 0 ? null : Describe(new PixelRect(minX, minY, maxX + 1, maxY + 1), a.Width, a.Height)
        };
    }

    public static JsonElement Stats(string path, IReadOnlyList<IReadOnlyList<double>>? regions, CancellationToken token = default)
    {
        using var image = PngRowReader.Open(path);
        IReadOnlyList<double>?[] requested = regions == null || regions.Count == 0 ? [null] : regions.ToArray<IReadOnlyList<double>?>();
        if (requested.Length > MaxRegions) throw new ArgumentException($"Ask for at most {MaxRegions} regions at once.");
        var rects = requested.Select(region => ToPixels(region, image.Width, image.Height)).ToArray();
        var accumulators = rects.Select(_ => new RegionStats()).ToArray();
        var row = new byte[image.Width * 4];
        var lastRow = rects.Max(rect => rect.Bottom);
        for (var y = 0; y < lastRow; y++)
        {
            if ((y & 63) == 0) token.ThrowIfCancellationRequested();
            if (!image.TryReadRow(row)) throw new InvalidDataException("PNG image data ends early.");
            for (var r = 0; r < rects.Length; r++)
                if (y >= rects[r].Top && y < rects[r].Bottom) accumulators[r].Add(row, rects[r].Left, rects[r].Right);
        }
        return AutomationEngine.Json(new
        {
            width = image.Width,
            height = image.Height,
            regions = rects.Select((rect, i) => new { region = Describe(rect, image.Width, image.Height), stats = accumulators[i].Describe() }).ToArray()
        });
    }

    private sealed class RegionStats
    {
        private readonly long[][] _histograms = Enumerable.Range(0, 5).Select(_ => new long[256]).ToArray(); // R, G, B, A, luma
        private readonly double[] _sums = new double[5];
        private long _count;

        public void Add(ReadOnlySpan<byte> row, int left, int right)
        {
            for (var x = left; x < right; x++)
            {
                var o = x * 4;
                for (var c = 0; c < 4; c++) { _histograms[c][row[o + c]]++; _sums[c] += row[o + c]; }
                var luma = Luma(row, o);
                _histograms[4][(int)Math.Round(luma)]++; _sums[4] += luma;
                _count++;
            }
        }

        public object Describe()
        {
            object Channel(int c) => new
            {
                mean = Round(_sums[c] / _count),
                min = Array.FindIndex(_histograms[c], n => n != 0),
                max = Array.FindLastIndex(_histograms[c], n => n != 0),
                p1 = Percentile(c, 0.01), p5 = Percentile(c, 0.05), p50 = Percentile(c, 0.5), p95 = Percentile(c, 0.95), p99 = Percentile(c, 0.99)
            };
            return new { pixels = _count, red = Channel(0), green = Channel(1), blue = Channel(2), alpha = Channel(3), luma = Channel(4) };
        }

        // Nearest-rank percentile on the 0..255 scale.
        private int Percentile(int channel, double p)
        {
            var rank = Math.Max(1, (long)Math.Ceiling(p * _count));
            long seen = 0;
            for (var v = 0; v < 256; v++) { seen += _histograms[channel][v]; if (seen >= rank) return v; }
            return 255;
        }
    }

    // Rec. 709 luma of gamma-encoded 8-bit values, as image editors show it.
    private static double Luma(ReadOnlySpan<byte> rgba, int o) => 0.2126 * rgba[o] + 0.7152 * rgba[o + 1] + 0.0722 * rgba[o + 2];

    // Black where equal, then red, yellow and white as the largest channel difference grows to HeatmapFullScale.
    private static void Heat(int difference, Span<byte> rgb)
    {
        var t = Math.Min(1.0, difference / (double)HeatmapFullScale);
        rgb[0] = (byte)Math.Round(255 * Math.Min(1, t * 3));
        rgb[1] = (byte)Math.Round(255 * Math.Clamp(t * 3 - 1, 0, 1));
        rgb[2] = (byte)Math.Round(255 * Math.Clamp(t * 3 - 2, 0, 1));
    }

    private static string PrepareHeatmap(string path, string pathA, string pathB)
    {
        if (!Path.IsPathFullyQualified(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("diffPath must be an absolute path ending in .png.");
        var full = Path.GetFullPath(path);
        if (string.Equals(full, Path.GetFullPath(pathA), StringComparison.OrdinalIgnoreCase) || string.Equals(full, Path.GetFullPath(pathB), StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("diffPath must not be one of the compared images.");
        if (File.Exists(full) || Directory.Exists(full)) throw new IOException("diffPath already exists; choose a new file name. Existing files are never replaced.");
        var directory = Path.GetDirectoryName(full)!;
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException("The folder for diffPath does not exist: " + directory);
        return Path.Combine(directory, ".heatmap-" + Guid.NewGuid().ToString("N") + ".tmp");
    }

    private static object Describe(PixelRect rect, int width, int height) => new
    {
        x0 = Round(rect.Left / (double)width, 4), y0 = Round(rect.Top / (double)height, 4),
        x1 = Round(rect.Right / (double)width, 4), y1 = Round(rect.Bottom / (double)height, 4),
        left = rect.Left, top = rect.Top, width = rect.Width, height = rect.Height
    };

    private static double Round(double value, int digits = 3) => Math.Round(value, digits, MidpointRounding.AwayFromZero);
}
