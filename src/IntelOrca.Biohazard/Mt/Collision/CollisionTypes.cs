using System;
using System.Collections.Generic;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.Collision
{
    /// <summary>
    /// Axis-aligned bounding box in RE0 world coordinates.
    /// </summary>
    public readonly struct CollisionBounds
    {
        public CollisionBounds(Vector3 min, Vector3 max)
        {
            Min = min;
            Max = max;
        }

        public Vector3 Min { get; }
        public Vector3 Max { get; }
        public Vector3 Size => Max - Min;

        public override string ToString() =>
            $"[{Min.X}, {Min.Y}, {Min.Z}]..[{Max.X}, {Max.Y}, {Max.Z}]";
    }

    /// <summary>
    /// A 32-byte collision layer descriptor in an <c>.sbc</c> resource.
    /// </summary>
    /// <remarks>
    /// Layout (little endian):
    /// <code>
    /// 0x00  u32    layer bitmask (1 &lt;&lt; TypeId)
    /// 0x04  u32    layer type id (0..10 in shipped RE0 files)
    /// 0x08  u32[6] reserved/metadata fields (+0x14 observed as 0 or 0x01B03C14, +0x1C as 1 or 0)
    /// </code>
    /// </remarks>
    public readonly struct CollisionLayer
    {
        public const int Size = 32;

        public CollisionLayer(
            uint mask,
            uint typeId,
            uint reserved08 = 0,
            uint reserved0C = 0,
            uint reserved10 = 0,
            uint reserved14 = 0,
            uint reserved18 = 0,
            uint reserved1C = 0)
        {
            Mask = mask;
            TypeId = typeId;
            Reserved08 = reserved08;
            Reserved0C = reserved0C;
            Reserved10 = reserved10;
            Reserved14 = reserved14;
            Reserved18 = reserved18;
            Reserved1C = reserved1C;
        }

        public uint Mask { get; }
        public uint TypeId { get; }
        public uint Reserved08 { get; }
        public uint Reserved0C { get; }
        public uint Reserved10 { get; }
        public uint Reserved14 { get; }
        public uint Reserved18 { get; }
        public uint Reserved1C { get; }

        public override string ToString() => $"Layer(type={TypeId}, mask=0x{Mask:X})";
    }

    /// <summary>
    /// A 32-byte triangle face record in an <c>.sbc</c> resource.
    /// </summary>
    /// <remarks>
    /// Layout (little endian):
    /// <code>
    /// 0x00  f32[3] face normal (x, y, z)
    /// 0x0C  u16[3] vertex indices (v0, v1, v2)
    /// 0x12  u16    layer table index
    /// 0x14  u32    0
    /// 0x18  u8[3]  per-edge flags (observed values 0, 1, 2, 4)
    /// 0x1B  u8[5]  padding (0)
    /// </code>
    /// </remarks>
    public readonly struct CollisionFace
    {
        public const int Size = 32;

        public CollisionFace(
            Vector3 normal,
            ushort v0,
            ushort v1,
            ushort v2,
            ushort layerIndex,
            uint layerMask,
            byte edge0Flags = 0,
            byte edge1Flags = 0,
            byte edge2Flags = 0)
        {
            Normal = normal;
            V0 = v0;
            V1 = v1;
            V2 = v2;
            LayerIndex = layerIndex;
            LayerMask = layerMask;
            Edge0Flags = edge0Flags;
            Edge1Flags = edge1Flags;
            Edge2Flags = edge2Flags;
        }

        public Vector3 Normal { get; }
        public ushort V0 { get; }
        public ushort V1 { get; }
        public ushort V2 { get; }
        public ushort LayerIndex { get; }
        public uint LayerMask { get; }
        public byte Edge0Flags { get; }
        public byte Edge1Flags { get; }
        public byte Edge2Flags { get; }

        public override string ToString() =>
            $"Face(v=({V0},{V1},{V2}), n=({Normal.X:0.##},{Normal.Y:0.##},{Normal.Z:0.##}), mask=0x{LayerMask:X})";
    }

    /// <summary>
    /// A 10-byte face adjacency / quad pair record in an <c>.sbc</c> resource.
    /// </summary>
    /// <remarks>
    /// Layout (little endian):
    /// <code>
    /// 0x00  u16  face 0 index
    /// 0x02  u16  face 1 index (0xFFFF for standalone triangles)
    /// 0x04  u8   local edge vertex 0 index on face 0 (0..2, or 0xFF when standalone)
    /// 0x05  u8   local edge vertex 1 index on face 0 (0..2, or 0xFF when standalone)
    /// 0x06  u8   local opposite vertex index on face 0 (0..2, or 0xFF when standalone)
    /// 0x07  u8   local opposite vertex index on face 1 (0..2, or 0xFF when standalone)
    /// 0x08  u16  layer table index
    /// </code>
    /// </remarks>
    public readonly struct CollisionPair
    {
        public const int Size = 10;
        public const ushort NoSecondFace = 0xFFFF;

        public CollisionPair(
            ushort face0,
            ushort face1,
            byte edgeVertex0,
            byte edgeVertex1,
            byte face0OppositeVertex,
            byte face1OppositeVertex,
            ushort layerIndex)
        {
            Face0 = face0;
            Face1 = face1;
            EdgeVertex0 = edgeVertex0;
            EdgeVertex1 = edgeVertex1;
            Face0OppositeVertex = face0OppositeVertex;
            Face1OppositeVertex = face1OppositeVertex;
            LayerIndex = layerIndex;
        }

        public ushort Face0 { get; }
        public ushort Face1 { get; }
        public byte EdgeVertex0 { get; }
        public byte EdgeVertex1 { get; }
        public byte Face0OppositeVertex { get; }
        public byte Face1OppositeVertex { get; }
        public ushort LayerIndex { get; }

        public bool IsQuad => Face1 != NoSecondFace;

        public override string ToString() =>
            IsQuad
                ? $"Pair({Face0}, {Face1}, layer={LayerIndex})"
                : $"Pair({Face0}, single, layer={LayerIndex})";
    }

    /// <summary>
    /// Classification of an upward-facing walkable collision triangle.
    /// </summary>
    public enum CollisionSurfaceKind
    {
        Floor = 0,
        Stairs = 1,
        Other = 2,
    }

    /// <summary>
    /// An exported collision triangle with resolved world vertices and surface metadata.
    /// </summary>
    public readonly struct CollisionTriangle
    {
        public CollisionTriangle(
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            Vector3 normal,
            uint layerMask,
            ushort layerIndex,
            int faceIndex,
            CollisionSurfaceKind surfaceKind = CollisionSurfaceKind.Floor)
        {
            V0 = v0;
            V1 = v1;
            V2 = v2;
            Normal = normal;
            LayerMask = layerMask;
            LayerIndex = layerIndex;
            FaceIndex = faceIndex;
            SurfaceKind = surfaceKind;
        }

        public Vector3 V0 { get; }
        public Vector3 V1 { get; }
        public Vector3 V2 { get; }
        public Vector3 Normal { get; }
        public uint LayerMask { get; }
        public ushort LayerIndex { get; }
        public int FaceIndex { get; }
        public CollisionSurfaceKind SurfaceKind { get; }

        public float MinY => Math.Min(V0.Y, Math.Min(V1.Y, V2.Y));
        public float MaxY => Math.Max(V0.Y, Math.Max(V1.Y, V2.Y));
        public float AverageY => (V0.Y + V1.Y + V2.Y) / 3f;
        public bool IsSloped => MaxY - MinY > 1f;

        /// <summary>
        /// Unsigned projected area in the XZ plane.
        /// </summary>
        public float AreaXz =>
            0.5f * Math.Abs((V1.X - V0.X) * (V2.Z - V0.Z) - (V2.X - V0.X) * (V1.Z - V0.Z));
    }

    /// <summary>
    /// A height-grouped set of upward-facing floor/stair triangles.
    /// </summary>
    public sealed class CollisionFloorLevel
    {
        public CollisionFloorLevel(
            int level,
            float y,
            float minY,
            float maxY,
            IReadOnlyList<CollisionTriangle> triangles,
            bool hasStairs,
            CollisionBounds bounds)
        {
            Level = level;
            Y = y;
            MinY = minY;
            MaxY = maxY;
            Triangles = triangles ?? throw new ArgumentNullException(nameof(triangles));
            HasStairs = hasStairs;
            Bounds = bounds;
        }

        public int Level { get; }
        public float Y { get; }
        public float MinY { get; }
        public float MaxY { get; }
        public IReadOnlyList<CollisionTriangle> Triangles { get; }
        public bool HasStairs { get; }
        public CollisionBounds Bounds { get; }

        public override string ToString() =>
            $"Level {Level}: Y={Y:0.##} ({Triangles.Count} tris, stairs={HasStairs})";
    }

    /// <summary>
    /// Vertical/non-floor collision faces grouped by their raw <c>.sbc</c> layer mask.
    /// </summary>
    public sealed class CollisionWallGroup
    {
        public CollisionWallGroup(uint mask, IReadOnlyList<CollisionTriangle> triangles)
        {
            Mask = mask;
            Triangles = triangles ?? throw new ArgumentNullException(nameof(triangles));
        }

        public uint Mask { get; }
        public IReadOnlyList<CollisionTriangle> Triangles { get; }

        public override string ToString() => $"WallGroup(mask=0x{Mask:X}, {Triangles.Count} tris)";
    }

    /// <summary>
    /// A deduplicated 2D wall segment in the XZ plane with its unit horizontal normal.
    /// </summary>
    public readonly struct CollisionWallSegment
    {
        public CollisionWallSegment(
            float ax,
            float az,
            float bx,
            float bz,
            float nx,
            float nz,
            uint layerMask,
            float minY,
            float maxY)
        {
            Ax = ax;
            Az = az;
            Bx = bx;
            Bz = bz;
            Nx = nx;
            Nz = nz;
            LayerMask = layerMask;
            MinY = minY;
            MaxY = maxY;
        }

        public float Ax { get; }
        public float Az { get; }
        public float Bx { get; }
        public float Bz { get; }
        public float Nx { get; }
        public float Nz { get; }
        public uint LayerMask { get; }
        public float MinY { get; }
        public float MaxY { get; }
    }
}
