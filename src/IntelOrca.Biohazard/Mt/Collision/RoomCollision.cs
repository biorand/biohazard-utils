using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Arc;

namespace IntelOrca.Biohazard.Mt.Collision
{
    /// <summary>
    /// Parses a room's binary <c>SBC\xff</c> collision mesh (<c>&lt;room&gt;a.sbc</c> actor movement
    /// or <c>&lt;room&gt;e.sbc</c> effect collision), exports height-grouped floor levels and masked
    /// wall faces, builds deterministic 2D walkability grids, and measures horizontal spawn clearance.
    /// </summary>
    public sealed class RoomCollision
    {
        public const uint Magic = 0xFF434253; // "SBC\xFF"
        public const uint BvhMagic = 0x43485642; // "BVHC"

        public const uint PrimaryWallMask = 0x1;
        public const uint StairMask = 0x2;
        public const uint EnemyWallMask = 0x4;
        public const uint SpiderWallMask = 0x20;
        public const uint SpiderUpperWallMask = 0x40;
        public const uint LedgeMask = 0x80;
        public const uint PushBoxMask = 0x100;
        public const uint SpecialEnemyWallMask = 0x200;
        public const uint WideStairMask = 0x400;

        public const uint DefaultFloorMask = PrimaryWallMask | StairMask;
        public const uint DefaultWallMask = PrimaryWallMask | EnemyWallMask;

        public const float FloorNormalThreshold = 0.7f;
        public const float DefaultLevelHeightTolerance = 25f;
        public const float DefaultCellSize = 25f;

        /// <summary>
        /// Provisional player horizontal collision radius (world units/cm) used for walk-grid erosion.
        /// Derived statically from shipped <c>.sbc</c> corridor/stair widths (narrowest navigable
        /// stairs in <c>tr08</c>/<c>tr0f</c>/<c>pl18</c> are 75 units wide; 10 door spawns sit at
        /// 30.0..34.9 units from walls) pending Step 2 (<c>biorand/re0#94</c>) in-game verification.
        /// </summary>
        public const float DefaultPlayerRadius = 30f;

        public const float MaxClearance = 150f;

        public const int HeaderSize = 0xA4;
        public const int BvhHeaderSize = 0x80;
        public const int BvhNodeSize = 0x70;
        public const int FaceStride = CollisionFace.Size;
        public const int VertexStride = 16;
        public const int LayerStride = CollisionLayer.Size;
        public const int PairStride = CollisionPair.Size;

        public const int MaxWalkGridDimension = 4096;
        public const int MaxWalkGridCells = 16 * 1024 * 1024;

        private const int GridRayCount = 16;
        private const int ClearanceRayCount = 24;

        private static readonly RayDir[] s_gridRays = CreateRays(GridRayCount);
        private static readonly RayDir[] s_clearanceRays = CreateRays(ClearanceRayCount);

        private readonly Vector3[] _vertices;
        private readonly CollisionFace[] _faces;
        private readonly CollisionLayer[] _layers;
        private readonly CollisionPair[] _pairs;

        private RoomCollision(
            uint formatVersion,
            ushort objectCount,
            uint bvhSize,
            int bvhNodeCount,
            CollisionBounds headerBounds,
            CollisionBounds bounds,
            Vector3[] vertices,
            CollisionFace[] faces,
            CollisionLayer[] layers,
            CollisionPair[] pairs)
        {
            FormatVersion = formatVersion;
            ObjectCount = objectCount;
            BvhSize = bvhSize;
            BvhNodeCount = bvhNodeCount;
            HeaderBounds = headerBounds;
            Bounds = bounds;
            _vertices = vertices;
            _faces = faces;
            _layers = layers;
            _pairs = pairs;
        }

        public uint FormatVersion { get; }
        public ushort ObjectCount { get; }
        public uint BvhSize { get; }
        public int BvhNodeCount { get; }
        public CollisionBounds HeaderBounds { get; }
        public CollisionBounds Bounds { get; }
        public IReadOnlyList<Vector3> Vertices => _vertices;
        public IReadOnlyList<CollisionFace> Faces => _faces;
        public IReadOnlyList<CollisionLayer> Layers => _layers;
        public IReadOnlyList<CollisionPair> Pairs => _pairs;

        public static string GetSceneArcRelativePath(string room) => Path.Combine("arc", "scene", $"{room}.arc");

        public static string GetCollisionEntryPath(string room) => $"scene\\scr\\{room}a.sbc";

        public static string GetEffectCollisionEntryPath(string room) => $"scene\\scr\\{room}e.sbc";

        public static RoomCollision FromSceneArc(ArcFile sceneArc, string room)
        {
            if (sceneArc == null)
                throw new ArgumentNullException(nameof(sceneArc));
            if (room == null)
                throw new ArgumentNullException(nameof(room));
            return FromSbc(sceneArc.GetFileData(GetCollisionEntryPath(room)).Span);
        }

        public static RoomCollision FromFile(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            return FromSbc(File.ReadAllBytes(path));
        }

