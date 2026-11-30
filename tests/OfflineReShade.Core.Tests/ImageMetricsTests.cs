using System.Security.Cryptography;
using System.Text.Json;
using OfflineReShade.Core;

internal static class ImageMetricsTests
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Fails<T>(Action action, string contains) where T : Exception
    {
        try { action(); }
        catch (T error) when (error.Message.Contains(contains, StringComparison.Ordinal)) { return; }
        throw new Exception($"Expected {typeof(T).Name} mentioning '{contains}'.");
    }

    // Writes scanlines in PNG sample layout, cycling through all five row filters, with tiny IDAT chunks.
    private static string Write(string folder, string name, int width, int height, int colorType, int bitDepth, Func<int, byte[]> row,
        byte[]? palette = null, byte[]? transparency = null)
    {
        var path = Path.Combine(folder, name);
        using (var file = File.Create(path))
        {
            using var writer = new PngWriter(file, width, height, colorType, bitDepth, palette, transparency, chunkSize: 7);
            for (var y = 0; y < height; y++) writer.WriteRow(row(y), (byte)(y % 5));
            writer.Finish();
        }
        return path;
    }

    private static List<byte[]> Read(string path)
    {
        using var reader = PngRowReader.Open(path);
        var rows = new List<byte[]>();
        var buffer = new byte[reader.Width * 4];
        while (reader.TryReadRow(buffer)) rows.Add((byte[])buffer.Clone());
        return rows;
    }

    private static byte[] Solid(int width, byte r, byte g, byte b) => Enumerable.Range(0, width).SelectMany(_ => new[] { r, g, b, (byte)255 }).ToArray();

    public static void Run(string root)
    {
        var folder = Path.Combine(root, "image-metrics"); Directory.CreateDirectory(folder);

        var rgba = Write(folder, "rgba.png", 5, 6, 6, 8, y => Enumerable.Range(0, 20).Select(i => (byte)(y * 40 + i * 11)).ToArray());
        var rows = Read(rgba);
        for (var y = 0; y < 6; y++)
            Check(rows[y].SequenceEqual(Enumerable.Range(0, 20).Select(i => (byte)(y * 40 + i * 11))), $"RGBA8 row {y} did not survive every filter type.");
        var rgb16 = Read(Write(folder, "rgb16.png", 2, 2, 2, 16, _ => [0xFF, 0xFF, 0x01, 0x01, 0x80, 0x80, 0x00, 0x00, 0x00, 0x00, 0x10, 0x00]));
        Check(rgb16[1].SequenceEqual(new byte[] { 255, 1, 128, 255, 0, 0, 16, 255 }), "16-bit RGB samples were not reduced to 8 bits.");
        Check(Read(Write(folder, "gray1.png", 10, 1, 0, 1, _ => [0b10101010, 0b10000000]))[0].Where((_, i) => i % 4 == 0).SequenceEqual(new byte[] { 255, 0, 255, 0, 255, 0, 255, 0, 255, 0 }), "1-bit gray");
        Check(Read(Write(folder, "gray2.png", 4, 1, 0, 2, _ => [0b11100100]))[0].Where((_, i) => i % 4 == 0).SequenceEqual(new byte[] { 255, 170, 85, 0 }), "2-bit gray");
        Check(Read(Write(folder, "gray4.png", 3, 1, 0, 4, _ => [0xF5, 0x00]))[0].Where((_, i) => i % 4 == 0).SequenceEqual(new byte[] { 255, 85, 0 }), "4-bit gray");
        var keyed = Read(Write(folder, "gray-key.png", 2, 1, 0, 8, _ => [7, 8], transparency: [0, 7]))[0];
        Check(keyed[3] == 0 && keyed[7] == 255 && keyed[0] == 7, "Gray tRNS key did not make the matching sample transparent.");
        var palette = Read(Write(folder, "palette.png", 4, 1, 3, 2, _ => [0b00011011], palette: [255, 0, 0, 0, 255, 0, 0, 0, 255, 9, 9, 9], transparency: [255, 128]))[0];
        Check(palette.SequenceEqual(new byte[] { 255, 0, 0, 255, 0, 255, 0, 128, 0, 0, 255, 255, 9, 9, 9, 255 }), "Palette colors or tRNS alpha were wrong.");
        Check(Read(Write(folder, "gray-alpha.png", 1, 1, 4, 8, _ => [50, 60]))[0].SequenceEqual(new byte[] { 50, 50, 50, 60 }), "Gray with alpha");
        Check(Read(Write(folder, "rgb-key.png", 2, 1, 2, 8, _ => [1, 2, 3, 1, 2, 4], transparency: [0, 1, 0, 2, 0, 3]))[0].SequenceEqual(new byte[] { 1, 2, 3, 0, 1, 2, 4, 255 }), "RGB tRNS key");

        var interlaced = Path.Combine(folder, "interlaced.png");
        var bytes = File.ReadAllBytes(rgba); bytes[28] = 1; File.WriteAllBytes(interlaced, bytes);
        Fails<NotSupportedException>(() => Read(interlaced), "Interlaced");
        var truncated = Path.Combine(folder, "truncated.png");
        File.WriteAllBytes(truncated, File.ReadAllBytes(rgba)[..^40]);
        Fails<InvalidDataException>(() => Read(truncated), "ends");
        var text = Path.Combine(folder, "not.png"); File.WriteAllText(text, "not an image");
        Fails<InvalidDataException>(() => Read(text), "Not a PNG");
        Fails<ArgumentException>(() => Read("relative.png"), "absolute");
        Console.WriteLine("PASS: PNG rows decode for every color type and bit depth, all row filters and split image data; interlaced, truncated and foreign files are refused");

        var a = Write(folder, "a.png", 10, 10, 6, 8, _ => Solid(10, 10, 20, 30));
        var b = Write(folder, "b.png", 10, 10, 6, 8, y => { var row = Solid(10, 10, 20, 30); if (y == 4) row[3 * 4 + 2] = 94; return row; });
        var hashes = new[] { a, b }.Select(p => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))).ToArray();
        var full = ImageMetrics.Compare(a, b, null, 0, null).GetProperty("comparison");
        Check(!full.GetProperty("identical").GetBoolean() && full.GetProperty("changedPixels").GetInt64() == 1, "One changed pixel was not found.");
        var bounds = full.GetProperty("changedBounds");
        Check(bounds.GetProperty("left").GetInt32() == 3 && bounds.GetProperty("top").GetInt32() == 4 && bounds.GetProperty("width").GetInt32() == 1, "Changed bounds are wrong.");
        var blue = full.GetProperty("channels").GetProperty("blue");
        Check(blue.GetProperty("maxAbs").GetInt32() == 64 && blue.GetProperty("meanAbs").GetDouble() == 0.64 && blue.GetProperty("meanDelta").GetDouble() == 0.64, "Blue difference statistics are wrong.");
        Check(Math.Abs(full.GetProperty("psnr").GetDouble() - 36.778) < 0.01, "PSNR over RGB is wrong.");
        Check(ImageMetrics.Compare(a, b, null, 64, null).GetProperty("comparison").GetProperty("changedPixels").GetInt64() == 0, "threshold must exclude differences that do not exceed it.");
        var left = ImageMetrics.Compare(a, b, [0, 0, 0.3, 1], 0, null).GetProperty("comparison");
        Check(left.GetProperty("identical").GetBoolean() && left.GetProperty("pixels").GetInt64() == 30, "A region must exclude pixels outside it.");
        var same = ImageMetrics.Compare(a, a, null, 0, null).GetProperty("comparison");
        Check(same.GetProperty("identical").GetBoolean() && same.GetProperty("psnr").ValueKind == JsonValueKind.Null && same.GetProperty("changedBounds").ValueKind == JsonValueKind.Null, "Identical images");
        var small = Write(folder, "small.png", 4, 4, 6, 8, _ => Solid(4, 0, 0, 0));
        Fails<ArgumentException>(() => ImageMetrics.Compare(a, small, null, 0, null), "differ in size");
        Fails<ArgumentException>(() => ImageMetrics.Compare(a, b, null, 256, null), "threshold");

        var heat = Path.Combine(folder, "heat.png");
        ImageMetrics.Compare(a, b, null, 0, heat);
        var heatRows = Read(heat);
        Check(heatRows.Count == 10 && heatRows[4][3 * 4] == 255 && heatRows[4][3 * 4 + 2] == 255 && heatRows[0][0] == 0, "The heat map must be white at a 64 difference and black where equal.");
        Fails<IOException>(() => ImageMetrics.Compare(a, b, null, 0, heat), "already exists");
        Fails<ArgumentException>(() => ImageMetrics.Compare(a, b, null, 0, a), "must not be one of");
        Fails<ArgumentException>(() => ImageMetrics.Compare(a, b, null, 0, "heat2.png"), "absolute");
        Fails<DirectoryNotFoundException>(() => ImageMetrics.Compare(a, b, null, 0, Path.Combine(folder, "missing", "heat.png")), "does not exist");
        Check(!Directory.EnumerateFiles(folder, ".heatmap-*").Any(), "Heat map temporary files leaked.");
        Check(new[] { a, b }.Select(p => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))).SequenceEqual(hashes), "Comparison modified an input.");
        Console.WriteLine("PASS: compare_images counts, bounds, per-channel and PSNR figures, threshold, regions and size checks; heat maps never replace files");

        var ramp = Write(folder, "ramp.png", 100, 1, 0, 8, _ => Enumerable.Range(0, 100).Select(v => (byte)v).ToArray());
        var whole = ImageMetrics.Stats(ramp, null).GetProperty("regions")[0].GetProperty("stats");
        var red = whole.GetProperty("red");
        Check(red.GetProperty("mean").GetDouble() == 49.5 && red.GetProperty("min").GetInt32() == 0 && red.GetProperty("max").GetInt32() == 99, "Mean, min or max is wrong.");
        Check(red.GetProperty("p1").GetInt32() == 0 && red.GetProperty("p50").GetInt32() == 49 && red.GetProperty("p99").GetInt32() == 98, "Nearest-rank percentiles are wrong.");
        Check(whole.GetProperty("luma").GetProperty("mean").GetDouble() == 49.5 && whole.GetProperty("alpha").GetProperty("min").GetInt32() == 255, "Luma or alpha statistics are wrong.");
        var halves = ImageMetrics.Stats(ramp, [[0, 0, 0.5, 1], [0.5, 0, 1, 1]]).GetProperty("regions");
        Check(halves[0].GetProperty("stats").GetProperty("red").GetProperty("mean").GetDouble() == 24.5 && halves[1].GetProperty("stats").GetProperty("red").GetProperty("mean").GetDouble() == 74.5, "Region statistics are wrong.");
        Fails<ArgumentException>(() => ImageMetrics.Stats(ramp, Enumerable.Repeat<IReadOnlyList<double>>([0, 0, 1, 1], 17).ToArray()), "at most");
        Fails<ArgumentException>(() => ImageMetrics.Stats(ramp, [[0.5, 0, 0.5, 1]]), "x0 < x1");
        var rect = ImageMetrics.ToPixels([0, 0, 0.5, 1], 3, 2);
        Check(rect.Left == 0 && rect.Width == 2 && rect.Height == 2, "Normalized regions must round outward to whole pixels.");
        Console.WriteLine("PASS: image_stats means, extremes, nearest-rank percentiles, luma and regions; region and count limits");
    }
}
