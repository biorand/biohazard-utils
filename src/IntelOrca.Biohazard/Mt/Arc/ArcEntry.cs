using System.Diagnostics;

namespace IntelOrca.Biohazard.Mt.Arc
{
    /// <summary>
    /// A file table entry of an <see cref="ArcFile"/>.
    /// </summary>
    [DebuggerDisplay("{FullPath}")]
    public readonly struct ArcEntry
    {
        /// <summary>
        /// The top 3 bits of the decompressed size field. Every entry in RE0 HD has 0x40000000 set.
        /// </summary>
        public const uint FlagsMask = 0xE0000000;
        public const uint SizeMask = 0x1FFFFFFF;
        public const uint DefaultFlags = 0x40000000;
        public const int MaxDecompressedSize = (int)SizeMask;

        /// <summary>
        /// Path inside the archive, separated by backslashes and without an extension.
        /// </summary>
        public string Path { get; }
        public uint TypeHash { get; }
        public int CompressedSize { get; }
        public int DecompressedSize { get; }

        /// <summary>
        /// Flag bits stored in the top 3 bits of the decompressed size field, in place (not shifted).
        /// </summary>
        public uint Flags { get; }
        public int Offset { get; }

        public ArcEntry(string path, uint typeHash, int compressedSize, int decompressedSize, uint flags, int offset)
        {
            Path = path;
            TypeHash = typeHash;
            CompressedSize = compressedSize;
            DecompressedSize = decompressedSize;
            Flags = flags;
            Offset = offset;
        }

        public ArcResourceType? ResourceType => ArcResourceTypes.FromHash(TypeHash);
        public string Extension => ArcResourceTypes.GetExtension(TypeHash);

        /// <summary>
        /// The path with the extension of the type, e.g. <c>model\em\em02\em02.mod</c>.
        /// </summary>
        public string FullPath => $"{Path}.{Extension}";

        public override string ToString() => FullPath;
    }
}
