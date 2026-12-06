using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace IntelOrca.Biohazard.Mt.Arc
{
    /// <summary>
    /// An MT Framework ARC archive (version 7), as used by Resident Evil 0 HD.
    /// </summary>
    /// <remarks>
    /// Layout (little endian):
    /// <code>
    /// 0x00  char[4] magic "ARC\0"
    /// 0x04  u16     version (7)
    /// 0x06  u16     entry count
    /// 0x08  entry[count], 80 bytes each:
    ///         char[64] path (backslashes, no extension, NUL padded)
    ///         u32      type hash
    ///         u32      compressed size
    ///         u32      decompressed size (low 29 bits) | flags (top 3 bits)
    ///         u32      absolute offset of the zlib stream
    /// ...   zero padding up to 0x8000
    /// 0x8000 zlib streams, back to back in entry order, no padding
    /// </code>
    /// </remarks>
    public sealed partial class ArcFile
    {
        public const uint Magic = 0x00435241; // "ARC\0"
        public const ushort DefaultVersion = 7;
        public const int HeaderSize = 8;
        public const int EntrySize = 80;
        public const int PathSize = 64;
        public const int MaxPathLength = PathSize - 1;

        /// <summary>
        /// The data section starts at the next multiple of this after the header and entry table.
        /// </summary>
        public const int DataAlignment = 0x8000;

        private readonly ArcEntry[] _entries;

        public ReadOnlyMemory<byte> Data { get; }
        public ushort Version { get; }

        public ArcFile(string path)
            : this(File.ReadAllBytes(path))
        {
        }

        public ArcFile(ReadOnlyMemory<byte> data)
        {
            Data = data;
            var span = data.Span;
            if (span.Length < HeaderSize)
                throw new InvalidDataException("ARC file is too short.");
            if (BinaryPrimitives.ReadUInt32LittleEndian(span) != Magic)
                throw new InvalidDataException("Invalid ARC magic.");

            Version = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(4));
            if (Version != DefaultVersion)
                throw new NotSupportedException($"ARC version {Version} is not supported.");

            var count = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(6));
            if (span.Length < HeaderSize + count * EntrySize)
                throw new InvalidDataException("ARC entry table is truncated.");

            _entries = new ArcEntry[count];
            for (var i = 0; i < count; i++)
            {
                var e = span.Slice(HeaderSize + i * EntrySize, EntrySize);
                var path = ReadPath(e.Slice(0, PathSize));
                var typeHash = BinaryPrimitives.ReadUInt32LittleEndian(e.Slice(64));
                var compressedSize = BinaryPrimitives.ReadUInt32LittleEndian(e.Slice(68));
                var sizeAndFlags = BinaryPrimitives.ReadUInt32LittleEndian(e.Slice(72));
                var offset = BinaryPrimitives.ReadUInt32LittleEndian(e.Slice(76));
                if (offset > (uint)span.Length || compressedSize > (uint)span.Length - offset)
                    throw new InvalidDataException($"ARC entry {i} ({path}) lies outside of the file.");

                _entries[i] = new ArcEntry(
                    path,
                    typeHash,
                    (int)compressedSize,
                    (int)(sizeAndFlags & ArcEntry.SizeMask),
                    sizeAndFlags & ArcEntry.FlagsMask,
                    (int)offset);
            }
        }

        private static string ReadPath(ReadOnlySpan<byte> span)
        {
            var length = span.IndexOf((byte)0);
            if (length == -1)
                length = span.Length;
            var chars = new char[length];
            for (var i = 0; i < length; i++)
                chars[i] = (char)span[i];
            return new string(chars);
        }

        public int Count => _entries.Length;
        public ArcEntry this[int index] => _entries[index];
        public IReadOnlyList<ArcEntry> Entries => _entries;

        /// <summary>
        /// Finds an entry by path (without extension) and type hash. Comparison ignores case and
        /// treats forward slashes as backslashes. Returns -1 if not found.
        /// </summary>
        public int IndexOf(string path, uint typeHash)
        {
            for (var i = 0; i < _entries.Length; i++)
            {
                if (_entries[i].TypeHash == typeHash && PathEquals(_entries[i].Path, path))
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Finds an entry by its path including extension, e.g. <c>model\em\em02\em02.mod</c>.
        /// Returns -1 if not found.
        /// </summary>
        public int IndexOf(string fullPath)
        {
            if (!TrySplitFullPath(fullPath, out var path, out var typeHash))
                return -1;
            return IndexOf(path, typeHash);
        }

        /// <summary>
        /// Gets the zlib stream of an entry as stored in the archive.
        /// </summary>
        public ReadOnlyMemory<byte> GetCompressedData(int index)
        {
            var entry = _entries[index];
            return Data.Slice(entry.Offset, entry.CompressedSize);
        }

        /// <summary>
        /// Gets the decompressed contents of an entry.
        /// </summary>
        public ReadOnlyMemory<byte> GetFileData(int index)
        {
            var entry = _entries[index];
            return Zlib.Decompress(GetCompressedData(index), entry.DecompressedSize);
        }

        public ReadOnlyMemory<byte> GetFileData(string fullPath)
        {
            var index = IndexOf(fullPath);
            if (index == -1)
                throw new ArgumentException("File not found", nameof(fullPath));
            return GetFileData(index);
        }

        public Builder ToBuilder()
        {
            var builder = new Builder();
            builder.Version = Version;
            for (var i = 0; i < _entries.Length; i++)
                builder.Entries.Add(new ArcBuilderEntry(_entries[i], GetCompressedData(i)));
            return builder;
        }

        internal static bool PathEquals(string a, string b)
        {
            if (a.Length != b.Length)
                return false;
            for (var i = 0; i < a.Length; i++)
            {
                var ca = NormalizePathChar(a[i]);
                var cb = NormalizePathChar(b[i]);
                if (ca != cb)
                    return false;
            }
            return true;
        }

        internal static string NormalizePath(string path)
        {
            var chars = new char[path.Length];
            for (var i = 0; i < chars.Length; i++)
                chars[i] = NormalizePathChar(path[i]);
            return new string(chars);
        }

        private static char NormalizePathChar(char c)
        {
            if (c == '/')
                return '\\';
            if (c >= 'A' && c <= 'Z')
                return (char)(c + ('a' - 'A'));
            return c;
        }

        internal static bool TrySplitFullPath(string fullPath, out string path, out uint typeHash)
        {
            if (fullPath == null)
                throw new ArgumentNullException(nameof(fullPath));

            var dot = fullPath.LastIndexOf('.');
            var separator = Math.Max(fullPath.LastIndexOf('\\'), fullPath.LastIndexOf('/'));
            if (dot == -1 || dot < separator)
            {
                path = fullPath;
                typeHash = 0;
                return false;
            }

            path = fullPath.Substring(0, dot);
            return ArcResourceTypes.TryGetHash(fullPath.Substring(dot + 1), out typeHash);
        }

        internal static void WritePath(Span<byte> destination, string path)
        {
            if (path.Length > MaxPathLength)
                throw new InvalidOperationException($"ARC path '{path}' is longer than {MaxPathLength} characters.");
            for (var i = 0; i < path.Length; i++)
            {
                var c = path[i];
                if (c == 0 || c > 0x7F)
                    throw new InvalidOperationException($"ARC path '{path}' contains a character that is not ASCII.");
                destination[i] = (byte)c;
            }
        }
    }
}
