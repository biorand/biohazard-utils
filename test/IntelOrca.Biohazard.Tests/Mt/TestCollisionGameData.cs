using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.Collision;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestCollisionGameData
    {
        private readonly ITestOutputHelper _output;

        public TestCollisionGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string NativePcDirectory =>
            Path.Combine(Re0FactAttribute.GameDirectory, "nativePC");

        private static string SceneArcDirectory =>
            Path.Combine(NativePcDirectory, "arc", "scene");

        private static string LooseScrDirectory =>
            Path.Combine(NativePcDirectory, "scene", "scr");

        private static RoomCollision LoadFromSceneArc(string room)
        {
            var path = Path.Combine(NativePcDirectory, RoomCollision.GetSceneArcRelativePath(room));
            return RoomCollision.FromSceneArc(new ArcFile(path), room);
        }

        private static int CountPopulatedBits(byte[] bitmap)
        {
            var count = 0;
            for (var i = 0; i < bitmap.Length; i++)
            {
                var b = bitmap[i];
                while (b != 0)
                {
                    count += b & 1;
                    b >>= 1;
                }
            }
            return count;
        }

        /// <summary>
        /// Every rCollision (.sbc) entry across all 220 scene ARCs and all 329 loose scene/scr/*.sbc
        /// files parses cleanly, and loose files match ARC contents byte-for-byte.
        /// </summary>
        [Re0Fact]
        public void ParseAllSbcFiles_InSceneArcsAndLooseDirectory()
        {
            Assert.True(ArcResourceTypes.TryGetHash("sbc", out var sbcHash));

            var arcFiles = Directory.GetFiles(SceneArcDirectory, "*.arc").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.Equal(220, arcFiles.Length);

            var arcSbcByName = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var arcActorCount = 0;
            var arcEffectCount = 0;

            foreach (var arcPath in arcFiles)
            {
                var arc = new ArcFile(arcPath);
                for (var i = 0; i < arc.Count; i++)
                {
                    if (arc[i].TypeHash != sbcHash)
                        continue;

                    var raw = arc.GetFileData(i).ToArray();
                    var col = RoomCollision.FromSbc(raw);
                    Assert.Equal((ushort)1, col.ObjectCount);
                    Assert.True(col.BvhNodeCount > 0, $"{arc[i].Path} has zero BVH nodes.");
                    Assert.True(col.Vertices.Count > 0, $"{arc[i].Path} has no vertices.");
                    Assert.True(col.Faces.Count > 0, $"{arc[i].Path} has no faces.");
                    Assert.True(col.Layers.Count > 0, $"{arc[i].Path} has no layers.");
                    Assert.True(col.Bounds.Max.X >= col.Bounds.Min.X);
                    Assert.True(col.Bounds.Max.Z >= col.Bounds.Min.Z);

                    var fileName = Path.GetFileName(arc[i].Path.Replace('\\', Path.DirectorySeparatorChar)) + ".sbc";
                    if (fileName.EndsWith("a.sbc", StringComparison.OrdinalIgnoreCase))
                        arcActorCount++;
                    else if (fileName.EndsWith("e.sbc", StringComparison.OrdinalIgnoreCase))
                        arcEffectCount++;
                    else
                        Assert.Fail($"Unexpected .sbc entry suffix: {arc[i].Path}");

                    arcSbcByName[fileName] = raw;
                }
            }

            Assert.Equal(159, arcActorCount);
            Assert.Equal(158, arcEffectCount);
            Assert.Equal(317, arcSbcByName.Count);

            var looseFiles = Directory.GetFiles(LooseScrDirectory, "*.sbc").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.Equal(329, looseFiles.Length);

            var looseActorCount = 0;
            var looseEffectCount = 0;
            foreach (var loosePath in looseFiles)
            {
                var name = Path.GetFileName(loosePath);
                var raw = File.ReadAllBytes(loosePath);
                var col = RoomCollision.FromSbc(raw);
                Assert.Equal((ushort)1, col.ObjectCount);
                Assert.True(col.BvhNodeCount > 0);
                Assert.True(col.Faces.Count > 0);

                if (name.EndsWith("a.sbc", StringComparison.OrdinalIgnoreCase))
                    looseActorCount++;
                else if (name.EndsWith("e.sbc", StringComparison.OrdinalIgnoreCase))
                    looseEffectCount++;
                else
                    Assert.Fail($"Unexpected loose .sbc file: {name}");

                if (arcSbcByName.TryGetValue(name, out var arcBytes))
                    Assert.True(raw.AsSpan().SequenceEqual(arcBytes), $"Loose {name} differs from scene ARC entry.");
            }

            Assert.Equal(166, looseActorCount);
            Assert.Equal(163, looseEffectCount);
            _output.WriteLine($"Parsed {arcSbcByName.Count} ARC .sbc entries and {looseFiles.Length} loose .sbc files.");
        }

        /// <summary>
        /// Sweeps every *a.sbc actor movement mesh, exports floor levels and wall groups, and builds
        /// deterministic 2D walk grids at both provisional radius 30 and 35.
        /// </summary>
        [Re0Fact]
        public void WalkGrid_AllActorSbcRooms_SucceedsAndIsDeterministic()
        {
            var actorFiles = Directory.GetFiles(LooseScrDirectory, "*a.sbc")
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(166, actorFiles.Length);

            var totalWalkable30 = 0;
            var totalWalkable35 = 0;
            foreach (var path in actorFiles)
            {
                var name = Path.GetFileName(path);
                var col = RoomCollision.FromFile(path);

                var floors = col.GetFloorLevels();
                var walls = col.GetWallGroups();
                Assert.True(floors.Count > 0, $"{name} has no floor levels.");
                Assert.True(walls.Count > 0, $"{name} has no wall groups.");

                var grid30 = col.BuildWalkGrid(RoomCollision.DefaultCellSize, 30f);
                var grid35 = col.BuildWalkGrid(RoomCollision.DefaultCellSize, 35f);
                Assert.Equal(floors.Count, grid30.Levels.Count);
                Assert.True(grid30.Width > 0 && grid30.Depth > 0, $"{name} grid dimensions invalid.");

                var roomWalkable30 = 0;
                var roomWalkable35 = 0;
                for (var i = 0; i < grid30.Levels.Count; i++)
                {
                    var lvl30 = grid30.Levels[i];
                    var lvl35 = grid35.Levels[i];
                    roomWalkable30 += lvl30.WalkableCellCount;
                    roomWalkable35 += lvl35.WalkableCellCount;

                    var decoded = WalkGridLevel.DecodeBitmap(lvl30.WalkableBase64);
                    Assert.Equal(lvl30.WalkableCellCount, CountPopulatedBits(decoded));

                    for (var z = 0; z < lvl30.Depth; z++)
                    {
                        for (var x = 0; x < lvl30.Width; x++)
                        {
                            var walkable = lvl30.IsWalkable(x, z);
                            Assert.Equal(walkable, WalkGridLevel.ReadBit(decoded, lvl30.Width, x, z));
                            Assert.Equal(walkable, lvl30.TryGetHeight(x, z, out _));
                            if (lvl35.IsWalkable(x, z))
                                Assert.True(walkable, $"{name} level {i} cell ({x},{z}) walkable at r=35 but not r=30.");
                        }
                    }
                }

                Assert.True(roomWalkable30 > 0, $"{name} has 0 walkable cells at radius 30.");
                Assert.True(roomWalkable35 > 0, $"{name} has 0 walkable cells at radius 35.");
                totalWalkable30 += roomWalkable30;
                totalWalkable35 += roomWalkable35;
            }

            // Determinism check across repeated builds on representative multi-floor / train rooms
            foreach (var room in new[] { "tr05", "tr08", "sh00", "sh0e", "sh09", "bt02" })
            {
                var col = LoadFromSceneArc(room);
                var a = col.BuildWalkGrid();
                var b = col.BuildWalkGrid();
                Assert.Equal(a.Levels.Count, b.Levels.Count);
                for (var i = 0; i < a.Levels.Count; i++)
                    Assert.Equal(a.Levels[i].WalkableBase64, b.Levels[i].WalkableBase64);
            }

            _output.WriteLine($"Swept {actorFiles.Length} rooms: {totalWalkable30} walkable cells (r=30), {totalWalkable35} (r=35).");
        }

        /// <summary>
        /// Checks representative Train rooms, multi-floor rooms (Main Hall, Clock Tower, Courtyard,
        /// Turntable), and #82 pl05 clearance parity against shipped game collision meshes.
        /// </summary>
        [Re0Fact]
        public void MultiFloorAndTrainRooms_ExpectedLevelsAndWalkability()
        {
            // tr05: ground floor Y=0, ceiling present, interior bed obstacle blocked on ground grid
            var tr05 = LoadFromSceneArc("tr05");
            var tr05Levels = tr05.GetFloorLevels();
            Assert.Contains(tr05Levels, l => Math.Abs(l.Y) < 1f);
            Assert.True(tr05.GetCeilings().Count > 0);
            var tr05Grid = tr05.BuildWalkGrid();
            var tr05Ground = tr05Grid.Levels.Single(l => Math.Abs(l.Y) < 1f);
            Assert.True(tr05Ground.WalkableCellCount > 0);
            Assert.True(tr05Grid.TryWorldToCell(50f, 45f, out var bedX, out var bedZ));
            Assert.False(tr05Ground.IsWalkable(bedX, bedZ)); // inside bed box [5..140, 15..80]

            // tr08: train kitchen with 75-unit wide stairs (mask 0x2); lower stair walkable at r=30,
            // upper blocker wall at X=225 (Y=120..165) blocks the stair cells around X=212.5..237.5.
            var tr08 = LoadFromSceneArc("tr08");
            var tr08Levels = tr08.GetFloorLevels();
            var tr08GroundMeta = tr08Levels.Single(l => Math.Abs(l.Y) < 1f);
            Assert.True(tr08GroundMeta.HasStairs);
            var tr08Grid = tr08.BuildWalkGrid(RoomCollision.DefaultCellSize, 30f);
            var tr08Ground = tr08Grid.Levels[tr08GroundMeta.Level];
            Assert.True(tr08Grid.TryWorldToCell(135f, 57.5f, out var stLowX, out var stLowZ));
            Assert.True(tr08Ground.IsWalkable(stLowX, stLowZ));
            Assert.True(tr08Grid.TryWorldToCell(237.5f, 62.5f, out var stBlockedX, out var stBlockedZ));
            Assert.False(tr08Ground.IsWalkable(stBlockedX, stBlockedZ));

            // Other train rooms with stairs
            foreach (var trainRoom in new[] { "tr06", "tr0c", "tr0f" })
            {
                var col = LoadFromSceneArc(trainRoom);
                Assert.Contains(col.GetFloorLevels(), l => l.HasStairs);
                Assert.Contains(col.BuildWalkGrid().Levels, l => l.WalkableCellCount > 0);
            }

            // Multi-floor rooms: sh00 (0, 150, 350), sh0e (0, 300), sh09 (-635, 0, 700), bt02 (0, 4000, 4300)
            AssertMultiFloorWalkable("sh00", 0f, 150f, 350f);
            AssertMultiFloorWalkable("sh0e", 0f, 300f);
            AssertMultiFloorWalkable("sh09", -635f, 0f, 700f);
            AssertMultiFloorWalkable("bt02", 0f, 4000f, 4300f);

            // pl05 billiard-table and #88 tight-spot clearance parity, plus GetWallSegments 2D dedup parity
            var pl05 = LoadFromSceneArc("pl05");
            Assert.Equal(40f, pl05.MeasureClearance(new Vector3(573f, 0f, 425f)));
            Assert.True(pl05.MeasureClearance(new Vector3(481f, 0f, 146f)) >= 85f);

            var pl03 = LoadFromSceneArc("pl03");
            Assert.Equal(0f, pl03.MeasureClearance(new Vector3(624f, 0f, 678f)));

            var sh14 = LoadFromSceneArc("sh14");
            Assert.Equal(66.5f, sh14.MeasureClearance(new Vector3(707f, 0f, 423f)));

            var sh19 = LoadFromSceneArc("sh19");
            Assert.Equal(68.5f, sh19.MeasureClearance(new Vector3(747f, 0f, 197f)));

            var sh05 = LoadFromSceneArc("sh05");
            Assert.Equal(37.5f, sh05.MeasureClearance(new Vector3(200f, 0f, 80f)));
            Assert.Equal(96, sh05.GetWallSegments(0f, RoomCollision.DefaultWallMask).Count);
        }

        private static void AssertMultiFloorWalkable(string room, params float[] expectedYs)
        {
            var col = LoadFromSceneArc(room);
            var grid = col.BuildWalkGrid();
            foreach (var y in expectedYs)
            {
                var level = grid.Levels.FirstOrDefault(l => Math.Abs(l.Y - y) < 10f);
                Assert.NotNull(level);
                Assert.True(level.WalkableCellCount > 0, $"{room} floor at Y={y} has 0 walkable cells.");
            }
        }
    }
}
