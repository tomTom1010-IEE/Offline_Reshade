using System.Buffers.Binary;
using System.IO.Compression;

namespace OfflineReShade.Core;

// Streams PNG scanlines as RGBA8 so image checks need O(width) memory, even for 4K and larger files.
// Supports every non-interlaced PNG color type and bit depth; 16-bit samples are reduced to 8 bits.
public sealed class PngRowReader : IDisposable
{
    public const int MaxDimension = 16384;
    public const long MaxPixels = 64L * 1024 * 1024;
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    private readonly FileStream _file;
    private readonly ZLibStream _inflater;
    private readonly int _colorType, _bitDepth, _bytesPerPixel;
    private readonly byte[]? _palette; // RGBA per entry
    private readonly int[]? _transparentKey; // gray or RGB sample values shown fully transparent
    private byte[] _previous, _current;
    private int _row;

    public int Width { get; }
    public int Height { get; }
    public bool HasAlpha { get; }

    private PngRowReader(FileStream file, int width, int height, int colorType, int bitDepth, byte[]? palette, int[]? transparentKey, bool hasAlpha, int idatLength)
    {
        _file = file; Width = width; Height = height; _colorType = colorType; _bitDepth = bitDepth;
        _palette = palette; _transparentKey = transparentKey; HasAlpha = hasAlpha;
        var channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new InvalidDataException("Unsupported PNG color type.") };
        _bytesPerPixel = Math.Max(1, channels * bitDepth / 8);
        var stride = (int)(((long)width * channels * bitDepth + 7) / 8);
        _previous = new byte[stride]; _current = new byte[stride];
        _inflater = new ZLibStream(new IdatStream(file, idatLength), CompressionMode.Decompress);
    }

    public static PngRowReader Open(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Use an absolute PNG path: " + path);
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
        try
        {
            Span<byte> header = stackalloc byte[8];
            if (file.Read(header) != 8 || !header.SequenceEqual(Signature)) throw new InvalidDataException("Not a PNG file: " + path);
            int width = 0, height = 0, bitDepth = 0, colorType = -1;
            byte[]? palette = null; int[]? key = null; var paletteAlpha = false;
            while (true)
            {
                var (length, type) = ReadChunkHeader(file);
                if (type == "IHDR")
                {
                    if (length != 13) throw new InvalidDataException("Invalid PNG header.");
                    var ihdr = ReadExactly(file, 13);
                    width = BinaryPrimitives.ReadInt32BigEndian(ihdr); height = BinaryPrimitives.ReadInt32BigEndian(ihdr.AsSpan(4));
                    bitDepth = ihdr[8]; colorType = ihdr[9];
                    if (ihdr[10] != 0 || ihdr[11] != 0) throw new InvalidDataException("Unsupported PNG compression or filter method.");
                    if (ihdr[12] != 0) throw new NotSupportedException("Interlaced PNGs are not supported; save the image without interlacing.");
                    if (width <= 0 || height <= 0 || width > MaxDimension || height > MaxDimension || (long)width * height > MaxPixels)
                        throw new InvalidDataException($"PNG size {width}×{height} is outside the supported range (up to {MaxDimension} per side and {MaxPixels} pixels).");
                    var valid = colorType switch { 0 => bitDepth is 1 or 2 or 4 or 8 or 16, 3 => bitDepth is 1 or 2 or 4 or 8, 2 or 4 or 6 => bitDepth is 8 or 16, _ => false };
                    if (!valid) throw new InvalidDataException($"Unsupported PNG format (color type {colorType}, bit depth {bitDepth}).");
                }
                else if (colorType < 0) throw new InvalidDataException("PNG header chunk is missing.");
                else if (type == "PLTE")
                {
                    if (length % 3 != 0 || length > 768) throw new InvalidDataException("Invalid PNG palette.");
                    var rgb = ReadExactly(file, length);
                    palette = new byte[length / 3 * 4];
                    for (var i = 0; i < length / 3; i++) { palette[i * 4] = rgb[i * 3]; palette[i * 4 + 1] = rgb[i * 3 + 1]; palette[i * 4 + 2] = rgb[i * 3 + 2]; palette[i * 4 + 3] = 255; }
                }
                else if (type == "tRNS")
                {
                    var data = ReadExactly(file, length);
                    if (colorType == 3 && palette != null) { for (var i = 0; i < Math.Min(length, palette.Length / 4); i++) palette[i * 4 + 3] = data[i]; paletteAlpha = true; }
                    else if (colorType == 0 && length >= 2) key = [BinaryPrimitives.ReadUInt16BigEndian(data)];
                    else if (colorType == 2 && length >= 6) key = [BinaryPrimitives.ReadUInt16BigEndian(data), BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(2)), BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(4))];
                }
                else if (type == "IDAT")
                {
                    if (colorType == 3 && palette == null) throw new InvalidDataException("Palette PNG has no palette.");
                    var hasAlpha = colorType is 4 or 6 || key != null || paletteAlpha;
                    return new PngRowReader(file, width, height, colorType, bitDepth, palette, key, hasAlpha, length);
                }
                else if (type == "IEND") throw new InvalidDataException("PNG has no image data.");
                else file.Seek(length, SeekOrigin.Current);
                if (type != "IDAT") file.Seek(4, SeekOrigin.Current); // CRC
            }
        }
        catch { file.Dispose(); throw; }
    }

    /// <summary>Reads the next row as RGBA8 (Width × 4 bytes). Returns false after the last row.</summary>
    public bool TryReadRow(Span<byte> rgba)
    {
        if (_row >= Height) return false;
        if (rgba.Length < Width * 4) throw new ArgumentException("Row buffer is too small.");
        (_previous, _current) = (_current, _previous);
        Span<byte> filter = stackalloc byte[1];
        try { _inflater.ReadExactly(filter); _inflater.ReadExactly(_current); }
        catch (EndOfStreamException) { throw new InvalidDataException("PNG image data ends early."); }
        Unfilter(filter[0], _current, _previous, _bytesPerPixel);
        Expand(_current, rgba);
        _row++;
        return true;
    }

    private static void Unfilter(byte filter, Span<byte> row, ReadOnlySpan<byte> prior, int bpp)
    {
        switch (filter)
        {
            case 0: return;
            case 1: for (var i = bpp; i < row.Length; i++) row[i] += row[i - bpp]; return;
            case 2: for (var i = 0; i < row.Length; i++) row[i] += prior[i]; return;
            case 3:
                for (var i = 0; i < row.Length; i++) row[i] += (byte)(((i >= bpp ? row[i - bpp] : 0) + prior[i]) >> 1);
                return;
            case 4:
                for (var i = 0; i < row.Length; i++) row[i] += Paeth(i >= bpp ? row[i - bpp] : (byte)0, prior[i], i >= bpp ? prior[i - bpp] : (byte)0);
                return;
            default: throw new InvalidDataException("Invalid PNG row filter.");
        }
    }

    internal static byte Paeth(byte a, byte b, byte c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private void Expand(ReadOnlySpan<byte> row, Span<byte> rgba)
    {
        for (var x = 0; x < Width; x++)
        {
            var o = x * 4;
            switch (_colorType)
            {
                case 0:
                {
                    var raw = Sample(row, x, 0, 1);
                    var v = To8(raw);
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = v;
                    rgba[o + 3] = _transparentKey != null && raw == _transparentKey[0] ? (byte)0 : (byte)255;
                    break;
                }
                case 2:
                {
                    int r = Sample(row, x, 0, 3), g = Sample(row, x, 1, 3), b = Sample(row, x, 2, 3);
                    rgba[o] = To8(r); rgba[o + 1] = To8(g); rgba[o + 2] = To8(b);
                    rgba[o + 3] = _transparentKey is [var kr, var kg, var kb] && r == kr && g == kg && b == kb ? (byte)0 : (byte)255;
                    break;
                }
                case 3:
                {
                    var index = Sample(row, x, 0, 1) * 4;
                    if (index + 3 >= _palette!.Length) throw new InvalidDataException("PNG palette index is out of range.");
                    rgba[o] = _palette[index]; rgba[o + 1] = _palette[index + 1]; rgba[o + 2] = _palette[index + 2]; rgba[o + 3] = _palette[index + 3];
                    break;
                }
                case 4:
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = To8(Sample(row, x, 0, 2)); rgba[o + 3] = To8(Sample(row, x, 1, 2));
                    break;
                default:
                    rgba[o] = To8(Sample(row, x, 0, 4)); rgba[o + 1] = To8(Sample(row, x, 1, 4)); rgba[o + 2] = To8(Sample(row, x, 2, 4)); rgba[o + 3] = To8(Sample(row, x, 3, 4));
                    break;
            }
        }
    }

    // Raw sample value at its native bit depth.
    private int Sample(ReadOnlySpan<byte> row, int x, int channel, int channels)
    {
        switch (_bitDepth)
        {
            case 8: return row[x * channels + channel];
            case 16: { var i = (x * channels + channel) * 2; return row[i] << 8 | row[i + 1]; }
            default:
            {
                var bit = x * _bitDepth;
                var shift = 8 - _bitDepth - (bit & 7);
                return row[bit >> 3] >> shift & ((1 << _bitDepth) - 1);
            }
        }
    }

    private byte To8(int sample) => _bitDepth switch
    {
        8 => (byte)sample,
        16 => (byte)((sample + 128) / 257),
        _ when _colorType == 3 => (byte)sample,
        _ => (byte)(sample * 255 / ((1 << _bitDepth) - 1))
    };

    private static (int Length, string Type) ReadChunkHeader(Stream file)
    {
        Span<byte> header = stackalloc byte[8];
        if (file.Read(header) != 8) throw new InvalidDataException("PNG ends before its image data.");
        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length < 0) throw new InvalidDataException("Invalid PNG chunk length.");
        return (length, System.Text.Encoding.ASCII.GetString(header[4..]));
    }

    private static byte[] ReadExactly(Stream file, int length)
    {
        var data = new byte[length];
        try { file.ReadExactly(data); }
        catch (EndOfStreamException) { throw new InvalidDataException("PNG chunk ends early."); }
        return data;
    }

    public void Dispose() { _inflater.Dispose(); _file.Dispose(); }

    // Concatenates consecutive IDAT chunk payloads for the decompressor.
    private sealed class IdatStream(FileStream file, int firstLength) : Stream
    {
        private int _remaining = firstLength;
        private bool _ended;

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            while (_remaining == 0)
            {
                if (_ended) return 0;
                file.Seek(4, SeekOrigin.Current); // CRC of the finished chunk
                var (length, type) = ReadChunkHeader(file);
                if (type != "IDAT") { _ended = true; return 0; }
                _remaining = length;
            }
            var read = file.Read(buffer[..Math.Min(buffer.Length, _remaining)]);
            if (read == 0) throw new InvalidDataException("PNG image data ends early.");
            _remaining -= read;
            return read;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

// Writes non-interlaced PNGs row by row. Used for difference heat maps and by tests to build inputs.
internal sealed class PngWriter : IDisposable
{
    private readonly Stream _output;
    private readonly ChunkStream _idat;
    private readonly ZLibStream _deflater;
    private readonly int _bytesPerPixel, _stride, _height;
    private byte[] _prior, _row, _filtered;
    private int _rows;

    public PngWriter(Stream output, int width, int height, int colorType, int bitDepth, byte[]? paletteRgb = null, byte[]? transparency = null, int chunkSize = 1 << 16)
    {
        _output = output; _height = height;
        var channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new ArgumentException("Unsupported PNG color type.") };
        _bytesPerPixel = Math.Max(1, channels * bitDepth / 8);
        _stride = (int)(((long)width * channels * bitDepth + 7) / 8);
        _prior = new byte[_stride]; _row = new byte[_stride]; _filtered = new byte[_stride + 1];
        output.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, width); BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), height);
        ihdr[8] = (byte)bitDepth; ihdr[9] = (byte)colorType;
        WriteChunk(output, "IHDR", ihdr);
        if (paletteRgb != null) WriteChunk(output, "PLTE", paletteRgb);
        if (transparency != null) WriteChunk(output, "tRNS", transparency);
        _idat = new ChunkStream(output, "IDAT", chunkSize);
        _deflater = new ZLibStream(_idat, CompressionLevel.Fastest, leaveOpen: true);
    }

    /// <summary>Writes one unfiltered scanline in PNG sample layout, applying the given row filter (0–4).</summary>
    public void WriteRow(ReadOnlySpan<byte> scanline, byte filter = 0)
    {
        if (scanline.Length != _stride) throw new ArgumentException("Scanline length does not match the image width.");
        if (_rows >= _height) throw new InvalidOperationException("All rows were already written.");
        scanline.CopyTo(_row);
        _filtered[0] = filter;
        for (var i = 0; i < _stride; i++)
        {
            byte left = i >= _bytesPerPixel ? _row[i - _bytesPerPixel] : (byte)0, up = _prior[i], upLeft = i >= _bytesPerPixel ? _prior[i - _bytesPerPixel] : (byte)0;
            _filtered[i + 1] = filter switch
            {
                0 => _row[i],
                1 => (byte)(_row[i] - left),
                2 => (byte)(_row[i] - up),
                3 => (byte)(_row[i] - ((left + up) >> 1)),
                4 => (byte)(_row[i] - PngRowReader.Paeth(left, up, upLeft)),
                _ => throw new ArgumentException("Invalid PNG filter.")
            };
        }
        _deflater.Write(_filtered);
        (_prior, _row) = (_row, _prior);
        _rows++;
    }

    public void Finish()
    {
        if (_rows != _height) throw new InvalidOperationException("Not every row was written.");
        _deflater.Dispose();
        _idat.Flush();
        WriteChunk(_output, "IEND", []);
        _output.Flush();
    }

    public void Dispose() { _deflater.Dispose(); }

    internal static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        var name = System.Text.Encoding.ASCII.GetBytes(type);
        output.Write(name);
        output.Write(data);
        var crc = Crc32.Append(Crc32.Append(0xFFFFFFFFu, name), data) ^ 0xFFFFFFFFu;
        Span<byte> sum = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(sum, crc);
        output.Write(sum);
    }

    private sealed class ChunkStream(Stream output, string type, int chunkSize) : Stream
    {
        private readonly byte[] _buffer = new byte[Math.Max(1, chunkSize)];
        private int _used;

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        public override void Write(ReadOnlySpan<byte> data)
        {
            while (data.Length != 0)
            {
                var take = Math.Min(data.Length, _buffer.Length - _used);
                data[..take].CopyTo(_buffer.AsSpan(_used));
                _used += take; data = data[take..];
                if (_used == _buffer.Length) Flush();
            }
        }
        public override void Flush() { if (_used == 0) return; WriteChunk(output, type, _buffer.AsSpan(0, _used)); _used = 0; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }

    private static class Crc32
    {
        private static readonly uint[] Table = Enumerable.Range(0, 256).Select(n =>
        {
            var c = (uint)n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            return c;
        }).ToArray();

        public static uint Append(uint crc, ReadOnlySpan<byte> data)
        {
            foreach (var b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc;
        }
    }
}
