using System;
using System.Diagnostics;
using System.IO.Compression;

namespace IntelOrca.Biohazard.Mt.Arc
{
    /// <summary>
    /// An entry of an <see cref="ArcFile.Builder"/>. Entries that come from an existing archive keep
    /// their original zlib stream until <see cref="Data"/> is set.
    /// </summary>
    [DebuggerDisplay("{FullPath}")]
    public sealed class ArcBuilderEntry
    {
        private string _path = "";
        private ReadOnlyMemory<byte>? _compressed;
        private ReadOnlyMemory<byte>? _data;
        private int _decompressedSize;

        /// <summary>
        /// Path inside the archive without an extension. Forward slashes are converted to backslashes.
        /// </summary>
        public string Path
        {
            get => _path;
            set => _path = (value ?? throw new ArgumentNullException(nameof(value))).Replace('/', '\\');
        }

        public uint TypeHash { get; set; }

        /// <summary>
        /// Flag bits stored in the top 3 bits of the decompressed size field, see <see cref="ArcEntry.Flags"/>.
        /// </summary>
        public uint Flags { get; set; } = ArcEntry.DefaultFlags;

        public ArcBuilderEntry(string path, uint typeHash, ReadOnlyMemory<byte> data)
        {
            Path = path;
            TypeHash = typeHash;
            Data = data;
        }

        internal ArcBuilderEntry(ArcEntry entry, ReadOnlyMemory<byte> compressed)
        {
            Path = entry.Path;
            TypeHash = entry.TypeHash;
            Flags = entry.Flags;
            _compressed = compressed;
            _decompressedSize = entry.DecompressedSize;
        }

        public string Extension => ArcResourceTypes.GetExtension(TypeHash);
        public string FullPath => $"{Path}.{Extension}";

        /// <summary>
        /// True if the entry still holds the zlib stream it was read with, which is written out as is.
        /// </summary>
        public bool HasOriginalCompressedData => _compressed != null;

        public int DecompressedSize => _decompressedSize;

        /// <summary>
        /// The decompressed contents. Setting this discards the original zlib stream, so the entry is
        /// compressed again when the archive is built.
        /// </summary>
        public ReadOnlyMemory<byte> Data
        {
            get
            {
                if (_data == null)
                    _data = Zlib.Decompress(_compressed!.Value, _decompressedSize);
                return _data.Value;
            }
            set
            {
                if (value.Length > ArcEntry.MaxDecompressedSize)
                    throw new ArgumentException($"ARC entries can not be larger than {ArcEntry.MaxDecompressedSize} bytes.", nameof(value));
                _data = value;
                _compressed = null;
                _decompressedSize = value.Length;
            }
        }

        internal ReadOnlyMemory<byte> GetCompressedData(CompressionLevel level)
        {
            return _compressed ?? Zlib.Compress(_data!.Value.Span, level);
        }

        public override string ToString() => FullPath;
    }
}
