using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Compression;

namespace IntelOrca.Biohazard.Mt.Arc
{
    public sealed partial class ArcFile
    {
        public sealed class Builder
        {
            public ushort Version { get; set; } = DefaultVersion;

            /// <summary>
            /// Compression level used for entries whose data has been set or replaced. Entries taken
            /// unchanged from an existing archive keep their original zlib stream.
            /// </summary>
            public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;

            /// <summary>
            /// Entries in the order they are written to the archive.
            /// </summary>
            public List<ArcBuilderEntry> Entries { get; } = new List<ArcBuilderEntry>();

            public ArcBuilderEntry Add(string path, uint typeHash, ReadOnlyMemory<byte> data)
            {
                var entry = new ArcBuilderEntry(path, typeHash, data);
                Entries.Add(entry);
                return entry;
            }

            /// <summary>
            /// Adds an entry using a path with an extension, e.g. <c>model\em\em02\em02.mod</c>.
            /// </summary>
            public ArcBuilderEntry Add(string fullPath, ReadOnlyMemory<byte> data)
            {
                if (!TrySplitFullPath(fullPath, out var path, out var typeHash))
                    throw new ArgumentException($"'{fullPath}' does not have a known resource extension.", nameof(fullPath));
                return Add(path, typeHash, data);
            }

            public int IndexOf(string path, uint typeHash)
            {
                for (var i = 0; i < Entries.Count; i++)
                {
                    if (Entries[i].TypeHash == typeHash && PathEquals(Entries[i].Path, path))
                        return i;
                }
                return -1;
            }

            public int IndexOf(string fullPath)
            {
                if (!TrySplitFullPath(fullPath, out var path, out var typeHash))
                    return -1;
                return IndexOf(path, typeHash);
            }

            public void Replace(int index, ReadOnlyMemory<byte> data)
            {
                Entries[index].Data = data;
            }

            public void Replace(string fullPath, ReadOnlyMemory<byte> data)
            {
                var index = IndexOf(fullPath);
                if (index == -1)
                    throw new ArgumentException("File not found", nameof(fullPath));
                Replace(index, data);
            }

            public ArcFile ToArcFile()
            {
                if (Entries.Count > ushort.MaxValue)
                    throw new InvalidOperationException($"An ARC file can not have more than {ushort.MaxValue} entries.");

                // Lookups are by (path, type), so a duplicate would shadow or be shadowed by the other entry
                var seen = new HashSet<(string, uint)>();
                foreach (var entry in Entries)
                {
                    if (!seen.Add((NormalizePath(entry.Path), entry.TypeHash)))
                        throw new InvalidOperationException($"'{entry.FullPath}' is in the archive more than once.");
                }

                var compressed = new ReadOnlyMemory<byte>[Entries.Count];
                var tableEnd = HeaderSize + Entries.Count * EntrySize;
                var dataStart = (tableEnd + DataAlignment - 1) / DataAlignment * DataAlignment;
                long totalSize = dataStart;
                for (var i = 0; i < Entries.Count; i++)
                {
                    compressed[i] = Entries[i].GetCompressedData(CompressionLevel);
                    totalSize += compressed[i].Length;
                }
                if (totalSize > int.MaxValue)
                    throw new InvalidOperationException("ARC file would be larger than 2 GiB.");

                var data = new byte[totalSize];
                var span = data.AsSpan();
                BinaryPrimitives.WriteUInt32LittleEndian(span, Magic);
                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(4), Version);
                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(6), (ushort)Entries.Count);

                var offset = dataStart;
                for (var i = 0; i < Entries.Count; i++)
                {
                    var entry = Entries[i];
                    if ((entry.Flags & ~ArcEntry.FlagsMask) != 0)
                        throw new InvalidOperationException($"Flags of '{entry.Path}' overlap the size bits.");

                    var e = span.Slice(HeaderSize + i * EntrySize, EntrySize);
                    WritePath(e.Slice(0, PathSize), entry.Path);
                    BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(64), entry.TypeHash);
                    BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(68), (uint)compressed[i].Length);
                    BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(72), (uint)entry.DecompressedSize | entry.Flags);
                    BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(76), (uint)offset);

                    compressed[i].Span.CopyTo(span.Slice(offset));
                    offset += compressed[i].Length;
                }
                return new ArcFile(data);
            }
        }
    }
}