        /// <summary>
        /// Parses a binary <c>SBC\xff</c> collision resource.
        /// </summary>
        public static RoomCollision FromSbc(ReadOnlySpan<byte> data)
        {
            if (data.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(data) != Magic)
                throw new InvalidDataException("Invalid SBC collision header.");

            var formatVersion = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x04, 4));
            var objectCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0x10, 2));
            var stageCount = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0x12, 2));
            var pairCount = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x14, 4));
            var faceCount = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x18, 4));
            var vertexCount = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x1C, 4));
            var headerMin = ReadVector3(data.Slice(0x30, 12));
            var headerMax = ReadVector3(data.Slice(0x40, 12));
            var bvhSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x50, 4));

            if (!IsFinite(headerMin) || !IsFinite(headerMax))
                throw new InvalidDataException("SBC header contains non-finite bounds.");

            if (objectCount != 1)
                throw new InvalidDataException($"Unsupported SBC object count {objectCount}.");

            var facesOffset = (long)HeaderSize + bvhSize + BvhHeaderSize;
            var verticesOffset = facesOffset + (long)faceCount * FaceStride;
            var typesOffset = verticesOffset + (long)vertexCount * VertexStride;
            var pairsOffset = typesOffset + (long)stageCount * LayerStride;
            var totalSize = pairsOffset + (long)pairCount * PairStride;
            if (totalSize != data.Length)
                throw new InvalidDataException($"SBC length mismatch: expected {totalSize} bytes, got {data.Length}.");

            var bvhNodeCount = 0;
            if (data.Length >= HeaderSize + 0x40 &&
                BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(HeaderSize, 4)) == BvhMagic)
            {
                if (bvhSize < BvhNodeSize || bvhSize % BvhNodeSize != 0)
                    throw new InvalidDataException($"Invalid SBC BVH size 0x{bvhSize:X}.");

                var expectedNodeCount = (bvhSize / BvhNodeSize) - 1u;
                var rawNodeCount = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(HeaderSize + 0x30, 4));
                if (rawNodeCount != expectedNodeCount || rawNodeCount > int.MaxValue)
                {
                    throw new InvalidDataException(
                        $"SBC BVHC node count {rawNodeCount} does not match bvhSize 0x{bvhSize:X} (expected {expectedNodeCount}).");
                }
                bvhNodeCount = (int)rawNodeCount;
            }

            var vertices = new Vector3[vertexCount];
            var boundsMin = new Vector3(float.MaxValue);
            var boundsMax = new Vector3(float.MinValue);
            for (var i = 0; i < vertices.Length; i++)
            {
                var offset = (int)verticesOffset + i * VertexStride;
                var v = ReadVector3(data.Slice(offset, 12));
                if (!IsFinite(v))
                    throw new InvalidDataException($"SBC vertex {i} contains non-finite coordinates.");
                vertices[i] = v;
                boundsMin = Vector3.Min(boundsMin, v);
                boundsMax = Vector3.Max(boundsMax, v);
            }

            var bounds = vertices.Length > 0
                ? new CollisionBounds(boundsMin, boundsMax)
                : new CollisionBounds(headerMin, headerMax);

            var layers = new CollisionLayer[stageCount];
            for (var i = 0; i < layers.Length; i++)
            {
                var offset = (int)typesOffset + i * LayerStride;
                layers[i] = new CollisionLayer(
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x00, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x04, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x08, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x0C, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x10, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x14, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x18, 4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 0x1C, 4)));
            }

            var faces = new CollisionFace[faceCount];
            for (var i = 0; i < faces.Length; i++)
            {
                var offset = (int)facesOffset + i * FaceStride;
                var normal = ReadVector3(data.Slice(offset, 12));
                if (!IsFinite(normal))
                    throw new InvalidDataException($"SBC face {i} contains non-finite normal.");
                var v0 = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 0x0C, 2));
                var v1 = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 0x0E, 2));
                var v2 = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 0x10, 2));
                var layerIndex = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 0x12, 2));
                if (v0 >= vertexCount || v1 >= vertexCount || v2 >= vertexCount)
                    throw new InvalidDataException($"SBC face {i} references out-of-range vertex index.");
                if (layerIndex >= stageCount)
                    throw new InvalidDataException($"SBC face {i} references out-of-range layer index {layerIndex}.");

                faces[i] = new CollisionFace(
                    normal,
                    v0,
                    v1,
                    v2,
                    layerIndex,
                    layers[layerIndex].Mask,
                    data[offset + 0x18],
                    data[offset + 0x19],
                    data[offset + 0x1A]);
            }

            var pairs = new CollisionPair[pairCount];
            for (var i = 0; i < pairs.Length; i++)
            {
                var offset = (int)pairsOffset + i * PairStride;
                var f0 = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
                var f1 = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 2, 2));
                var layerIndex = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset + 8, 2));
                if (f0 >= faceCount)
                    throw new InvalidDataException($"SBC pair {i} references out-of-range face index {f0}.");
                if (f1 != CollisionPair.NoSecondFace && f1 >= faceCount)
                    throw new InvalidDataException($"SBC pair {i} references out-of-range face index {f1}.");
                if (layerIndex >= stageCount)
                    throw new InvalidDataException($"SBC pair {i} references out-of-range layer index {layerIndex}.");

                pairs[i] = new CollisionPair(
                    f0,
                    f1,
                    data[offset + 4],
                    data[offset + 5],
                    data[offset + 6],
                    data[offset + 7],
                    layerIndex);
            }

            return new RoomCollision(
                formatVersion,
                objectCount,
                bvhSize,
                bvhNodeCount,
                new CollisionBounds(headerMin, headerMax),
                bounds,
                vertices,
                faces,
                layers,
                pairs);
        }

        /// <summary>
        /// Exports upward-facing floor and stair triangles (<c>Normal.Y &gt; 0.7</c>) grouped
        /// deterministically by height level (ascending).
        /// </summary>
        public IReadOnlyList<CollisionFloorLevel> GetFloorLevels(
            uint floorMask = DefaultFloorMask,
            float heightTolerance = DefaultLevelHeightTolerance)
        {
            if (!IsFinite(heightTolerance) || heightTolerance <= 0f)
                throw new ArgumentOutOfRangeException(nameof(heightTolerance));

            var flat = new List<CollisionTriangle>();
            var sloped = new List<CollisionTriangle>();

            for (var i = 0; i < _faces.Length; i++)
            {
                var face = _faces[i];
                if (face.Normal.Y <= FloorNormalThreshold || (face.LayerMask & floorMask) == 0)
                    continue;

                var kind = ClassifySurfaceKind(face.LayerMask);
                var tri = CreateTriangle(face, i, kind);
                if (kind != CollisionSurfaceKind.Stairs && tri.MaxY - tri.MinY <= heightTolerance)
                    flat.Add(tri);
                else
                    sloped.Add(tri);
            }

            if (flat.Count == 0 && sloped.Count == 0)
                return Array.Empty<CollisionFloorLevel>();

            var clusters = new List<FloorCluster>();
            if (flat.Count > 0)
            {
                flat.Sort(CompareTrianglesByAverageY);
                var current = new FloorCluster(flat[0]);
                clusters.Add(current);
                for (var i = 1; i < flat.Count; i++)
                {
                    var tri = flat[i];
                    if (tri.AverageY - current.AnchorY <= heightTolerance)
                    {
                        current.Add(tri);
                    }
                    else
                    {
                        current = new FloorCluster(tri);
                        clusters.Add(current);
                    }
                }

                for (var i = 0; i < clusters.Count; i++)
                    clusters[i].ComputeRepresentativeY();

                for (var i = 0; i < sloped.Count; i++)
                {
                    var tri = sloped[i];
                    var bestIndex = FindBestClusterForSloped(clusters, tri, heightTolerance);
                    clusters[bestIndex].Add(tri);
                }
            }
            else
            {
                sloped.Sort(CompareTrianglesByAverageY);
                var current = new FloorCluster(sloped[0]);
                clusters.Add(current);
                for (var i = 1; i < sloped.Count; i++)
                {
                    var tri = sloped[i];
                    if (tri.AverageY - current.AnchorY <= heightTolerance)
                    {
                        current.Add(tri);
                    }
                    else
                    {
                        current = new FloorCluster(tri);
                        clusters.Add(current);
                    }
                }

                for (var i = 0; i < clusters.Count; i++)
                    clusters[i].ComputeRepresentativeY();
            }

            clusters.Sort((a, b) => a.RepresentativeY.CompareTo(b.RepresentativeY));

            var levels = new CollisionFloorLevel[clusters.Count];
            for (var i = 0; i < clusters.Count; i++)
            {
                var c = clusters[i];
                c.Triangles.Sort((a, b) => a.FaceIndex.CompareTo(b.FaceIndex));
                levels[i] = c.ToFloorLevel(i);
            }
            return levels;
        }

        /// <summary>
        /// Exports non-floor, non-ceiling faces (<c>|Normal.Y| &lt;= 0.7</c>) grouped by raw
        /// <c>.sbc</c> layer mask (ascending).
        /// </summary>
        public IReadOnlyList<CollisionWallGroup> GetWallGroups(uint wallMask = uint.MaxValue)
        {
            var byMask = new SortedDictionary<uint, List<CollisionTriangle>>();
            for (var i = 0; i < _faces.Length; i++)
            {
                var face = _faces[i];
                if (Math.Abs(face.Normal.Y) > FloorNormalThreshold || (face.LayerMask & wallMask) == 0)
                    continue;

                if (!byMask.TryGetValue(face.LayerMask, out var list))
                {
                    list = new List<CollisionTriangle>();
                    byMask[face.LayerMask] = list;
                }
                list.Add(CreateTriangle(face, i, CollisionSurfaceKind.Other));
            }

            var groups = new CollisionWallGroup[byMask.Count];
            var idx = 0;
            foreach (var kv in byMask)
                groups[idx++] = new CollisionWallGroup(kv.Key, kv.Value.ToArray());
            return groups;
        }

        /// <summary>
        /// Exports downward-facing ceiling and obstacle-underside triangles (<c>Normal.Y &lt; -0.7</c>).
        /// </summary>
        public IReadOnlyList<CollisionTriangle> GetCeilings(uint mask = uint.MaxValue)
        {
            var ceilings = new List<CollisionTriangle>();
            for (var i = 0; i < _faces.Length; i++)
            {
                var face = _faces[i];
                if (face.Normal.Y >= -FloorNormalThreshold || (face.LayerMask & mask) == 0)
                    continue;
                ceilings.Add(CreateTriangle(face, i, CollisionSurfaceKind.Other));
            }
            return ceilings;
        }

        /// <summary>
        /// Extracts deduplicated 2D wall segments intersecting the player torso height band around
        /// <paramref name="y"/> (<c>[y + 10, y + 55]</c>), matching the segment set used by
        /// <see cref="BuildWalkGrid"/> (default <see cref="PrimaryWallMask"/>, <c>0x1</c>) and
        /// <see cref="MeasureClearance"/> (pass <see cref="DefaultWallMask"/>, <c>0x5</c>).
        /// </summary>
        public IReadOnlyList<CollisionWallSegment> GetWallSegments(float y, uint wallMask = PrimaryWallMask)
        {
            var segments = ExtractWallSegments(y, wallMask);
            var result = new CollisionWallSegment[segments.Count];
            for (var i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                result[i] = new CollisionWallSegment(
                    seg.Ax, seg.Az, seg.Bx, seg.Bz, seg.Nx, seg.Nz,
                    seg.LayerMask, seg.MinY, seg.MaxY);
            }
            return result;
        }

        /// <summary>
        /// Builds a deterministic 2D walkability grid per floor height level by sampling floor triangles
        /// at each cell center and eroding against <paramref name="wallMask"/> walls by <paramref name="playerRadius"/>.
        /// </summary>
        public WalkGrid BuildWalkGrid(
            float cellSize = DefaultCellSize,
            float playerRadius = DefaultPlayerRadius,
            uint wallMask = PrimaryWallMask,
            uint floorMask = DefaultFloorMask,
            float heightTolerance = DefaultLevelHeightTolerance)
        {
            if (!IsFinite(cellSize) || cellSize <= 0f)
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            if (!IsFinite(playerRadius) || playerRadius < 0f)
                throw new ArgumentOutOfRangeException(nameof(playerRadius));
            if (!IsFinite(heightTolerance) || heightTolerance <= 0f)
                throw new ArgumentOutOfRangeException(nameof(heightTolerance));

            var levels = GetFloorLevels(floorMask, heightTolerance);
            ComputeGridDimensions(levels, cellSize, out var originX, out var originZ, out var width, out var depth);

            if (levels.Count == 0 || width == 0 || depth == 0)
            {
                return new WalkGrid(
                    cellSize,
                    playerRadius,
                    wallMask,
                    originX,
                    originZ,
                    width,
                    depth,
                    Array.Empty<WalkGridLevel>());
            }

            var allWallSegments = ExtractAllWallSegments(wallMask);
            var stairCandidates = CollectStairCandidates();

            var gridLevels = new WalkGridLevel[levels.Count];
            var cellCount = width * depth;
            var bitmapByteCount = (cellCount + 7) >> 3;
            var segmentCache = new Dictionary<int, InternalWallSegment[]>();

            for (var li = 0; li < levels.Count; li++)
            {
                var level = levels[li];
                var candidates = BuildLevelCandidates(level, stairCandidates, heightTolerance);
                var baseSegments = FilterWallSegments(allWallSegments, level.Y);
                segmentCache.Clear();
                segmentCache[(int)Math.Round(level.Y / 5f)] = baseSegments;

                var bitmap = new byte[bitmapByteCount];
                var heights = new float[cellCount];
                for (var i = 0; i < heights.Length; i++)
                    heights[i] = float.NaN;

                var walkableCount = 0;
                for (var z = 0; z < depth; z++)
                {
                    var cz = originZ + (z + 0.5f) * cellSize;
                    for (var x = 0; x < width; x++)
                    {
                        var cx = originX + (x + 0.5f) * cellSize;
                        if (!TrySampleFloorHeight(cx, cz, level.Y, candidates, out var sampleY))
                            continue;

                        InternalWallSegment[] segments;
                        if (Math.Abs(sampleY - level.Y) <= 2.5f)
                        {
                            segments = baseSegments;
                        }
                        else
                        {
                            var yKey = (int)Math.Round(sampleY / 5f);
                            if (!segmentCache.TryGetValue(yKey, out segments!))
                            {
                                segments = FilterWallSegments(allWallSegments, sampleY);
                                segmentCache[yKey] = segments;
                            }
                        }

                        if (!IsCellWalkable(cx, cz, playerRadius, segments))
                            continue;

                        var cellIndex = z * width + x;
                        bitmap[cellIndex >> 3] |= (byte)(1 << (cellIndex & 7));
                        heights[cellIndex] = sampleY;
                        walkableCount++;
                    }
                }

                gridLevels[li] = new WalkGridLevel(
                    level.Level,
                    level.Y,
                    width,
                    depth,
                    walkableCount,
                    bitmap,
                    heights);
            }

            return new WalkGrid(
                cellSize,
                playerRadius,
                wallMask,
                originX,
                originZ,
                width,
                depth,
                gridLevels);
        }

        /// <summary>
        /// Returns the largest wall-free horizontal disk radius (cm, capped at <see cref="MaxClearance"/>)
        /// containing <paramref name="position"/>, or <c>0</c> if the point lies outside walkable space.
        /// </summary>
        public float MeasureClearance(Vector3 position, uint wallMask = DefaultWallMask)
        {
            var segments = ExtractWallSegments(position.Y, wallMask);
            if (segments.Count == 0)
                return MaxClearance;

            var px = position.X;
            var pz = position.Z;
            if (!IsInsideWalkable(px, pz, segments))
                return 0f;

            var bestR = Math.Min(WallDistance(px, pz, segments), MaxClearance);
            var bestX = px;
            var bestZ = pz;

            const float CoarseStep = 5f;
            var steps = (int)(MaxClearance / CoarseStep);
            for (var ix = -steps; ix <= steps; ix++)
            {
                for (var iz = -steps; iz <= steps; iz++)
                {
                    var dx = ix * CoarseStep;
                    var dz = iz * CoarseStep;
                    var distFromSpawn = Hypot(dx, dz);
                    if (distFromSpawn > MaxClearance)
                        continue;

                    var cx = px + dx;
                    var cz = pz + dz;
                    var wallDist = Math.Min(WallDistance(cx, cz, segments), MaxClearance);
                    if (wallDist > bestR && wallDist >= distFromSpawn && !CrossesWall(px, pz, cx, cz, segments))
                    {
                        bestR = wallDist;
                        bestX = cx;
                        bestZ = cz;
                    }
                }
            }

            RefineDisk(px, pz, 1f, 5, segments, ref bestR, ref bestX, ref bestZ);
            RefineDisk(px, pz, 0.5f, 2, segments, ref bestR, ref bestX, ref bestZ);
            return (float)Math.Round(bestR, 1);
        }

        private CollisionTriangle CreateTriangle(CollisionFace face, int faceIndex, CollisionSurfaceKind kind) =>
            new CollisionTriangle(
                _vertices[face.V0],
                _vertices[face.V1],
                _vertices[face.V2],
                face.Normal,
                face.LayerMask,
                face.LayerIndex,
                faceIndex,
                kind);

        private static CollisionSurfaceKind ClassifySurfaceKind(uint layerMask)
        {
            if ((layerMask & StairMask) != 0)
                return CollisionSurfaceKind.Stairs;
            if ((layerMask & PrimaryWallMask) != 0)
                return CollisionSurfaceKind.Floor;
            return CollisionSurfaceKind.Other;
        }

        private static int CompareTrianglesByAverageY(CollisionTriangle a, CollisionTriangle b)
        {
            var cmp = a.AverageY.CompareTo(b.AverageY);
            return cmp != 0 ? cmp : a.FaceIndex.CompareTo(b.FaceIndex);
        }

        private static int FindBestClusterForSloped(
            List<FloorCluster> clusters,
            CollisionTriangle tri,
            float heightTolerance)
        {
            var minRange = tri.MinY - heightTolerance;
            var maxRange = tri.MaxY + heightTolerance;
            for (var i = 0; i < clusters.Count; i++)
            {
                var y = clusters[i].RepresentativeY;
                if (y >= minRange && y <= maxRange)
                    return i;
            }

            var bestIdx = 0;
            var bestDist = Math.Abs(clusters[0].RepresentativeY - tri.AverageY);
            for (var i = 1; i < clusters.Count; i++)
            {
                var d = Math.Abs(clusters[i].RepresentativeY - tri.AverageY);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        private void ComputeGridDimensions(
            IReadOnlyList<CollisionFloorLevel> levels,
            float cellSize,
            out float originX,
            out float originZ,
            out int width,
            out int depth)
        {
            var minX = float.MaxValue;
            var maxX = float.MinValue;
            var minZ = float.MaxValue;
            var maxZ = float.MinValue;
            var any = false;

            for (var i = 0; i < levels.Count; i++)
            {
                var b = levels[i].Bounds;
                minX = Math.Min(minX, b.Min.X);
                maxX = Math.Max(maxX, b.Max.X);
                minZ = Math.Min(minZ, b.Min.Z);
                maxZ = Math.Max(maxZ, b.Max.Z);
                any = true;
            }

            if (!any)
            {
                minX = Bounds.Min.X;
                maxX = Bounds.Max.X;
                minZ = Bounds.Min.Z;
                maxZ = Bounds.Max.Z;
                any = maxX > minX && maxZ > minZ;
            }

            if (!any)
            {
                originX = 0f;
                originZ = 0f;
                width = 0;
                depth = 0;
                return;
            }

            var originXD = Math.Floor((double)minX / cellSize) * cellSize;
            var originZD = Math.Floor((double)minZ / cellSize) * cellSize;
            var spanX = Math.Ceiling(((double)maxX - originXD) / cellSize);
            var spanZ = Math.Ceiling(((double)maxZ - originZD) / cellSize);
            if (!IsFinite(originXD) || !IsFinite(originZD) ||
                !IsFinite(spanX) || !IsFinite(spanZ) ||
                originXD < -float.MaxValue || originXD > float.MaxValue ||
                originZD < -float.MaxValue || originZD > float.MaxValue ||
                spanX > MaxWalkGridDimension || spanZ > MaxWalkGridDimension)
            {
                throw new InvalidDataException(
                    $"Walk grid dimensions ({spanX}x{spanZ}) exceed maximum allowed ({MaxWalkGridDimension} per axis).");
            }

            originX = (float)originXD;
            originZ = (float)originZD;
            width = Math.Max(1, (int)spanX);
            depth = Math.Max(1, (int)spanZ);

            var levelFactor = Math.Max(1, levels.Count);
            if ((long)width * depth > MaxWalkGridCells || (long)width * depth * levelFactor > MaxWalkGridCells)
            {
                throw new InvalidDataException(
                    $"Walk grid cell count ({(long)width * depth} x {levelFactor} levels) exceeds maximum allowed ({MaxWalkGridCells}).");
            }
        }

        private List<FloorTriCandidate> CollectStairCandidates()
        {
            var list = new List<FloorTriCandidate>();
            for (var i = 0; i < _faces.Length; i++)
            {
                var face = _faces[i];
                if (face.Normal.Y <= FloorNormalThreshold || (face.LayerMask & StairMask) == 0)
                    continue;
                var tri = CreateTriangle(face, i, CollisionSurfaceKind.Stairs);
                list.Add(new FloorTriCandidate(tri));
            }
            return list;
        }

        private static FloorTriCandidate[] BuildLevelCandidates(
            CollisionFloorLevel level,
            List<FloorTriCandidate> allStairs,
            float heightTolerance)
        {
            var candidates = new List<FloorTriCandidate>(level.Triangles.Count);
            var seenFaceIndices = new HashSet<int>();

            for (var i = 0; i < level.Triangles.Count; i++)
            {
                var tri = level.Triangles[i];
                candidates.Add(new FloorTriCandidate(tri));
                seenFaceIndices.Add(tri.FaceIndex);
            }

            var low = level.Y - heightTolerance;
            var high = level.Y + heightTolerance;
            for (var i = 0; i < allStairs.Count; i++)
            {
                var stair = allStairs[i];
                if (seenFaceIndices.Contains(stair.Triangle.FaceIndex))
                    continue;
                if (stair.Triangle.MaxY >= low && stair.Triangle.MinY <= high)
                {
                    candidates.Add(stair);
                    seenFaceIndices.Add(stair.Triangle.FaceIndex);
                }
            }

            return candidates.ToArray();
        }

        private static bool TrySampleFloorHeight(
            float px,
            float pz,
            float levelY,
            FloorTriCandidate[] candidates,
            out float sampleY)
        {
            var hasStairHit = false;
            var bestStairY = float.MinValue;
            var hasFallbackHit = false;
            var bestFallbackDiff = float.MaxValue;
            var bestFallbackY = 0f;

            for (var i = 0; i < candidates.Length; i++)
            {
                var c = candidates[i];
                if (px < c.MinX || px > c.MaxX || pz < c.MinZ || pz > c.MaxZ)
                    continue;

                var t = c.Triangle;
                if (!PointInTriangleXz(px, pz, t.V0, t.V1, t.V2))
                    continue;

                var y = InterpolateTriangleY(px, pz, t.V0, t.V1, t.V2);
                if (t.SurfaceKind == CollisionSurfaceKind.Stairs && y > levelY)
                {
                    if (!hasStairHit || y > bestStairY)
                    {
                        hasStairHit = true;
                        bestStairY = y;
                    }
                }
                else
                {
                    var diff = Math.Abs(y - levelY);
                    if (!hasFallbackHit || diff < bestFallbackDiff)
                    {
                        hasFallbackHit = true;
                        bestFallbackDiff = diff;
                        bestFallbackY = y;
                    }
                }
            }

            if (hasStairHit)
            {
                sampleY = bestStairY;
                return true;
            }
            if (hasFallbackHit)
            {
                sampleY = bestFallbackY;
                return true;
            }

            sampleY = 0f;
            return false;
        }

        private static bool PointInTriangleXz(float px, float pz, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            const float Eps = 1e-4f;
            var d0 = (p1.X - p0.X) * (pz - p0.Z) - (p1.Z - p0.Z) * (px - p0.X);
            var d1 = (p2.X - p1.X) * (pz - p1.Z) - (p2.Z - p1.Z) * (px - p1.X);
            var d2 = (p0.X - p2.X) * (pz - p2.Z) - (p0.Z - p2.Z) * (px - p2.X);
            return (d0 >= -Eps && d1 >= -Eps && d2 >= -Eps) || (d0 <= Eps && d1 <= Eps && d2 <= Eps);
        }

        private static float InterpolateTriangleY(float px, float pz, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            var area = (p1.X - p0.X) * (p2.Z - p0.Z) - (p2.X - p0.X) * (p1.Z - p0.Z);
            if (Math.Abs(area) < 1e-6f)
                return (p0.Y + p1.Y + p2.Y) / 3f;

            var invArea = 1f / area;
            var w0 = ((p1.X - px) * (p2.Z - pz) - (p2.X - px) * (p1.Z - pz)) * invArea;
            var w1 = ((p2.X - px) * (p0.Z - pz) - (p0.X - px) * (p2.Z - pz)) * invArea;
            var w2 = 1f - w0 - w1;
            return w0 * p0.Y + w1 * p1.Y + w2 * p2.Y;
        }

        private static bool IsCellWalkable(float px, float pz, float playerRadius, InternalWallSegment[] segments)
        {
            if (segments.Length == 0)
                return true;

            var minDistSq = float.MaxValue;
            var behindNearest = false;
            var radiusSq = playerRadius * playerRadius;

            for (var i = 0; i < segments.Length; i++)
            {
                var seg = segments[i];
                var t = Clamp(((px - seg.Ax) * seg.Dx + (pz - seg.Az) * seg.Dz) * seg.InvLenSq, 0f, 1f);
                var cx = seg.Ax + t * seg.Dx;
                var cz = seg.Az + t * seg.Dz;
                var dx = px - cx;
                var dz = pz - cz;
                var distSq = dx * dx + dz * dz;
                if (distSq < minDistSq)
                {
                    minDistSq = distSq;
                    var signedDist = (px - seg.Ax) * seg.Nx + (pz - seg.Az) * seg.Nz;
                    behindNearest = t > 0.01f && t < 0.99f && signedDist < -1f;
                }
            }

            if (behindNearest || minDistSq < radiusSq)
                return false;

            return IsInsideWalkableStrict(px, pz, segments);
        }

        private static bool IsInsideWalkableStrict(float px, float pz, InternalWallSegment[] segments)
        {
            var frontHits = 0;
            var backHits = 0;
            for (var i = 0; i < s_gridRays.Length; i++)
            {
                var ray = s_gridRays[i];
                var bestT = float.MaxValue;
                var bestDot = 0f;
                for (var j = 0; j < segments.Length; j++)
                {
                    var seg = segments[j];
                    if (TryRaySegmentHit(px, pz, ray.Dx, ray.Dz, seg, out var t) && t < bestT)
                    {
                        bestT = t;
                        bestDot = ray.Dx * seg.Nx + ray.Dz * seg.Nz;
                    }
                }

                if (bestT < float.MaxValue)
                {
                    if (bestDot < -0.01f)
                        frontHits++;
                    else if (bestDot > 0.01f)
                        backHits++;
                }
            }

            return frontHits > backHits && frontHits > s_gridRays.Length / 2;
        }

        private List<InternalWallSegment> ExtractAllWallSegments(uint wallMask)
        {
            var segments = new List<InternalWallSegment>();
            var seen = new HashSet<SegmentKey>();

            for (var i = 0; i < _faces.Length; i++)
            {
                var face = _faces[i];
                if ((face.LayerMask & wallMask) == 0 || Math.Abs(face.Normal.Y) > FloorNormalThreshold)
                    continue;

                var p0 = _vertices[face.V0];
                var p1 = _vertices[face.V1];
                var p2 = _vertices[face.V2];
                var yMin = Math.Min(p0.Y, Math.Min(p1.Y, p2.Y));
                var yMax = Math.Max(p0.Y, Math.Max(p1.Y, p2.Y));

                if (!TryGetLongestXzEdge(p0, p1, p2, out var ax, out var az, out var bx, out var bz))
                    continue;

                var normalLen = Hypot(face.Normal.X, face.Normal.Z);
                if (normalLen < 1e-4f)
                    continue;

                var nx = face.Normal.X / normalLen;
                var nz = face.Normal.Z / normalLen;
                var key = new SegmentKey(
                    (int)Math.Round(Math.Min(ax, bx) * 10f),
                    (int)Math.Round(Math.Min(az, bz) * 10f),
                    (int)Math.Round(Math.Max(ax, bx) * 10f),
                    (int)Math.Round(Math.Max(az, bz) * 10f),
                    (int)Math.Round(nx * 100f),
                    (int)Math.Round(nz * 100f),
                    (int)Math.Round(yMin * 10f),
                    (int)Math.Round(yMax * 10f),
                    face.LayerMask);
                if (seen.Add(key))
                    segments.Add(new InternalWallSegment(ax, az, bx, bz, nx, nz, face.LayerMask, yMin, yMax));
            }

            return segments;
        }

        private static InternalWallSegment[] FilterWallSegments(List<InternalWallSegment> all, float y)
        {
            var filtered = new List<InternalWallSegment>();
            var seen = new HashSet<Segment2DKey>();
            var low = y + 10f;
            var high = y + 55f;

            for (var i = 0; i < all.Count; i++)
            {
                var seg = all[i];
                if (seg.MaxY < low || seg.MinY > high)
                    continue;

                var key = new Segment2DKey(
                    (int)Math.Round(Math.Min(seg.Ax, seg.Bx) * 10f),
                    (int)Math.Round(Math.Min(seg.Az, seg.Bz) * 10f),
                    (int)Math.Round(Math.Max(seg.Ax, seg.Bx) * 10f),
                    (int)Math.Round(Math.Max(seg.Az, seg.Bz) * 10f),
                    (int)Math.Round(seg.Nx * 100f),
                    (int)Math.Round(seg.Nz * 100f));
                if (seen.Add(key))
                    filtered.Add(seg);
            }

            return filtered.ToArray();
        }

        private List<InternalWallSegment> ExtractWallSegments(float y, uint wallMask)
        {
            var segments = new List<InternalWallSegment>();
            var seen = new HashSet<Segment2DKey>();

            for (var i = 0; i < _faces.Length; i++)
            {
                var face = _faces[i];
                if ((face.LayerMask & wallMask) == 0 || Math.Abs(face.Normal.Y) > FloorNormalThreshold)
                    continue;

                var p0 = _vertices[face.V0];
                var p1 = _vertices[face.V1];
                var p2 = _vertices[face.V2];
                var yMin = Math.Min(p0.Y, Math.Min(p1.Y, p2.Y));
                var yMax = Math.Max(p0.Y, Math.Max(p1.Y, p2.Y));
                if (yMax < y + 10f || yMin > y + 55f)
                    continue;

                if (!TryGetLongestXzEdge(p0, p1, p2, out var ax, out var az, out var bx, out var bz))
                    continue;

                var normalLen = Hypot(face.Normal.X, face.Normal.Z);
                if (normalLen < 1e-4f)
                    continue;

                var nx = face.Normal.X / normalLen;
                var nz = face.Normal.Z / normalLen;
                var key = new Segment2DKey(
                    (int)Math.Round(Math.Min(ax, bx) * 10f),
                    (int)Math.Round(Math.Min(az, bz) * 10f),
                    (int)Math.Round(Math.Max(ax, bx) * 10f),
                    (int)Math.Round(Math.Max(az, bz) * 10f),
                    (int)Math.Round(nx * 100f),
                    (int)Math.Round(nz * 100f));
                if (seen.Add(key))
                    segments.Add(new InternalWallSegment(ax, az, bx, bz, nx, nz, face.LayerMask, yMin, yMax));
            }

            return segments;
        }

        private static bool TryGetLongestXzEdge(
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            out float ax,
            out float az,
            out float bx,
            out float bz)
        {
            var d01 = LengthSqXz(p0, p1);
            var d12 = LengthSqXz(p1, p2);
            var d20 = LengthSqXz(p2, p0);

            var maxLenSq = d01;
            var a = p0;
            var b = p1;
            if (d12 > maxLenSq)
            {
                maxLenSq = d12;
                a = p1;
                b = p2;
            }
            if (d20 > maxLenSq)
            {
                maxLenSq = d20;
                a = p2;
                b = p0;
            }

            ax = a.X;
            az = a.Z;
            bx = b.X;
            bz = b.Z;
            return maxLenSq >= 1f;
        }

        private static float LengthSqXz(Vector3 a, Vector3 b)
        {
            var dx = a.X - b.X;
            var dz = a.Z - b.Z;
            return dx * dx + dz * dz;
        }

        private static void RefineDisk(
            float px,
            float pz,
            float step,
            int span,
            List<InternalWallSegment> segments,
            ref float bestR,
            ref float bestX,
            ref float bestZ)
        {
            var baseX = bestX;
            var baseZ = bestZ;
            for (var ix = -span; ix <= span; ix++)
            {
                for (var iz = -span; iz <= span; iz++)
                {
                    var cx = baseX + ix * step;
                    var cz = baseZ + iz * step;
                    var distFromSpawn = Hypot(cx - px, cz - pz);
                    if (distFromSpawn > MaxClearance)
                        continue;

                    var wallDist = Math.Min(WallDistance(cx, cz, segments), MaxClearance);
                    if (wallDist > bestR && wallDist >= distFromSpawn && !CrossesWall(px, pz, cx, cz, segments))
                    {
                        bestR = wallDist;
                        bestX = cx;
                        bestZ = cz;
                    }
                }
            }
        }

        private static bool IsInsideWalkable(float px, float pz, List<InternalWallSegment> segments)
        {
            var bestDist = float.MaxValue;
            var behindNearest = false;
            for (var i = 0; i < segments.Count; i++)
            {
                var seg = segments[i];
                SegmentDistance(px, pz, seg, out var dist, out var t);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    var signedDist = (px - seg.Ax) * seg.Nx + (pz - seg.Az) * seg.Nz;
                    behindNearest = t > 0.01f && t < 0.99f && signedDist < -1f;
                }
            }
            if (behindNearest)
                return false;

            var frontHits = 0;
            var backHits = 0;
            for (var i = 0; i < s_clearanceRays.Length; i++)
            {
                var ray = s_clearanceRays[i];
                var bestT = float.MaxValue;
                var bestDot = 0f;
                for (var j = 0; j < segments.Count; j++)
                {
                    var seg = segments[j];
                    if (TryRaySegmentHit(px, pz, ray.Dx, ray.Dz, seg, out var t) && t < bestT)
                    {
                        bestT = t;
                        bestDot = ray.Dx * seg.Nx + ray.Dz * seg.Nz;
                    }
                }

                if (bestT < float.MaxValue)
                {
                    if (bestDot < -0.01f)
                        frontHits++;
                    else if (bestDot > 0.01f)
                        backHits++;
                }
            }

            return frontHits > backHits;
        }

        private static float WallDistance(float px, float pz, List<InternalWallSegment> segments)
        {
            var minDist = float.MaxValue;
            for (var i = 0; i < segments.Count; i++)
            {
                SegmentDistance(px, pz, segments[i], out var dist, out _);
                if (dist < minDist)
                    minDist = dist;
            }
            return minDist;
        }

        private static bool CrossesWall(float x0, float z0, float x1, float z1, List<InternalWallSegment> segments)
        {
            var dx = x1 - x0;
            var dz = z1 - z0;
            var len = Hypot(dx, dz);
            if (len < 1e-6f)
                return false;

            var ux = dx / len;
            var uz = dz / len;
            for (var i = 0; i < segments.Count; i++)
            {
                if (TryRaySegmentHit(x0, z0, ux, uz, segments[i], out var t) && t < len - 1e-3f)
                    return true;
            }
            return false;
        }

        private static void SegmentDistance(
            float px,
            float pz,
            InternalWallSegment seg,
            out float distance,
            out float t)
        {
            t = Clamp(((px - seg.Ax) * seg.Dx + (pz - seg.Az) * seg.Dz) * seg.InvLenSq, 0f, 1f);
            var cx = seg.Ax + t * seg.Dx;
            var cz = seg.Az + t * seg.Dz;
            distance = Hypot(px - cx, pz - cz);
        }

        private static bool TryRaySegmentHit(
            float px,
            float pz,
            float dx,
            float dz,
            InternalWallSegment seg,
            out float t)
        {
            var denom = dx * seg.Dz - dz * seg.Dx;
            if (Math.Abs(denom) < 1e-9f)
            {
                t = 0f;
                return false;
            }

            var qpx = seg.Ax - px;
            var qpz = seg.Az - pz;
            t = (qpx * seg.Dz - qpz * seg.Dx) / denom;
            var u = (qpx * dz - qpz * dx) / denom;
            return t > 1e-3f && u >= -1e-6f && u <= 1f + 1e-6f;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        private static bool IsFinite(Vector3 value) => IsFinite(value.X) && IsFinite(value.Y) && IsFinite(value.Z);

        private static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static float Clamp(float value, float min, float max)
        {
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }

        private static unsafe Vector3 ReadVector3(ReadOnlySpan<byte> span)
        {
            var x = BinaryPrimitives.ReadInt32LittleEndian(span);
            var y = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(4));
            var z = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(8));
            return new Vector3(*(float*)&x, *(float*)&y, *(float*)&z);
        }

        private static RayDir[] CreateRays(int count)
        {
            var rays = new RayDir[count];
            var step = 2.0 * Math.PI / count;
            for (var i = 0; i < count; i++)
            {
                var angle = i * step;
                rays[i] = new RayDir((float)Math.Cos(angle), (float)Math.Sin(angle));
            }
            return rays;
        }

        private sealed class FloorCluster
        {
            public FloorCluster(CollisionTriangle first)
            {
                AnchorY = first.AverageY;
                MinY = first.MinY;
                MaxY = first.MaxY;
                Triangles = new List<CollisionTriangle> { first };
                HasStairs = first.SurfaceKind == CollisionSurfaceKind.Stairs;
            }

            public float AnchorY { get; }
            public float RepresentativeY { get; private set; }
            public float MinY { get; private set; }
            public float MaxY { get; private set; }
            public List<CollisionTriangle> Triangles { get; }
            public bool HasStairs { get; private set; }

            public void Add(CollisionTriangle tri)
            {
                Triangles.Add(tri);
                if (tri.MinY < MinY)
                    MinY = tri.MinY;
                if (tri.MaxY > MaxY)
                    MaxY = tri.MaxY;
                if (tri.SurfaceKind == CollisionSurfaceKind.Stairs)
                    HasStairs = true;
            }

            public void ComputeRepresentativeY()
            {
                var buckets = new Dictionary<int, (double AreaSum, double WeightedYSum)>();
                for (var i = 0; i < Triangles.Count; i++)
                {
                    var t = Triangles[i];
                    var key = (int)Math.Round(t.AverageY * 2.0);
                    var area = (double)t.AreaXz;
                    if (!IsFinite(area) || area < 1.0)
                        area = 1.0;
                    buckets.TryGetValue(key, out var cur);
                    buckets[key] = (cur.AreaSum + area, cur.WeightedYSum + area * t.AverageY);
                }

                var bestKey = int.MaxValue;
                var bestArea = -1.0;
                var bestWeightedY = (double)AnchorY;
                foreach (var kv in buckets)
                {
                    if (kv.Value.AreaSum > bestArea ||
                        (Math.Abs(kv.Value.AreaSum - bestArea) < 1e-6 && kv.Key < bestKey))
                    {
                        bestKey = kv.Key;
                        bestArea = kv.Value.AreaSum;
                        bestWeightedY = kv.Value.WeightedYSum / kv.Value.AreaSum;
                    }
                }

                RepresentativeY = (float)Math.Round(bestWeightedY, 3);
            }

            public CollisionFloorLevel ToFloorLevel(int levelIndex)
            {
                var min = new Vector3(float.MaxValue);
                var max = new Vector3(float.MinValue);
                for (var i = 0; i < Triangles.Count; i++)
                {
                    var t = Triangles[i];
                    min = Vector3.Min(min, Vector3.Min(t.V0, Vector3.Min(t.V1, t.V2)));
                    max = Vector3.Max(max, Vector3.Max(t.V0, Vector3.Max(t.V1, t.V2)));
                }

                return new CollisionFloorLevel(
                    levelIndex,
                    RepresentativeY,
                    MinY,
                    MaxY,
                    Triangles.ToArray(),
                    HasStairs,
                    new CollisionBounds(min, max));
            }
        }

        private readonly struct FloorTriCandidate
        {
            public FloorTriCandidate(CollisionTriangle triangle)
            {
                Triangle = triangle;
                MinX = Math.Min(triangle.V0.X, Math.Min(triangle.V1.X, triangle.V2.X)) - 1e-3f;
                MaxX = Math.Max(triangle.V0.X, Math.Max(triangle.V1.X, triangle.V2.X)) + 1e-3f;
                MinZ = Math.Min(triangle.V0.Z, Math.Min(triangle.V1.Z, triangle.V2.Z)) - 1e-3f;
                MaxZ = Math.Max(triangle.V0.Z, Math.Max(triangle.V1.Z, triangle.V2.Z)) + 1e-3f;
            }

            public CollisionTriangle Triangle { get; }
            public float MinX { get; }
            public float MaxX { get; }
            public float MinZ { get; }
            public float MaxZ { get; }
        }

        private readonly struct InternalWallSegment
        {
            public InternalWallSegment(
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
                Dx = bx - ax;
                Dz = bz - az;
                InvLenSq = 1f / (Dx * Dx + Dz * Dz);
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
            public float Dx { get; }
            public float Dz { get; }
            public float InvLenSq { get; }
            public float Nx { get; }
            public float Nz { get; }
            public uint LayerMask { get; }
            public float MinY { get; }
            public float MaxY { get; }
        }

        private readonly struct RayDir
        {
            public RayDir(float dx, float dz)
            {
                Dx = dx;
                Dz = dz;
            }

            public float Dx { get; }
            public float Dz { get; }
        }

        private readonly struct Segment2DKey : IEquatable<Segment2DKey>
        {
            private readonly int _minX;
            private readonly int _minZ;
            private readonly int _maxX;
            private readonly int _maxZ;
            private readonly int _nx;
            private readonly int _nz;

            public Segment2DKey(int minX, int minZ, int maxX, int maxZ, int nx, int nz)
            {
                _minX = minX;
                _minZ = minZ;
                _maxX = maxX;
                _maxZ = maxZ;
                _nx = nx;
                _nz = nz;
            }

            public bool Equals(Segment2DKey other) =>
                _minX == other._minX &&
                _minZ == other._minZ &&
                _maxX == other._maxX &&
                _maxZ == other._maxZ &&
                _nx == other._nx &&
                _nz == other._nz;

            public override bool Equals(object? obj) => obj is Segment2DKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    var h = _minX;
                    h = (h * 397) ^ _minZ;
                    h = (h * 397) ^ _maxX;
                    h = (h * 397) ^ _maxZ;
                    h = (h * 397) ^ _nx;
                    h = (h * 397) ^ _nz;
                    return h;
                }
            }
        }

        private readonly struct SegmentKey : IEquatable<SegmentKey>
        {
            private readonly int _minX;
            private readonly int _minZ;
            private readonly int _maxX;
            private readonly int _maxZ;
            private readonly int _nx;
            private readonly int _nz;
            private readonly int _minY;
            private readonly int _maxY;
            private readonly uint _mask;

            public SegmentKey(int minX, int minZ, int maxX, int maxZ, int nx, int nz, int minY, int maxY, uint mask)
            {
                _minX = minX;
                _minZ = minZ;
                _maxX = maxX;
                _maxZ = maxZ;
                _nx = nx;
                _nz = nz;
                _minY = minY;
                _maxY = maxY;
                _mask = mask;
            }

            public bool Equals(SegmentKey other) =>
                _minX == other._minX &&
                _minZ == other._minZ &&
                _maxX == other._maxX &&
                _maxZ == other._maxZ &&
                _nx == other._nx &&
                _nz == other._nz &&
                _minY == other._minY &&
                _maxY == other._maxY &&
                _mask == other._mask;

            public override bool Equals(object? obj) => obj is SegmentKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    var h = _minX;
                    h = (h * 397) ^ _minZ;
                    h = (h * 397) ^ _maxX;
                    h = (h * 397) ^ _maxZ;
                    h = (h * 397) ^ _nx;
                    h = (h * 397) ^ _nz;
                    h = (h * 397) ^ _minY;
                    h = (h * 397) ^ _maxY;
                    h = (h * 397) ^ (int)_mask;
                    return h;
                }
            }
        }
    }
}
