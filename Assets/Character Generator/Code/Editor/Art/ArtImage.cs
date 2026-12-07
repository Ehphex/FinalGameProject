using System;
using System.IO;
using System.IO.Compression;

namespace PixelCharacterGenerator.EditorTools.Art
{
    /// <summary>An RGBA colour (8 bits per channel).</summary>
    public readonly struct Rgba : IEquatable<Rgba>
    {
        public readonly byte R, G, B, A;

        public Rgba(int r, int g, int b, int a = 255)
        {
            R = (byte)r;
            G = (byte)g;
            B = (byte)b;
            A = (byte)a;
        }

        public static readonly Rgba Clear = new Rgba(0, 0, 0, 0);

        public bool Equals(Rgba o) => R == o.R && G == o.G && B == o.B && A == o.A;
        public override bool Equals(object obj) => obj is Rgba o && Equals(o);
        public override int GetHashCode() => (R << 24) | (G << 16) | (B << 8) | A;
        public static bool operator ==(Rgba a, Rgba b) => a.Equals(b);
        public static bool operator !=(Rgba a, Rgba b) => !a.Equals(b);
        public override string ToString() => $"({R}, {G}, {B}, {A})";
    }

    /// <summary>A plain RGBA image, top row first (like the PNG / the art), independent of Unity.</summary>
    public sealed class ArtImage
    {
        public readonly int Width, Height;
        public readonly Rgba[] Pixels;

        public ArtImage(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new Rgba[width * height];
        }

        public Rgba this[int x, int y]
        {
            get => Pixels[y * Width + x];
            set => Pixels[y * Width + x] = value;
        }

        public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public ArtImage Crop(int x0, int y0, int w, int h)
        {
            var img = new ArtImage(w, h);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (Contains(x0 + x, y0 + y))
                    img[x, y] = this[x0 + x, y0 + y];
            return img;
        }

        public static ArtImage Load(string path) => PngCodec.Decode(File.ReadAllBytes(path));

        public void Save(string path) => File.WriteAllBytes(path, PngCodec.Encode(this));
    }

    /// <summary>
    /// Minimal PNG reader / writer for 8-bit images (grey, grey+alpha, RGB, RGBA, palette; non-interlaced) - enough for
    /// art exported by Aseprite / Photoshop / PIL. Writes RGBA. Pure C#, so the art tools behave the same everywhere.
    /// </summary>
    public static class PngCodec
    {
        static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        public static ArtImage Decode(byte[] data)
        {
            for (int i = 0; i < 8; i++)
                if (data[i] != Signature[i]) throw new InvalidDataException("Not a PNG file.");

            int width = 0, height = 0, bitDepth = 0, colorType = 0, interlace = 0;
            byte[] palette = null, paletteAlpha = null;
            var idat = new MemoryStream();
            int pos = 8;
            while (pos + 8 <= data.Length)
            {
                int len = ReadInt(data, pos);
                string type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
                int body = pos + 8;
                switch (type)
                {
                    case "IHDR":
                        width = ReadInt(data, body);
                        height = ReadInt(data, body + 4);
                        bitDepth = data[body + 8];
                        colorType = data[body + 9];
                        interlace = data[body + 12];
                        break;
                    case "PLTE":
                        palette = new byte[len];
                        Array.Copy(data, body, palette, 0, len);
                        break;
                    case "tRNS":
                        paletteAlpha = new byte[len];
                        Array.Copy(data, body, paletteAlpha, 0, len);
                        break;
                    case "IDAT":
                        idat.Write(data, body, len);
                        break;
                }
                pos = body + len + 4; // + CRC
                if (type == "IEND") break;
            }
            if (bitDepth != 8) throw new InvalidDataException($"Only 8-bit PNGs are supported (this one is {bitDepth}-bit).");
            if (interlace != 0) throw new InvalidDataException("Interlaced PNGs are not supported.");

            int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new InvalidDataException("Unknown PNG colour type.") };
            byte[] raw = Inflate(idat.ToArray());
            int stride = width * channels;
            var image = new ArtImage(width, height);
            var prev = new byte[stride];
            var line = new byte[stride];
            int p = 0;
            for (int y = 0; y < height; y++)
            {
                int filter = raw[p++];
                Array.Copy(raw, p, line, 0, stride);
                p += stride;
                Unfilter(filter, line, prev, channels);
                for (int x = 0; x < width; x++)
                {
                    int o = x * channels;
                    Rgba c;
                    switch (colorType)
                    {
                        case 0: c = new Rgba(line[o], line[o], line[o]); break;
                        case 2: c = new Rgba(line[o], line[o + 1], line[o + 2]); break;
                        case 3:
                        {
                            int i = line[o];
                            int a = paletteAlpha != null && i < paletteAlpha.Length ? paletteAlpha[i] : 255;
                            c = new Rgba(palette[i * 3], palette[i * 3 + 1], palette[i * 3 + 2], a);
                            break;
                        }
                        case 4: c = new Rgba(line[o], line[o], line[o], line[o + 1]); break;
                        default: c = new Rgba(line[o], line[o + 1], line[o + 2], line[o + 3]); break;
                    }
                    image[x, y] = c;
                }
                (prev, line) = (line, prev);
            }
            return image;
        }

