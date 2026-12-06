using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text;
using IntelOrca.Biohazard.Mt.Arc;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArcFile
    {
        private const uint TexHash = 0x241F5DEB;
        private const uint UnknownHash = 0x1234ABCD;

        // zlib streams of "hello" and "hello world hello world hello world"
        private static readonly byte[] g_zlibHello = Hex("789ccb48cdc9c90700062c0215");
        private static readonly byte[] g_zlibHelloWorld = Hex("789ccb48cdc9c95728cf2fca4951c8c0ce0600ef930d55");

        /// <summary>
        /// Builds an archive by hand, independent of <see cref="ArcFile.Builder"/>.
        /// </summary>
        private static byte[] CreateSyntheticArc()
        {
            var data = new byte[0x8000 + g_zlibHello.Length + g_zlibHelloWorld.Length];
            var span = data.AsSpan();
            Encoding.ASCII.GetBytes("ARC\0").CopyTo(data, 0);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(4), 7);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(6), 2);

            WriteEntry(span.Slice(8, 80), @"effect\dds\tx0001_BM", TexHash, g_zlibHello.Length, 5 | 0x40000000u, 0x8000);
            WriteEntry(span.Slice(88, 80), @"misc\unknown", UnknownHash, g_zlibHelloWorld.Length, 35 | 0x20000000u, 0x8000 + g_zlibHello.Length);

            g_zlibHello.CopyTo(data, 0x8000);
            g_zlibHelloWorld.CopyTo(data, 0x8000 + g_zlibHello.Length);
            return data;
        }

        private static void WriteEntry(Span<byte> span, string path, uint typeHash, int compressedSize, uint sizeAndFlags, int offset)
        {
            Encoding.ASCII.GetBytes(path).CopyTo(span);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(64), typeHash);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(68), (uint)compressedSize);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(72), sizeAndFlags);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(76), (uint)offset);
        }

        [Fact]
        public void Read_Synthetic()
        {
            var arc = new ArcFile(CreateSyntheticArc());
            Assert.Equal(7, arc.Version);
            Assert.Equal(2, arc.Count);

            var tex = arc[0];
            Assert.Equal(@"effect\dds\tx0001_BM", tex.Path);
            Assert.Equal(TexHash, tex.TypeHash);
            Assert.Equal("tex", tex.Extension);
            Assert.Equal(@"effect\dds\tx0001_BM.tex", tex.FullPath);
            Assert.Equal(g_zlibHello.Length, tex.CompressedSize);
            Assert.Equal(5, tex.DecompressedSize);
            Assert.Equal(0x40000000u, tex.Flags);
            Assert.Equal(0x8000, tex.Offset);
            Assert.Equal("hello", Encoding.ASCII.GetString(arc.GetFileData(0).ToArray()));

            var unknown = arc[1];
            Assert.Equal("1234ABCD", unknown.Extension);
            Assert.Equal(35, unknown.DecompressedSize);
            Assert.Equal(0x20000000u, unknown.Flags);
            Assert.Equal("hello world hello world hello world", Encoding.ASCII.GetString(arc.GetFileData(1).ToArray()));
        }

        [Fact]
        public void IndexOf()
        {
            var arc = new ArcFile(CreateSyntheticArc());
            Assert.Equal(0, arc.IndexOf(@"effect\dds\tx0001_BM", TexHash));
            Assert.Equal(0, arc.IndexOf("EFFECT/dds/tx0001_bm.tex"));
            Assert.Equal(1, arc.IndexOf(@"misc\unknown.1234ABCD"));
            Assert.Equal(-1, arc.IndexOf(@"effect\dds\tx0001_BM.mod"));
            Assert.Equal(-1, arc.IndexOf(@"effect\dds\tx0001_BM"));
            Assert.Equal("hello", Encoding.ASCII.GetString(arc.GetFileData(@"effect\dds\tx0001_BM.tex").ToArray()));
        }

        [Fact]
        public void ToBuilder_Unchanged_IsByteIdentical()
        {
            var original = CreateSyntheticArc();
            var rebuilt = new ArcFile(original).ToBuilder().ToArcFile();
            Assert.Equal(original, rebuilt.Data.ToArray());
        }

        [Fact]
        public void ToBuilder_Recompressed_PreservesContents()
        {
            var original = new ArcFile(CreateSyntheticArc());
            var builder = original.ToBuilder();
            foreach (var entry in builder.Entries)
            {
                Assert.True(entry.HasOriginalCompressedData);
                entry.Data = entry.Data;
                Assert.False(entry.HasOriginalCompressedData);
            }

            var rebuilt = new ArcFile(builder.ToArcFile().Data);
            AssertLayout(rebuilt);
            Assert.Equal(original.Count, rebuilt.Count);
            for (var i = 0; i < original.Count; i++)
            {
                Assert.Equal(original[i].Path, rebuilt[i].Path);
                Assert.Equal(original[i].TypeHash, rebuilt[i].TypeHash);
                Assert.Equal(original[i].Flags, rebuilt[i].Flags);
                Assert.Equal(original.GetFileData(i).ToArray(), rebuilt.GetFileData(i).ToArray());
            }
        }

        [Fact]
        public void Builder_New()
        {
            var random = new Random(1);
            var big = new byte[200_000];
            random.NextBytes(big);
            var repetitive = Enumerable.Range(0, 100_000).Select(x => (byte)(x % 7)).ToArray();

            var builder = new ArcFile.Builder();
            builder.Add("model/em/em00/em00.mod", repetitive);
            builder.Add(@"model\em\em00\em00", TexHash, big);
            builder.Add(@"misc\empty", UnknownHash, ReadOnlyMemory<byte>.Empty);
            builder.Entries[2].Flags = 0;
            var arc = builder.ToArcFile();

            AssertLayout(arc);
            Assert.Equal(3, arc.Count);
            Assert.Equal(@"model\em\em00\em00", arc[0].Path);
            Assert.Equal("mod", arc[0].Extension);
            Assert.Equal(ArcEntry.DefaultFlags, arc[0].Flags);
            Assert.True(arc[0].CompressedSize < repetitive.Length / 10);
            Assert.Equal(repetitive, arc.GetFileData(0).ToArray());
            Assert.Equal(big, arc.GetFileData(1).ToArray());
            Assert.Equal(0, arc.GetFileData(2).Length);
            Assert.Equal(0u, arc[2].Flags);

            // Raw header
            var raw = arc.Data.Span;
            Assert.Equal((byte)'A', raw[0]);
            Assert.Equal((byte)'R', raw[1]);
            Assert.Equal((byte)'C', raw[2]);
            Assert.Equal(0, raw[3]);
            Assert.Equal(7, BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(4)));
            Assert.Equal(3, BinaryPrimitives.ReadUInt16LittleEndian(raw.Slice(6)));
            Assert.Equal(100_000u | 0x40000000u, BinaryPrimitives.ReadUInt32LittleEndian(raw.Slice(8 + 72)));
            Assert.Equal(0x78, raw[arc[0].Offset]);
        }

        [Fact]
        public void Builder_Replace_KeepsOtherEntries()
        {
            var original = new ArcFile(CreateSyntheticArc());
            var builder = original.ToBuilder();
            builder.Replace(@"misc\unknown.1234ABCD", Encoding.ASCII.GetBytes("replaced"));
            Assert.True(builder.Entries[0].HasOriginalCompressedData);
            var arc = builder.ToArcFile();

            AssertLayout(arc);
            Assert.Equal(original.GetCompressedData(0).ToArray(), arc.GetCompressedData(0).ToArray());
            Assert.Equal("replaced", Encoding.ASCII.GetString(arc.GetFileData(1).ToArray()));
            Assert.Equal(0x20000000u, arc[1].Flags);
        }

        [Fact]
        public void Builder_ManyEntries_DataStartsAtNextAlignment()
        {
            var builder = new ArcFile.Builder();
            for (var i = 0; i < 410; i++)
                builder.Add($@"misc\{i}", UnknownHash, new byte[] { (byte)i });
            var arc = builder.ToArcFile();
            Assert.Equal(0x10000, arc[0].Offset);
            AssertLayout(arc);
        }

        [Fact]
        public void Builder_InvalidPath_Throws()
        {
            var builder = new ArcFile.Builder();
            builder.Add(new string('a', 64), UnknownHash, new byte[1]);
            Assert.Throws<InvalidOperationException>(() => builder.ToArcFile());

            builder.Entries[0].Path = "café";
            Assert.Throws<InvalidOperationException>(() => builder.ToArcFile());

            builder.Entries[0].Path = new string('a', 63);
            Assert.Equal(new string('a', 63), builder.ToArcFile()[0].Path);
        }

        [Fact]
        public void Builder_InvalidFlags_Throws()
        {
            var builder = new ArcFile.Builder();
            builder.Add(@"misc\a", UnknownHash, new byte[1]).Flags = 0x40000001;
            Assert.Throws<InvalidOperationException>(() => builder.ToArcFile());
        }

        [Fact]
        public void Builder_DuplicateEntry_Throws()
        {
            var builder = new ArcFile.Builder();
            builder.Add(@"misc\a", TexHash, new byte[1]);
            builder.Add(@"misc\a", UnknownHash, new byte[1]);
            builder.ToArcFile();

            builder.Add("MISC/A", TexHash, new byte[1]);
            Assert.Throws<InvalidOperationException>(() => builder.ToArcFile());
        }

        [Fact]
        public void Builder_UnknownExtension_Throws()
        {
            var builder = new ArcFile.Builder();
            Assert.Throws<ArgumentException>(() => builder.Add(@"misc\a.nope", new byte[1]));
        }

        [Fact]
        public void Read_InvalidMagic_Throws()
        {
            var data = CreateSyntheticArc();
            data[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => new ArcFile(data));
        }

        [Fact]
        public void Read_UnsupportedVersion_Throws()
        {
            var data = CreateSyntheticArc();
            data[4] = 8;
            Assert.Throws<NotSupportedException>(() => new ArcFile(data));
        }

        [Fact]
        public void Read_EntryOutOfBounds_Throws()
        {
            var data = CreateSyntheticArc();
            Array.Resize(ref data, data.Length - 1);
            Assert.Throws<InvalidDataException>(() => new ArcFile(data));
        }

        [Fact]
        public void Read_CorruptData_Throws()
        {
            var data = CreateSyntheticArc();
            data[data.Length - 1] ^= 0xFF; // Adler-32 of the last entry
            var arc = new ArcFile(data);
            Assert.Throws<InvalidDataException>(() => arc.GetFileData(1));
        }

        /// <summary>
        /// Asserts the layout the game's own archives use: the header is zero padded up to a
        /// multiple of 0x8000, then the zlib streams follow back to back in entry order.
        /// </summary>
        internal static void AssertLayout(ArcFile arc)
        {
            var span = arc.Data.Span;
            var tableEnd = 8 + arc.Count * 80;
            var expectedOffset = (tableEnd + 0x7FFF) / 0x8000 * 0x8000;
            Assert.True(span.Slice(tableEnd, expectedOffset - tableEnd).ToArray().All(b => b == 0), "Header padding is not zero");
            for (var i = 0; i < arc.Count; i++)
            {
                var path = span.Slice(8 + i * 80, 64);
                var nul = path.IndexOf((byte)0);
                Assert.True(path.Slice(nul).ToArray().All(b => b == 0), "Path padding is not zero");

                Assert.Equal(expectedOffset, arc[i].Offset);
                Assert.Equal(0x78, span[arc[i].Offset]);
                expectedOffset += arc[i].CompressedSize;
            }
            Assert.Equal(expectedOffset, span.Length);
        }

        private static byte[] Hex(string s)
        {
            var result = new byte[s.Length / 2];
            for (var i = 0; i < result.Length; i++)
                result[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return result;
        }
    }
}
