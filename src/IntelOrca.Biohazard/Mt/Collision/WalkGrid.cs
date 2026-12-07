using System;
using System.Collections.Generic;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.Collision
{
    /// <summary>
    /// Deterministic 2D walkability grid built per floor height level from an <see cref="RoomCollision"/>.
    /// </summary>
    public sealed class WalkGrid
    {
        public WalkGrid(
            float cellSize,
            float playerRadius,
            uint wallMask,
            float originX,
            float originZ,
            int width,
            int depth,
            IReadOnlyList<WalkGridLevel> levels)
        {
            CellSize = cellSize;
            PlayerRadius = playerRadius;
            WallMask = wallMask;
            OriginX = originX;
            OriginZ = originZ;
            Width = width;
            Depth = depth;
            Levels = levels ?? throw new ArgumentNullException(nameof(levels));
        }

        public float CellSize { get; }
        public float PlayerRadius { get; }
        public uint WallMask { get; }
        public float OriginX { get; }
        public float OriginZ { get; }
        public int Width { get; }
        public int Depth { get; }
        public IReadOnlyList<WalkGridLevel> Levels { get; }

        /// <summary>
        /// Returns the world-space center of cell (<paramref name="x"/>, <paramref name="z"/>).
        /// </summary>
        public Vector3 GetCellCenter(int x, int z, float y = 0f) =>
            new Vector3(
                OriginX + (x + 0.5f) * CellSize,
                y,
                OriginZ + (z + 0.5f) * CellSize);

        /// <summary>
        /// Maps a world XZ coordinate to cell indices, returning false if outside grid bounds.
        /// </summary>
        public bool TryWorldToCell(float worldX, float worldZ, out int cellX, out int cellZ)
        {
            cellX = (int)Math.Floor((worldX - OriginX) / CellSize);
            cellZ = (int)Math.Floor((worldZ - OriginZ) / CellSize);
            return cellX >= 0 && cellX < Width && cellZ >= 0 && cellZ < Depth;
        }
    }

    /// <summary>
    /// Walkability bitmap and sampled floor heights for one height level of a <see cref="WalkGrid"/>.
    /// </summary>
    /// <remarks>
    /// Cells are packed row-major (<c>bitIndex = z * Width + x</c>), least-significant bit first per byte
    /// (<c>byteIndex = bitIndex &gt;&gt; 3</c>, <c>mask = 1 &lt;&lt; (bitIndex &amp; 7)</c>).
    /// </remarks>
    public sealed class WalkGridLevel
    {
        private readonly byte[] _bitmap;
        private readonly float[] _heights;

        public WalkGridLevel(
            int level,
            float y,
            int width,
            int depth,
            int walkableCellCount,
            byte[] bitmap,
            float[] heights)
        {
            if (width < 0)
                throw new ArgumentOutOfRangeException(nameof(width));
            if (depth < 0)
                throw new ArgumentOutOfRangeException(nameof(depth));

            var expectedBytes = (width * depth + 7) >> 3;
            if (bitmap == null)
                throw new ArgumentNullException(nameof(bitmap));
            if (bitmap.Length != expectedBytes)
                throw new ArgumentException($"Expected {expectedBytes} bitmap bytes, got {bitmap.Length}.", nameof(bitmap));
            if (heights == null)
                throw new ArgumentNullException(nameof(heights));
            if (heights.Length != width * depth)
                throw new ArgumentException($"Expected {width * depth} height samples, got {heights.Length}.", nameof(heights));

            Level = level;
            Y = y;
            Width = width;
            Depth = depth;
            WalkableCellCount = walkableCellCount;
            _bitmap = bitmap;
            _heights = heights;
        }

        public int Level { get; }
        public float Y { get; }
        public int Width { get; }
        public int Depth { get; }
        public int WalkableCellCount { get; }
        public ReadOnlyMemory<byte> Bitmap => _bitmap;
        public string WalkableBase64 => Convert.ToBase64String(_bitmap);

        public bool IsWalkable(int x, int z)
        {
            if (x < 0 || x >= Width || z < 0 || z >= Depth)
                return false;
            return ReadBit(_bitmap, Width, x, z);
        }

        public bool TryGetHeight(int x, int z, out float y)
        {
            if (!IsWalkable(x, z))
            {
                y = 0f;
                return false;
            }

            y = _heights[z * Width + x];
            return !float.IsNaN(y);
        }

        public static byte[] DecodeBitmap(string base64)
        {
            if (base64 == null)
                throw new ArgumentNullException(nameof(base64));
            return Convert.FromBase64String(base64);
        }

        public static bool ReadBit(ReadOnlySpan<byte> bitmap, int width, int x, int z)
        {
            if (width <= 0 || x < 0 || x >= width || z < 0)
                return false;
            var bitIndex = z * width + x;
            var byteIndex = bitIndex >> 3;
            if (byteIndex >= bitmap.Length)
                return false;
            return (bitmap[byteIndex] & (1 << (bitIndex & 7))) != 0;
        }
    }
}
