using System;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace IntelOrca.Biohazard.Mt.Arc
{
    /// <summary>
    /// zlib (RFC 1950) streams on top of <see cref="DeflateStream"/>, which only reads and writes raw
    /// deflate data on netstandard2.0.
    /// </summary>
    internal static class Zlib
    {
        public static byte[] Compress(ReadOnlySpan<byte> data, CompressionLevel level)
        {
            var ms = new MemoryStream(data.Length / 2 + 64);
            // CMF = deflate with a 32 KiB window, FLG = default compression level, no dictionary
            ms.WriteByte(0x78);
            ms.WriteByte(0x9C);
            using (var deflate = new DeflateStream(ms, level, leaveOpen: true))
            {
                if (data.Length != 0)
                {
                    var buffer = data.ToArray();
                    deflate.Write(buffer, 0, buffer.Length);
                }
            }
            if (ms.Length == 2)
            {
                // Some DeflateStream implementations write nothing for empty input,
                // emit a final empty fixed Huffman block so the stream stays valid.
                ms.WriteByte(0x03);
                ms.WriteByte(0x00);
            }
            var adler = Adler32(data);
            ms.WriteByte((byte)(adler >> 24));
            ms.WriteByte((byte)(adler >> 16));
            ms.WriteByte((byte)(adler >> 8));
            ms.WriteByte((byte)adler);
            return ms.ToArray();
        }

        public static byte[] Decompress(ReadOnlyMemory<byte> compressed, int decompressedSize)
        {
            var span = compressed.Span;
            if (span.Length < 6)
                throw new InvalidDataException("zlib stream is too short.");

            var cmf = span[0];
            var flg = span[1];
            if ((cmf & 0x0F) != 8 || (cmf >> 4) > 7 || ((cmf << 8) | flg) % 31 != 0)
                throw new InvalidDataException("Invalid zlib header.");
            if ((flg & 0x20) != 0)
                throw new InvalidDataException("zlib preset dictionaries are not supported.");

            Stream input;
            if (MemoryMarshal.TryGetArray(compressed, out var segment))
                input = new MemoryStream(segment.Array!, segment.Offset + 2, segment.Count - 6, writable: false);
            else
                input = new MemoryStream(span.Slice(2, span.Length - 6).ToArray(), writable: false);

            var result = new byte[decompressedSize];
            using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
            {
                var total = 0;
                while (total < result.Length)
                {
                    var read = deflate.Read(result, total, result.Length - total);
                    if (read == 0)
                        throw new InvalidDataException($"zlib stream ended after {total} bytes, expected {decompressedSize}.");
                    total += read;
                }
                if (deflate.Read(new byte[1], 0, 1) != 0)
                    throw new InvalidDataException($"zlib stream is longer than the expected {decompressedSize} bytes.");
            }

            var expectedAdler = (uint)((span[span.Length - 4] << 24) | (span[span.Length - 3] << 16) | (span[span.Length - 2] << 8) | span[span.Length - 1]);
            if (Adler32(result) != expectedAdler)
                throw new InvalidDataException("zlib checksum mismatch.");

            return result;
        }

        public static uint Adler32(ReadOnlySpan<byte> data)
        {
            // Largest n such that 255n(n+1)/2 + (n+1)(65520) fits in 32 bits
            const int nmax = 5552;
            const uint mod = 65521;
            uint a = 1, b = 0;
            while (data.Length > 0)
            {
                var n = Math.Min(nmax, data.Length);
                for (var i = 0; i < n; i++)
                {
                    a += data[i];
                    b += a;
                }
                a %= mod;
                b %= mod;
                data = data.Slice(n);
            }
            return (b << 16) | a;
        }
    }
}
