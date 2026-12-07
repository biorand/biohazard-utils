using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Collision;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestCollisionFile
    {
        private sealed class SyntheticSbcBuilder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<(Vector3 Normal, ushort V0, ushort V1, ushort V2, ushort LayerIndex, byte E0, byte E1, byte E2)> _faces =
                new List<(Vector3, ushort, ushort, ushort, ushort, byte, byte, byte)>();
            private readonly List<uint> _layerMasks = new List<uint>();
            private readonly List<(ushort F0, ushort F1, byte B0, byte B1, byte B2, byte B3, ushort LayerIndex)> _pairs =
                new List<(ushort, ushort, byte, byte, byte, byte, ushort)>();

            public ushort EnsureLayer(uint mask)
            {
                for (var i = 0; i < _layerMasks.Count; i++)
                {
                    if (_layerMasks[i] == mask)
                        return (ushort)i;
                }
                _layerMasks.Add(mask);
                return (ushort)(_layerMasks.Count - 1);
            }

            public ushort AddVertex(float x, float y, float z)
            {
                _vertices.Add(new Vector3(x, y, z));
                return (ushort)(_vertices.Count - 1);
            }

            public ushort AddTriangle(Vector3 p0, Vector3 p1, Vector3 p2, uint layerMask, byte e0 = 1, byte e1 = 1, byte e2 = 1)
            {
                var layerIdx = EnsureLayer(layerMask);
                var v0 = AddVertex(p0.X, p0.Y, p0.Z);
                var v1 = AddVertex(p1.X, p1.Y, p1.Z);
                var v2 = AddVertex(p2.X, p2.Y, p2.Z);
                var normal = Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0));
                _faces.Add((normal, v0, v1, v2, layerIdx, e0, e1, e2));
                var faceIdx = (ushort)(_faces.Count - 1);
                _pairs.Add((faceIdx, CollisionPair.NoSecondFace, 0xFF, 0xFF, 0xFF, 0xFF, layerIdx));
                return faceIdx;
            }

            public void AddHorizontalQuad(float x0, float z0, float x1, float z1, float y, uint layerMask, bool facingUp = true)
            {
                var layerIdx = EnsureLayer(layerMask);
                var v0 = AddVertex(x0, y, z0);
                var v1 = AddVertex(x1, y, z0);
                var v2 = AddVertex(x1, y, z1);
                var v3 = AddVertex(x0, y, z1);
                if (facingUp)
                {
                    var f0 = AddFaceDirect(new Vector3(0, 1, 0), v0, v2, v1, layerIdx);
                    var f1 = AddFaceDirect(new Vector3(0, 1, 0), v0, v3, v2, layerIdx);
                    _pairs.Add((f0, f1, 0, 1, 2, 1, layerIdx));
                }
                else
                {
                    var f0 = AddFaceDirect(new Vector3(0, -1, 0), v0, v1, v2, layerIdx);
                    var f1 = AddFaceDirect(new Vector3(0, -1, 0), v0, v2, v3, layerIdx);
                    _pairs.Add((f0, f1, 0, 2, 1, 2, layerIdx));
                }
            }

            public void AddVerticalWall(float ax, float az, float bx, float bz, float yMin, float yMax, uint layerMask)
            {
                var layerIdx = EnsureLayer(layerMask);
                var dx = bx - ax;
                var dz = bz - az;
                var p0 = new Vector3(ax, yMin, az);
                var p1 = new Vector3(bx, yMin, bz);
                var p2 = new Vector3(bx, yMax, bz);
                var p3 = new Vector3(ax, yMax, az);
                var normal = Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0));
                if (float.IsNaN(normal.X))
                    normal = Vector3.Normalize(new Vector3(-dz, 0, dx));

                var v0 = AddVertex(p0.X, p0.Y, p0.Z);
                var v1 = AddVertex(p1.X, p1.Y, p1.Z);
                var v2 = AddVertex(p2.X, p2.Y, p2.Z);
                var v3 = AddVertex(p3.X, p3.Y, p3.Z);
                var f0 = AddFaceDirect(normal, v0, v1, v2, layerIdx);
                var f1 = AddFaceDirect(normal, v0, v2, v3, layerIdx);
                _pairs.Add((f0, f1, 0, 2, 1, 2, layerIdx));
            }

            public void AddRoomBoundaryBox(float x0, float z0, float x1, float z1, float yMin, float yMax, uint wallMask = RoomCollision.PrimaryWallMask)
            {
                // Cross(p1-p0, p2-p0) yields (-dz, 0, dx), so clockwise in XZ faces inward.
                AddVerticalWall(x0, z1, x0, z0, yMin, yMax, wallMask); // +X inward
                AddVerticalWall(x1, z0, x1, z1, yMin, yMax, wallMask); // -X inward
                AddVerticalWall(x0, z0, x1, z0, yMin, yMax, wallMask); // +Z inward
                AddVerticalWall(x1, z1, x0, z1, yMin, yMax, wallMask); // -Z inward
            }

            public void AddObstacleBox(float x0, float z0, float x1, float z1, float yMin, float yMax, uint wallMask = RoomCollision.PrimaryWallMask)
            {
                // Normals point OUTWARD around the obstacle (counter-clockwise in XZ).
                AddVerticalWall(x0, z0, x0, z1, yMin, yMax, wallMask); // -X outward
                AddVerticalWall(x1, z1, x1, z0, yMin, yMax, wallMask); // +X outward
                AddVerticalWall(x1, z0, x0, z0, yMin, yMax, wallMask); // -Z outward
                AddVerticalWall(x0, z1, x1, z1, yMin, yMax, wallMask); // +Z outward
            }

            private ushort AddFaceDirect(Vector3 normal, ushort v0, ushort v1, ushort v2, ushort layerIdx)
            {
                _faces.Add((normal, v0, v1, v2, layerIdx, 1, 1, 1));
                return (ushort)(_faces.Count - 1);
            }

            public byte[] Build(int bvhNodeCount = 1)
            {
                var min = new Vector3(float.MaxValue);
                var max = new Vector3(float.MinValue);
                for (var i = 0; i < _vertices.Count; i++)
                {
                    min = Vector3.Min(min, _vertices[i]);
                    max = Vector3.Max(max, _vertices[i]);
                }
                if (_vertices.Count == 0)
                {
                    min = Vector3.Zero;
                    max = Vector3.Zero;
                }

                var bvhSize = (uint)((bvhNodeCount + 1) * RoomCollision.BvhNodeSize);
                var facesOffset = RoomCollision.HeaderSize + (int)bvhSize + RoomCollision.BvhHeaderSize;
                var verticesOffset = facesOffset + _faces.Count * RoomCollision.FaceStride;
                var layersOffset = verticesOffset + _vertices.Count * RoomCollision.VertexStride;
                var pairsOffset = layersOffset + _layerMasks.Count * RoomCollision.LayerStride;
                var totalSize = pairsOffset + _pairs.Count * RoomCollision.PairStride;

                var data = new byte[totalSize];
                var span = data.AsSpan();

                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x00, 4), RoomCollision.Magic);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x04, 4), 0x781ACA20u);
                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(0x10, 2), 1);
                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(0x12, 2), (ushort)_layerMasks.Count);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x14, 4), (uint)_pairs.Count);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x18, 4), (uint)_faces.Count);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x1C, 4), (uint)_vertices.Count);
                WriteVector3(span.Slice(0x30, 12), min);
                WriteVector3(span.Slice(0x40, 12), max);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x50, 4), bvhSize);
                WriteVector3(span.Slice(0x54, 12), min);
                WriteVector3(span.Slice(0x64, 12), max);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x84, 4), (uint)_pairs.Count);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x8C, 4), (uint)_faces.Count);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x94, 4), (uint)_vertices.Count);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(0x98, 4), 0xFFFFFFFFu);

                // Object BVHC header
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(RoomCollision.HeaderSize, 4), RoomCollision.BvhMagic);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(RoomCollision.HeaderSize + 0x04, 4), 0x77B17B24u);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(RoomCollision.HeaderSize + 0x08, 4), 1u);
                WriteVector3(span.Slice(RoomCollision.HeaderSize + 0x10, 12), min);
                WriteVector3(span.Slice(RoomCollision.HeaderSize + 0x20, 12), max);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(RoomCollision.HeaderSize + 0x30, 4), (uint)bvhNodeCount);

                // Root BVHC header
                var rootBvhOffset = RoomCollision.HeaderSize + 0x40 + bvhNodeCount * RoomCollision.BvhNodeSize;
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(rootBvhOffset, 4), RoomCollision.BvhMagic);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(rootBvhOffset + 0x04, 4), 0x77B17B24u);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(rootBvhOffset + 0x08, 4), 1u);

                for (var i = 0; i < _faces.Count; i++)
                {
                    var f = _faces[i];
                    var off = facesOffset + i * RoomCollision.FaceStride;
                    WriteVector3(span.Slice(off, 12), f.Normal);
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off + 0x0C, 2), f.V0);
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off + 0x0E, 2), f.V1);
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off + 0x10, 2), f.V2);
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off + 0x12, 2), f.LayerIndex);
                    data[off + 0x18] = f.E0;
                    data[off + 0x19] = f.E1;
                    data[off + 0x1A] = f.E2;
                }

                for (var i = 0; i < _vertices.Count; i++)
                {
                    var off = verticesOffset + i * RoomCollision.VertexStride;
                    WriteVector3(span.Slice(off, 12), _vertices[i]);
                }

                for (var i = 0; i < _layerMasks.Count; i++)
                {
                    var off = layersOffset + i * RoomCollision.LayerStride;
                    var mask = _layerMasks[i];
                    BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(off, 4), mask);
                    var typeId = 0u;
                    var m = mask;
                    while (m > 1)
                    {
                        m >>= 1;
                        typeId++;
                    }
                    BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(off + 4, 4), typeId);
                    BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(off + 0x1C, 4), 1u);
                }

                for (var i = 0; i < _pairs.Count; i++)
                {
                    var p = _pairs[i];
                    var off = pairsOffset + i * RoomCollision.PairStride;
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off, 2), p.F0);
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off + 2, 2), p.F1);
                    data[off + 4] = p.B0;
                    data[off + 5] = p.B1;
                    data[off + 6] = p.B2;
                    data[off + 7] = p.B3;
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(off + 8, 2), p.LayerIndex);
                }

                return data;
            }

            private static void WriteVector3(Span<byte> span, Vector3 v)
            {
                BitConverter.GetBytes(v.X).CopyTo(span.Slice(0, 4));
                BitConverter.GetBytes(v.Y).CopyTo(span.Slice(4, 4));
                BitConverter.GetBytes(v.Z).CopyTo(span.Slice(8, 4));
            }
        }

        [Fact]
        public void FromSbc_ParsesHeaderVerticesFacesLayersPairsAndBounds()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 200, 300, 0, RoomCollision.PrimaryWallMask);
            builder.AddRoomBoundaryBox(0, 0, 200, 300, 0, 250, RoomCollision.PrimaryWallMask);
            builder.AddVerticalWall(100, 0, 100, 300, 0, 250, RoomCollision.EnemyWallMask);

            var raw = builder.Build(bvhNodeCount: 3);
            var col = RoomCollision.FromSbc(raw);

            Assert.Equal(0x781ACA20u, col.FormatVersion);
            Assert.Equal((ushort)1, col.ObjectCount);
            Assert.Equal(4u * RoomCollision.BvhNodeSize, col.BvhSize);
            Assert.Equal(3, col.BvhNodeCount);
            Assert.Equal(new Vector3(0, 0, 0), col.Bounds.Min);
            Assert.Equal(new Vector3(200, 250, 300), col.Bounds.Max);
            Assert.Equal(col.Bounds.Min, col.HeaderBounds.Min);
            Assert.Equal(col.Bounds.Max, col.HeaderBounds.Max);
            Assert.Equal(24, col.Vertices.Count);
            Assert.Equal(12, col.Faces.Count);
            Assert.Equal(2, col.Layers.Count);
            Assert.Equal(6, col.Pairs.Count);

            Assert.Equal(RoomCollision.PrimaryWallMask, col.Layers[0].Mask);
            Assert.Equal(0u, col.Layers[0].TypeId);
            Assert.Equal(RoomCollision.EnemyWallMask, col.Layers[1].Mask);
            Assert.Equal(2u, col.Layers[1].TypeId);
            Assert.True(col.Pairs.All(p => p.IsQuad));
        }

        [Fact]
        public void FromSbc_RejectsInvalidData()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 100, 100, 0, RoomCollision.PrimaryWallMask);
            var valid = builder.Build();

            // Too short
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(valid.AsSpan(0, 16)));

            // Bad magic
            var badMagic = (byte[])valid.Clone();
            badMagic[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badMagic));

            // ObjectCount != 1
            var badObj = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badObj.AsSpan(0x10, 2), 2);
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badObj));

            // Truncated length
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(valid.AsSpan(0, valid.Length - 1)));

            // Out-of-range vertex index in face
            var bvhSize = BinaryPrimitives.ReadUInt32LittleEndian(valid.AsSpan(0x50, 4));
            var facesOffset = RoomCollision.HeaderSize + (int)bvhSize + RoomCollision.BvhHeaderSize;
            var badVert = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badVert.AsSpan(facesOffset + 0x0C, 2), 999);
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badVert));

            // Out-of-range layer index in face
            var badLayer = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badLayer.AsSpan(facesOffset + 0x12, 2), 99);
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badLayer));

            // Out-of-range face index in pair
            var badPair = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badPair.AsSpan(badPair.Length - RoomCollision.PairStride, 2), 99);
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badPair));
        }

        [Fact]
        public void GetFloorLevels_And_GetWallGroups_SeparatesFloorsCeilingsStairsAndWallMasks()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 200, 200, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
            builder.AddHorizontalQuad(0, 0, 200, 200, 250f, RoomCollision.PrimaryWallMask, facingUp: false); // ceiling
            builder.AddHorizontalQuad(0, 0, 200, 200, 300f, RoomCollision.PrimaryWallMask, facingUp: true);
            builder.AddTriangle(
                new Vector3(50, 0, 0),
                new Vector3(50, 0, 80),
                new Vector3(200, 150, 0),
                RoomCollision.StairMask);
            builder.AddRoomBoundaryBox(0, 0, 200, 200, 0, 250, RoomCollision.PrimaryWallMask);
            builder.AddVerticalWall(100, 0, 100, 200, 0, 250, RoomCollision.EnemyWallMask);

            var col = RoomCollision.FromSbc(builder.Build());

            var levels = col.GetFloorLevels();
            Assert.Equal(2, levels.Count);
            Assert.Equal(0, levels[0].Level);
            Assert.Equal(0f, levels[0].Y);
            Assert.True(levels[0].HasStairs);
            Assert.Equal(3, levels[0].Triangles.Count);
            Assert.Equal(1, levels[1].Level);
            Assert.Equal(300f, levels[1].Y);
            Assert.False(levels[1].HasStairs);
            Assert.Equal(2, levels[1].Triangles.Count);

            var ceilings = col.GetCeilings();
            Assert.Equal(2, ceilings.Count);
            Assert.All(ceilings, c => Assert.True(c.Normal.Y < -RoomCollision.FloorNormalThreshold));

            var walls = col.GetWallGroups();
            Assert.Equal(2, walls.Count);
            Assert.Equal(RoomCollision.PrimaryWallMask, walls[0].Mask);
            Assert.Equal(8, walls[0].Triangles.Count);
            Assert.Equal(RoomCollision.EnemyWallMask, walls[1].Mask);
            Assert.Equal(2, walls[1].Triangles.Count);
        }

        [Fact]
        public void BuildWalkGrid_SingleRoomWithObstacleAndOversizedFloor_ErodesWallsAndBlocksInterior()
        {
            var builder = new SyntheticSbcBuilder();
            // Oversized floor quad extending past the walls (as seen in real RE0 .sbc rooms)
            builder.AddHorizontalQuad(-100, -100, 400, 400, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
            builder.AddRoomBoundaryBox(0, 0, 300, 300, 0f, 250f, RoomCollision.PrimaryWallMask);
            // Solid interior obstacle box [100..150] x [100..150]
            builder.AddObstacleBox(100, 100, 150, 150, 0f, 100f, RoomCollision.PrimaryWallMask);
            // Enemy-only wall at X=225 should be ignored when wallMask == PrimaryWallMask
            builder.AddVerticalWall(225, 0, 225, 300, 0f, 250f, RoomCollision.EnemyWallMask);

            var col = RoomCollision.FromSbc(builder.Build());
            var grid = col.BuildWalkGrid(cellSize: 25f, playerRadius: 30f, wallMask: RoomCollision.PrimaryWallMask);

            Assert.Single(grid.Levels);
            var lvl = grid.Levels[0];
            Assert.True(lvl.WalkableCellCount > 0);

            // Outside walls (on oversized floor quad) must be unwalkable
            Assert.True(grid.TryWorldToCell(-50f, 150f, out var ox, out var oz));
            Assert.False(lvl.IsWalkable(ox, oz));

            // Within 30 units of outer wall (center at x=12.5 -> dist 12.5 < 30) must be unwalkable
            Assert.True(grid.TryWorldToCell(12.5f, 162.5f, out var nx, out var nz));
            Assert.False(lvl.IsWalkable(nx, nz));

            // Inside obstacle box (125, 125) and within 30 units of it (87.5, 125) must be unwalkable
            Assert.True(grid.TryWorldToCell(125f, 125f, out var bx, out var bz));
            Assert.False(lvl.IsWalkable(bx, bz));
            Assert.True(grid.TryWorldToCell(87.5f, 125f, out var abx, out var abz));
            Assert.False(lvl.IsWalkable(abx, abz));

            // Open floor far from obstacle & walls (e.g. x=237.5, z=212.5) must be walkable despite EnemyWallMask at x=225
            Assert.True(grid.TryWorldToCell(237.5f, 212.5f, out var gx, out var gz));
            Assert.True(lvl.IsWalkable(gx, gz));
            Assert.True(lvl.TryGetHeight(gx, gz, out var sampledY));
            Assert.Equal(0f, sampledY);

            // Including EnemyWallMask blocks cells near x=225
            var enemyMaskedGrid = col.BuildWalkGrid(cellSize: 25f, playerRadius: 30f, wallMask: RoomCollision.DefaultWallMask);
            Assert.False(enemyMaskedGrid.Levels[0].IsWalkable(gx, gz));

            // Base64 bitmap round-trip check
            var decoded = WalkGridLevel.DecodeBitmap(lvl.WalkableBase64);
            var bitCount = 0;
            for (var z = 0; z < lvl.Depth; z++)
            {
                for (var x = 0; x < lvl.Width; x++)
                {
                    var bit = WalkGridLevel.ReadBit(decoded, lvl.Width, x, z);
                    Assert.Equal(lvl.IsWalkable(x, z), bit);
                    if (bit)
                        bitCount++;
                }
            }
            Assert.Equal(lvl.WalkableCellCount, bitCount);
        }

        [Fact]
        public void BuildWalkGrid_MultiFloorAndStairs_PreservesHeightLevelsAndIsDeterministic()
        {
            var builder = new SyntheticSbcBuilder();
            // Ground floor Y=0 [0..250] x [0..200]
            builder.AddHorizontalQuad(0, 0, 250, 200, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
            // Upper floor Y=200 [350..550] x [0..200]
            builder.AddHorizontalQuad(350, 0, 550, 200, 200f, RoomCollision.PrimaryWallMask, facingUp: true);
            // <=45-degree stair ramp connecting X=50 (Y=0) to X=350 (Y=200) across Z=[50..150] (normal.y ~= 0.832)
            builder.AddTriangle(new Vector3(50, 0, 50), new Vector3(50, 0, 150), new Vector3(350, 200, 50), RoomCollision.StairMask);
            builder.AddTriangle(new Vector3(50, 0, 150), new Vector3(350, 200, 150), new Vector3(350, 200, 50), RoomCollision.StairMask);
            // Enclosing room walls [0..550] x [0..200], height [-10..400]
            builder.AddRoomBoundaryBox(0, 0, 550, 200, -10f, 400f, RoomCollision.PrimaryWallMask);

            var col = RoomCollision.FromSbc(builder.Build());
            var gridA = col.BuildWalkGrid(cellSize: 25f, playerRadius: 30f);
            var gridB = col.BuildWalkGrid(cellSize: 25f, playerRadius: 30f);

            Assert.Equal(2, gridA.Levels.Count);
            Assert.Equal(0f, gridA.Levels[0].Y);
            Assert.Equal(200f, gridA.Levels[1].Y);
            Assert.True(gridA.Levels[0].WalkableCellCount > 0);
            Assert.True(gridA.Levels[1].WalkableCellCount > 0);

            // Mid-stair cell at X=162.5, Z=100 -> stair Y = (162.5 - 50) / 300 * 200 = 75.0
            Assert.True(gridA.TryWorldToCell(162.5f, 100f, out var sx, out var sz));
            Assert.True(gridA.Levels[0].IsWalkable(sx, sz));
            Assert.True(gridA.Levels[0].TryGetHeight(sx, sz, out var stairY));
            Assert.True(stairY > 72f && stairY < 78f, $"Expected interpolated stair Y ~75.0, got {stairY}.");

            // Determinism check
            for (var i = 0; i < gridA.Levels.Count; i++)
            {
                Assert.Equal(gridA.Levels[i].WalkableCellCount, gridB.Levels[i].WalkableCellCount);
                Assert.Equal(gridA.Levels[i].WalkableBase64, gridB.Levels[i].WalkableBase64);
            }
        }

        [Fact]
        public void BuildWalkGrid_OpenPlatformWithNoWalls_WalkableOnFloorOnly()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 200, 200, 0f, RoomCollision.PrimaryWallMask, facingUp: true);

            var col = RoomCollision.FromSbc(builder.Build());
            var grid = col.BuildWalkGrid(cellSize: 25f, playerRadius: 30f);

            Assert.Single(grid.Levels);
            Assert.Equal(8, grid.Width);
            Assert.Equal(8, grid.Depth);
            Assert.Equal(64, grid.Levels[0].WalkableCellCount);
        }

        [Fact]
        public void FromSbc_RejectsInvalidBvhNodeCount()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 100, 100, 0, RoomCollision.PrimaryWallMask);
            var valid = builder.Build(bvhNodeCount: 1);

            // nodeCount >= 0x80000000 must throw InvalidDataException (not OverflowException)
            foreach (var badNodeCount in new uint[] { 0x80000000u, 0xFFFFFFFFu, 2u })
            {
                var mutated = (byte[])valid.Clone();
                BinaryPrimitives.WriteUInt32LittleEndian(mutated.AsSpan(RoomCollision.HeaderSize + 0x30, 4), badNodeCount);
                Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(mutated));
            }

            // bvhSize that is not a multiple of BvhNodeSize (0x70) must throw InvalidDataException
            var validBvhSize = BinaryPrimitives.ReadUInt32LittleEndian(valid.AsSpan(0x50, 4));
            var badBvhSize = validBvhSize + 0x10u;
            var shifted = new byte[valid.Length + 0x10];
            Array.Copy(valid, 0, shifted, 0, RoomCollision.HeaderSize + RoomCollision.BvhHeaderSize + (int)validBvhSize);
            Array.Copy(
                valid,
                RoomCollision.HeaderSize + RoomCollision.BvhHeaderSize + (int)validBvhSize,
                shifted,
                RoomCollision.HeaderSize + RoomCollision.BvhHeaderSize + (int)badBvhSize,
                valid.Length - (RoomCollision.HeaderSize + RoomCollision.BvhHeaderSize + (int)validBvhSize));
            BinaryPrimitives.WriteUInt32LittleEndian(shifted.AsSpan(0x50, 4), badBvhSize);
            Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(shifted));
        }

        [Fact]
        public void FromSbc_RejectsNonFiniteFloats()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 100, 100, 0, RoomCollision.PrimaryWallMask);
            var valid = builder.Build();

            var bvhSize = BinaryPrimitives.ReadUInt32LittleEndian(valid.AsSpan(0x50, 4));
            var faceCount = BinaryPrimitives.ReadUInt32LittleEndian(valid.AsSpan(0x18, 4));
            var facesOffset = RoomCollision.HeaderSize + (int)bvhSize + RoomCollision.BvhHeaderSize;
            var verticesOffset = facesOffset + (int)faceCount * RoomCollision.FaceStride;

            foreach (var badFloat in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                var badBytes = BitConverter.GetBytes(badFloat);

                // Non-finite vertex coordinate
                var badVert = (byte[])valid.Clone();
                badBytes.CopyTo(badVert, verticesOffset);
                Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badVert));

                // Non-finite face normal
                var badNormal = (byte[])valid.Clone();
                badBytes.CopyTo(badNormal, facesOffset);
                Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badNormal));

                // Non-finite header bounds
                var badHeader = (byte[])valid.Clone();
                badBytes.CopyTo(badHeader, 0x30);
                Assert.Throws<InvalidDataException>(() => RoomCollision.FromSbc(badHeader));
            }
        }

        [Fact]
        public void BuildWalkGrid_RejectsOversizedGrid()
        {
            foreach (var hugeCoord in new[] { 1e6f, 1e30f })
            {
                var builder = new SyntheticSbcBuilder();
                builder.AddHorizontalQuad(0, 0, hugeCoord, 200f, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
                var col = RoomCollision.FromSbc(builder.Build());
                Assert.Throws<InvalidDataException>(() => col.BuildWalkGrid());
            }

            var smallBuilder = new SyntheticSbcBuilder();
            smallBuilder.AddHorizontalQuad(0, 0, 100, 100, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
            var smallCol = RoomCollision.FromSbc(smallBuilder.Build());
            Assert.Throws<ArgumentOutOfRangeException>(() => smallCol.BuildWalkGrid(cellSize: float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => smallCol.BuildWalkGrid(cellSize: float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => smallCol.BuildWalkGrid(playerRadius: float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => smallCol.BuildWalkGrid(playerRadius: float.PositiveInfinity));
        }

        [Fact]
        public void GetWallSegments_Deduplicates2DSegments()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 200, 200, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
            // Two vertically stacked walls on the exact same XZ segment & normal intersecting [10..55]
            builder.AddVerticalWall(50, 50, 150, 50, 0f, 30f, RoomCollision.PrimaryWallMask);
            builder.AddVerticalWall(50, 50, 150, 50, 30f, 100f, RoomCollision.EnemyWallMask);

            var col = RoomCollision.FromSbc(builder.Build());
            Assert.Single(col.GetWallSegments(0f, RoomCollision.PrimaryWallMask));
            Assert.Single(col.GetWallSegments(0f, RoomCollision.DefaultWallMask));
        }

        [Fact]
        public void MeasureClearance_MatchesExpectedDiskRadius()
        {
            var builder = new SyntheticSbcBuilder();
            builder.AddHorizontalQuad(0, 0, 300, 300, 0f, RoomCollision.PrimaryWallMask, facingUp: true);
            builder.AddRoomBoundaryBox(0, 0, 300, 300, 0f, 250f, RoomCollision.PrimaryWallMask);

            var col = RoomCollision.FromSbc(builder.Build());
            Assert.Equal(150f, col.MeasureClearance(new Vector3(150, 0, 150)));
            Assert.Equal(0f, col.MeasureClearance(new Vector3(-50, 0, 150)));
        }
    }
}