        static void Unfilter(int filter, byte[] line, byte[] prev, int bpp)
        {
            for (int i = 0; i < line.Length; i++)
            {
                int a = i >= bpp ? line[i - bpp] : 0;
                int b = prev[i];
                int c = i >= bpp ? prev[i - bpp] : 0;
                int v = line[i];
                switch (filter)
                {
                    case 1: v += a; break;
                    case 2: v += b; break;
                    case 3: v += (a + b) >> 1; break;
                    case 4:
                    {
                        int pa = Math.Abs(b - c), pb = Math.Abs(a - c), pc = Math.Abs(a + b - 2 * c);
                        v += pa <= pb && pa <= pc ? a : (pb <= pc ? b : c);
                        break;
                    }
                }
                line[i] = (byte)v;
            }
        }

        public static byte[] Encode(ArtImage image)
        {
            int stride = image.Width * 4;
            var raw = new byte[(stride + 1) * image.Height];
            int p = 0;
            for (int y = 0; y < image.Height; y++)
            {
                raw[p++] = 0; // no filter
                for (int x = 0; x < image.Width; x++)
                {
                    Rgba c = image[x, y];
                    raw[p++] = c.R;
                    raw[p++] = c.G;
                    raw[p++] = c.B;
                    raw[p++] = c.A;
                }
            }

            var outStream = new MemoryStream();
            outStream.Write(Signature, 0, 8);
            var ihdr = new byte[13];
            WriteInt(ihdr, 0, image.Width);
            WriteInt(ihdr, 4, image.Height);
            ihdr[8] = 8;  // bit depth
            ihdr[9] = 6;  // RGBA
            WriteChunk(outStream, "IHDR", ihdr);
            WriteChunk(outStream, "IDAT", Deflate(raw));
            WriteChunk(outStream, "IEND", Array.Empty<byte>());
            return outStream.ToArray();
        }

        // ---------------------------------------------------------------- zlib = 2-byte header + deflate + adler32
        static byte[] Inflate(byte[] zlib)
        {
            using var input = new MemoryStream(zlib, 2, zlib.Length - 2);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            deflate.CopyTo(output);
            return output.ToArray();
        }

        static byte[] Deflate(byte[] data)
        {
            var output = new MemoryStream();
            output.WriteByte(0x78);
            output.WriteByte(0x9C);
            using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, true))
                deflate.Write(data, 0, data.Length);
            uint a = 1, b = 0;
            foreach (byte v in data)
            {
                a = (a + v) % 65521;
                b = (b + a) % 65521;
            }
            uint adler = (b << 16) | a;
            output.WriteByte((byte)(adler >> 24));
            output.WriteByte((byte)(adler >> 16));
            output.WriteByte((byte)(adler >> 8));
            output.WriteByte((byte)adler);
            return output.ToArray();
        }

        static void WriteChunk(Stream s, string type, byte[] body)
        {
            var len = new byte[4];
            WriteInt(len, 0, body.Length);
            s.Write(len, 0, 4);
            byte[] typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
            s.Write(typeBytes, 0, 4);
            s.Write(body, 0, body.Length);
            uint crc = Crc(typeBytes, body);
            var crcBytes = new byte[4];
            WriteInt(crcBytes, 0, (int)crc);
            s.Write(crcBytes, 0, 4);
        }

        /// <summary>Mutable static state in one readonly holder: survives "Enter Play Mode Options" safely (editor-only caches).</summary>
        sealed class StaticState { public uint[] crcTable; }

        static readonly StaticState State = new StaticState();

        static uint Crc(byte[] type, byte[] body)
        {
            if (State.crcTable == null)
            {
                State.crcTable = new uint[256];
                for (uint n = 0; n < 256; n++)
                {
                    uint c = n;
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    State.crcTable[n] = c;
                }
            }
            uint crc = 0xFFFFFFFFu;
            foreach (byte v in type) crc = State.crcTable[(crc ^ v) & 0xFF] ^ (crc >> 8);
            foreach (byte v in body) crc = State.crcTable[(crc ^ v) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        static int ReadInt(byte[] d, int o) => (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];

        static void WriteInt(byte[] d, int o, int v)
        {
            d[o] = (byte)(v >> 24);
            d[o + 1] = (byte)(v >> 16);
            d[o + 2] = (byte)(v >> 8);
            d[o + 3] = (byte)v;
        }
    }
}
