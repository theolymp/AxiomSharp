using System.Buffers.Binary;
using System.IO.Compression;

namespace AxiomSharp.Visualization;

/// <summary>A colour with 8-bit red, green, blue and alpha channels.</summary>
public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>Parses <c>#rrggbb</c> (as written into SVG).</summary>
    public static Rgba FromHex(string hex)
    {
        var s = hex.TrimStart('#');
        if (s.Length != 6)
        {
            throw new FormatException($"Expected #rrggbb, got '{hex}'.");
        }

        var v = Convert.ToInt32(s, 16);
        return new Rgba((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}

/// <summary>
/// An RGBA raster image in managed memory with line and rectangle drawing and a PNG encoder (zlib from
/// <see cref="ZLibStream"/>), so it needs no native library. Lines can be anti-aliased (<see cref="DrawLineSmooth"/>) and
/// text is drawn with a 5 x 7 bitmap font (<see cref="DrawText"/>).
/// </summary>
public sealed class RasterImage
{
    private readonly byte[] _pixels;

    /// <summary>Creates a <paramref name="width"/> x <paramref name="height"/> image filled with <paramref name="background"/>.</summary>
    public RasterImage(int width, int height, Rgba? background = null)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "The size must be positive.");
        }

        Width = width;
        Height = height;
        _pixels = new byte[width * height * 4];
        Fill(background ?? new Rgba(255, 255, 255));
    }

    /// <summary>Width in pixels.</summary>
    public int Width { get; }

    /// <summary>Height in pixels.</summary>
    public int Height { get; }

    /// <summary>The colour of pixel $(x, y)$ (origin top left).</summary>
    public Rgba this[int x, int y]
    {
        get { var o = (y * Width + x) * 4; return new Rgba(_pixels[o], _pixels[o + 1], _pixels[o + 2], _pixels[o + 3]); }
        set
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height)
            {
                return;
            }

            var o = (y * Width + x) * 4;
            _pixels[o] = value.R; _pixels[o + 1] = value.G; _pixels[o + 2] = value.B; _pixels[o + 3] = value.A;
        }
    }

    /// <summary>Fills the whole image.</summary>
    public void Fill(Rgba c)
    {
        for (int i = 0; i < _pixels.Length; i += 4) { _pixels[i] = c.R; _pixels[i + 1] = c.G; _pixels[i + 2] = c.B; _pixels[i + 3] = c.A; }
    }

    /// <summary>Fills the pixels $x_0 \le x &lt; x_1$, $y_0 \le y &lt; y_1$ (clipped to the image).</summary>
    public void FillRect(int x0, int y0, int x1, int y1, Rgba c)
    {
        for (int y = Math.Max(0, y0); y < Math.Min(Height, y1); y++)
        {
            for (int x = Math.Max(0, x0); x < Math.Min(Width, x1); x++)
            {
                this[x, y] = c;
            }
        }
    }

    /// <summary>
    /// Draws a straight line with the digital differential analyser: $\max(|\Delta x|, |\Delta y|)$ equal steps, each
    /// pixel widened to a square of side <paramref name="thickness"/>. A <paramref name="dash"/> length $d &gt; 0$ draws
    /// $d$ pixels and skips $d$ pixels alternately.
    /// </summary>
    public void DrawLine(double x0, double y0, double x1, double y1, Rgba c, int thickness = 1, int dash = 0)
    {
        if (!double.IsFinite(x0) || !double.IsFinite(y0) || !double.IsFinite(x1) || !double.IsFinite(y1))
        {
            return;
        }

        var steps = (int)Math.Ceiling(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
        if (steps > 100_000)
        {
            return;          // far outside: callers clip first
        }

        int r0 = (thickness - 1) / 2, r1 = thickness / 2;
        for (int k = 0; k <= steps; k++)
        {
            if (dash > 0 && (k / dash) % 2 == 1)
            {
                continue;
            }

            var t = steps == 0 ? 0 : (double)k / steps;
            int px = (int)Math.Round(x0 + t * (x1 - x0)), py = (int)Math.Round(y0 + t * (y1 - y0));
            for (int dy = -r0; dy <= r1; dy++)
            {
                for (int dx = -r0; dx <= r1; dx++)
                {
                    this[px + dx, py + dy] = c;
                }
            }
        }
    }

    /// <summary>
    /// Mixes colour <paramref name="c"/> into pixel $(x, y)$ with weight $a = \text{coverage}\cdot A_c/255$:
    /// $\text{new} = (1 - a)\,\text{old} + a\,c$ per channel (pixels outside the image are ignored).
    /// </summary>
    public void Blend(int x, int y, Rgba c, double coverage)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height || !(coverage > 0))
        {
            return;
        }

        double a = Math.Min(1, coverage) * c.A / 255.0;
        var o = (y * Width + x) * 4;
        _pixels[o] = (byte)Math.Round(_pixels[o] + a * (c.R - _pixels[o]));
        _pixels[o + 1] = (byte)Math.Round(_pixels[o + 1] + a * (c.G - _pixels[o + 1]));
        _pixels[o + 2] = (byte)Math.Round(_pixels[o + 2] + a * (c.B - _pixels[o + 2]));
        _pixels[o + 3] = (byte)Math.Round(_pixels[o + 3] + a * (255 - _pixels[o + 3]));
    }

    /// <summary>
    /// Draws an anti-aliased line of width <paramref name="width"/>: every pixel whose centre has distance $d$ from the
    /// segment receives the coverage $\operatorname{clamp}(w/2 + 1/2 - d,\ 0,\ 1)$ (a box filter of one pixel across the
    /// edge), mixed in with <see cref="Blend"/>. A <paramref name="dash"/> length $d &gt; 0$ leaves out every second
    /// stretch of $d$ pixels along the line.
    /// </summary>
    /// <remarks>
    /// Only the pixels within $w/2 + 1$ of the segment are visited: for each column (or row, for steep lines) the band
    /// around the line is scanned, so the cost is proportional to length times width.
    /// </remarks>
    public void DrawLineSmooth(double x0, double y0, double x1, double y1, Rgba c, double width = 1, int dash = 0)
    {
        if (!double.IsFinite(x0) || !double.IsFinite(y0) || !double.IsFinite(x1) || !double.IsFinite(y1))
        {
            return;
        }

        double dx = x1 - x0, dy = y1 - y0;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length > 100_000)
        {
            return;
        }

        double half = Math.Max(width, 0.5) / 2, reach = half + 1;
        bool steep = Math.Abs(dy) > Math.Abs(dx);
        // iterate over the major axis u, scan the minor axis v in a band around the line
        double u0 = steep ? y0 : x0, u1 = steep ? y1 : x1, v0 = steep ? x0 : y0, v1 = steep ? x1 : y1;
        if (u1 < u0) { (u0, u1) = (u1, u0); (v0, v1) = (v1, v0); }
        double slope = u1 == u0 ? 0 : (v1 - v0) / (u1 - u0);
        double band = reach * Math.Sqrt(1 + slope * slope);
        for (int u = (int)Math.Floor(u0 - reach); u <= (int)Math.Ceiling(u1 + reach); u++)
        {
            double uc = Math.Clamp(u, u0, u1);
            double vc = v0 + slope * (uc - u0);
            for (int v = (int)Math.Floor(vc - band); v <= (int)Math.Ceiling(vc + band); v++)
            {
                double px = steep ? v : u, py = steep ? u : v;
                // distance from the pixel centre to the segment, and the position t along it
                double t = length == 0 ? 0 : Math.Clamp(((px - x0) * dx + (py - y0) * dy) / (length * length), 0, 1);
                double ex = px - (x0 + t * dx), ey = py - (y0 + t * dy);
                double d = Math.Sqrt(ex * ex + ey * ey);
                double coverage = half + 0.5 - d;
                if (coverage <= 0)
                {
                    continue;
                }

                if (dash > 0 && ((int)(t * length / dash)) % 2 == 1)
                {
                    continue;
                }

                Blend((int)px, (int)py, c, coverage);
            }
        }
    }

    /// <summary>
    /// Draws <paramref name="text"/> with the 5 x 7 <see cref="BitmapFont"/>, each font pixel enlarged to a
    /// <paramref name="scale"/> x <paramref name="scale"/> square. $(x, y)$ is the top-left corner of the first glyph;
    /// <paramref name="vertical"/> draws the text rotated by 90° counter-clockwise (reading upwards, as for a $y$-axis
    /// label), with $(x, y)$ the bottom-left corner of the first glyph.
    /// </summary>
    public void DrawText(string text, int x, int y, Rgba c, int scale = 1, bool vertical = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (scale < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), "The scale must be at least 1.");
        }

        for (int k = 0; k < text.Length; k++)
        {
            for (int col = 0; col < BitmapFont.GlyphWidth; col++)
            {
                for (int row = 0; row < BitmapFont.GlyphHeight; row++)
                {
                    if (!BitmapFont.IsSet(text[k], col, row))
                    {
                        continue;
                    }

                    int along = (k * BitmapFont.Advance + col) * scale;
                    for (int sy = 0; sy < scale; sy++)
                    {
                        for (int sx = 0; sx < scale; sx++)
                        {
                            if (vertical)
                            {
                                this[x + row * scale + sy, y - along - sx] = c;
                            }
                            else
                            {
                                this[x + along + sx, y + row * scale + sy] = c;
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>Encodes the image as PNG (colour type 6, 8 bit per channel, filter type 0, one zlib stream).</summary>
    public byte[] ToPng()
    {
        using var output = new MemoryStream();
        output.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Height);
        header[8] = 8;   // bit depth
        header[9] = 6;   // RGBA
        WriteChunk(output, "IHDR", header);

        using (var raw = new MemoryStream())
        {
            using (var z = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
            {
                for (int y = 0; y < Height; y++)
                {
                    z.WriteByte(0);  // filter: none
                    z.Write(_pixels, y * Width * 4, Width * 4);
                }
            }
            WriteChunk(output, "IDAT", raw.ToArray());
        }
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    /// <summary>Writes <see cref="ToPng"/> to a file.</summary>
    public void SavePng(string path) => File.WriteAllBytes(path, ToPng());

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> b4 = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(b4, data.Length);
        s.Write(b4);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(b4, Crc32(typeBytes, data));
        s.Write(b4);
    }

    /// <summary>CRC-32 (polynomial <c>0xEDB88320</c>, reflected) over the concatenation of the two spans, as PNG chunks require.</summary>
    public static uint Crc32(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second = default)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var b in first)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        foreach (var b in second)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFF;
    }

    private static readonly uint[] CrcTable = BuildTable();

    private static uint[] BuildTable()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (int k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            }

            t[n] = c;
        }
        return t;
    }
}
