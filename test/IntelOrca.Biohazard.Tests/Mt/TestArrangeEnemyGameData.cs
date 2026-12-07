using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.Arrange;
using IntelOrca.Biohazard.Mt.EventScript;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArrangeEnemyGameData
    {
        private const ushort RoomTr06 = 0x06;
        private const ushort RoomDm00 = 0x56;

        private readonly ITestOutputHelper _output;

        public TestArrangeEnemyGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string NativePcDirectory =>
            Path.Combine(Re0FactAttribute.GameDirectory, "nativePC");

        private static ArcFile ReadLocTblArc()
        {
            var path = Path.Combine(NativePcDirectory, LocTbl.ArcPath.Replace('\\', Path.DirectorySeparatorChar));
            return new ArcFile(path);
        }

        private static ArrangeFile ReadTable(ArcFile arc, string path)
        {
            return new ArrangeFile(arc.GetFileData(LocTbl.WithExtension(path)));
        }

        private static ArrangeBuilderEntry CloneEnemyViaTypedProperties(ArrangeBuilderEntry source)
        {
            return new ArrangeBuilderEntry
            {
                EntityType = source.EntityType,
                EnemySubId = source.EnemySubId,
                EnemyFlag = source.EnemyFlag,
                ActFlag = source.ActFlag,
                DisplayFlag = source.DisplayFlag,
                EnemyState = source.EnemyState,
                EnemyParam = source.EnemyParam,
                Position = source.Position,
                Rotation = source.Rotation,
            };
        }

        /// <summary>
        /// All 345 enemy spawns across 76 rooms in Easy, Normal, and Hard are byte-identical, pass
        /// HP-tier bounds and metadata checks, and round-trip byte-for-byte through typed enemy fields.
        /// </summary>
        [Re0Fact]
        public void RoundTrip_CampaignEnemySpawns_EasyNormalHard()
        {
            var arc = ReadLocTblArc();
            byte[][] baselineEnemies = null;

            foreach (var tablePath in LocTbl.Campaign)
            {
                var raw = arc.GetFileData(LocTbl.WithExtension(tablePath));
                var file = new ArrangeFile(raw);
                var enemies = file.Rooms
                    .SelectMany(r => r.Entries.Where(e => e.IsEnemy).Select(e => (r.RoomId, Entry: e)))
                    .ToArray();

                Assert.Equal(345, enemies.Length);
                Assert.Equal(76, file.Rooms.Count(r => r.Entries.Any(e => e.IsEnemy)));

                var currentBytes = enemies.Select(x => x.Entry.Data.ToArray()).ToArray();
                if (baselineEnemies == null)
                {
                    baselineEnemies = currentBytes;
                }
                else
                {
                    Assert.Equal(baselineEnemies.Length, currentBytes.Length);
                    for (var i = 0; i < currentBytes.Length; i++)
                        Assert.True(baselineEnemies[i].AsSpan().SequenceEqual(currentBytes[i]), $"{tablePath} enemy {i} differs from Easy.");
                }

                foreach (var (roomId, enemy) in enemies)
                {
                    Assert.Equal(0, enemy.EnemySubId);
                    var info = ArrangeEnemyInfo.Find(enemy.EntityType);
                    Assert.NotNull(info);
                    Assert.True(info!.IsPlaceable);
                    Assert.True(info.HasModel);
                    Assert.True(enemy.EnemyHpTier < info.HpTierCount,
                        $"{tablePath} room 0x{roomId:X2} enemy 0x{enemy.EntityType:X2} has param {enemy.EnemyHpTier} >= {info.HpTierCount}.");
                }

                // Rebuild using typed enemy accessors and verify exact byte-for-byte match
                var builder = file.ToBuilder();
                foreach (var room in builder.Rooms)
                {
                    for (var i = 0; i < room.Entries.Count; i++)
                    {
                        if (room.Entries[i].IsEnemy)
                            room.Entries[i] = CloneEnemyViaTypedProperties(room.Entries[i]);
                    }
                }
                Assert.True(raw.Span.SequenceEqual(builder.ToArrangeFile().Data.Span), $"{tablePath} differs after typed enemy rebuild.");
            }
        }

        /// <summary>
        /// All 5 Leech Hunter variants (128 enemy spawns across 36 rooms, 17 distinct types) have
        /// byte-identical enemy records and round-trip byte-for-byte through typed enemy fields.
        /// </summary>
        [Re0Fact]
        public void RoundTrip_LeechHunterEnemySpawns()
        {
            var arc = ReadLocTblArc();
            byte[][] baselineEnemies = null;

            for (var variant = 0; variant < LocTbl.LeechHunterVariantCount; variant++)
            {
                var tablePath = LocTbl.GetLeechHunter(variant);
                var raw = arc.GetFileData(LocTbl.WithExtension(tablePath));
                var file = new ArrangeFile(raw);
                var enemies = file.Rooms
                    .SelectMany(r => r.Entries.Where(e => e.IsEnemy).Select(e => (r.RoomId, Entry: e)))
                    .ToArray();

                Assert.Equal(128, enemies.Length);
                Assert.Equal(36, file.Rooms.Count(r => r.Entries.Any(e => e.IsEnemy)));
                Assert.Equal(17, enemies.Select(x => x.Entry.EntityType).Distinct().Count());

                var currentBytes = enemies.Select(x => x.Entry.Data.ToArray()).ToArray();
                if (baselineEnemies == null)
                {
                    baselineEnemies = currentBytes;
                }
                else
                {
                    Assert.Equal(baselineEnemies.Length, currentBytes.Length);
                    for (var i = 0; i < currentBytes.Length; i++)
                        Assert.True(baselineEnemies[i].AsSpan().SequenceEqual(currentBytes[i]), $"{tablePath} enemy {i} differs from variant 0.");
                }

                foreach (var (_, enemy) in enemies)
                {
                    Assert.Equal(0, enemy.EnemySubId);
                    var info = ArrangeEnemyInfo.Find(enemy.EntityType);
                    Assert.NotNull(info);
                    Assert.True(info!.IsPlaceable);
                    Assert.True(info.HasModel);
                }

                var builder = file.ToBuilder();
                foreach (var room in builder.Rooms)
                {
                    for (var i = 0; i < room.Entries.Count; i++)
                    {
                        if (room.Entries[i].IsEnemy)
                            room.Entries[i] = CloneEnemyViaTypedProperties(room.Entries[i]);
                    }
                }
                Assert.True(raw.Span.SequenceEqual(builder.ToArrangeFile().Data.Span), $"{tablePath} differs after typed enemy rebuild.");
            }
        }

        /// <summary>
        /// Every placeable enemy's emXX archive is self-contained (bundles .mod, .lmt, and .epv) and
        /// has a matching SE bank archive on disk, whereas 0x3E (em3e.arc) contains zero .mod files.
        /// </summary>
        [Re0Fact]
        public void VerifyGameAssets_AllPlaceableEnemiesHaveSelfContainedArcsAndSeBanks()
        {
            var modHash = ArcResourceTypes.GetHash("mod");
            var lmtHash = ArcResourceTypes.GetHash("lmt");
            var epvHash = ArcResourceTypes.GetHash("epv");

            foreach (var info in ArrangeEnemyInfo.Placeable)
            {
                Assert.NotNull(info.ArcPath);
                var emPath = Path.Combine(NativePcDirectory, info.ArcPath!.Replace('\\', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(emPath), $"Missing enemy arc: {emPath}");

                var emArc = new ArcFile(emPath);
                Assert.Contains(emArc.Entries, e => e.TypeHash == modHash);
                Assert.Contains(emArc.Entries, e => e.TypeHash == lmtHash);
                Assert.Contains(emArc.Entries, e => e.TypeHash == epvHash);

                Assert.NotNull(info.SeArcPath);
                var sePath = Path.Combine(NativePcDirectory, info.SeArcPath!.Replace('\\', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(sePath), $"Missing SE arc: {sePath}");
            }

            var helper3e = ArrangeEnemyInfo.Get(ArrangeEntityType.CenturionHelper);
            Assert.NotNull(helper3e.ArcPath);
            var helper3ePath = Path.Combine(NativePcDirectory, helper3e.ArcPath!.Replace('\\', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(helper3ePath));
            var helper3eArc = new ArcFile(helper3ePath);
            Assert.DoesNotContain(helper3eArc.Entries, e => e.TypeHash == modHash);

            _output.WriteLine($"Verified {ArrangeEnemyInfo.Placeable.Count} placeable enemy arcs, SE banks, and em3e no-model archive.");
        }

        /// <summary>
        /// Swaps tr06's three initial zombies to Cerberus (0x2A), dm00's first ceiling GiantSpider to
        /// ZombieVestTwoStraps (0x16) with explicit <c>floorY: 0</c>, and dm00's second GiantSpider
        /// without <c>floorY</c> (preserving Y = 295) via <see cref="ArrangeBuilderEntry.SetEnemyType"/>,
        /// repacks <c>loctbl.arc</c>, and verifies that only the intended bytes change.
        /// </summary>
        [Re0Fact]
        public void SwapEnemy_MutatesOnlyIntendedBytesInLocTblArc()
        {
            var arc = ReadLocTblArc();
            var tablePath = LocTbl.WithExtension(LocTbl.Normal);
            var beforeBytes = arc.GetFileData(tablePath).ToArray();
            var beforeFile = new ArrangeFile(beforeBytes);

            var builder = beforeFile.ToBuilder();
            var tr06 = builder.FindRoom(RoomTr06)!;
            tr06.Entries[0].SetEnemyType(ArrangeEntityType.Cerberus);
            tr06.Entries[1].SetEnemyType(ArrangeEntityType.Cerberus);
            tr06.Entries[2].SetEnemyType(ArrangeEntityType.Cerberus);

            var dm00 = builder.FindRoom(RoomDm00)!;
            dm00.Entries[0].SetEnemyType(ArrangeEntityType.ZombieVestTwoStraps, floorY: 0f);
            dm00.Entries[1].SetEnemyType(ArrangeEntityType.ZombieVestTwoStraps);

            var arcBuilder = arc.ToBuilder();
            arcBuilder.Replace(tablePath, builder.ToArrangeFile().Data);
            var outputPath = Path.Combine(Path.GetTempPath(), $"loctbl-enemy-{Guid.NewGuid():N}.arc");
            try
            {
                File.WriteAllBytes(outputPath, arcBuilder.ToArcFile().Data.ToArray());

                var patchedArc = new ArcFile(outputPath);
                Assert.Equal(arc.Count, patchedArc.Count);
                for (var i = 0; i < arc.Count; i++)
                {
                    Assert.Equal(arc[i].FullPath, patchedArc[i].FullPath);
                    if (arc[i].FullPath != tablePath)
                        Assert.True(arc.GetCompressedData(i).Span.SequenceEqual(patchedArc.GetCompressedData(i).Span));
                }

                var afterBytes = patchedArc.GetFileData(tablePath).ToArray();
                var afterFile = new ArrangeFile(afterBytes);

                var tr06Room = beforeFile[beforeFile.IndexOfRoom(RoomTr06)];
                Assert.Equal(0x0324, tr06Room.Offset);
                var e0Off = tr06Room.Offset + ArrangeFile.RoomHeaderSize + 0 * ArrangeEntry.Size;
                var e1Off = tr06Room.Offset + ArrangeFile.RoomHeaderSize + 1 * ArrangeEntry.Size;
                var e2Off = tr06Room.Offset + ArrangeFile.RoomHeaderSize + 2 * ArrangeEntry.Size;
                Assert.Equal(0x0328, e0Off);
                Assert.Equal(0x0348, e1Off);
                Assert.Equal(0x0368, e2Off);

                var dm00Room = beforeFile[beforeFile.IndexOfRoom(RoomDm00)];
                var dm0Off = dm00Room.Offset + ArrangeFile.RoomHeaderSize + 0 * ArrangeEntry.Size;
                var dm1Off = dm00Room.Offset + ArrangeFile.RoomHeaderSize + 1 * ArrangeEntry.Size;

                var expectedChanged = new HashSet<int>
                {
                    e0Off + 0, e0Off + 5, e0Off + 6,
                    e1Off + 0, e1Off + 5, e1Off + 6,
                    e2Off + 0, e2Off + 5, e2Off + 6,
                    dm0Off + 0, dm0Off + 5,
                    dm1Off + 0, dm1Off + 5,
                };
                for (var b = 0x0C; b < 0x10; b++)
                {
                    if (beforeBytes[dm0Off + b] != afterBytes[dm0Off + b])
                        expectedChanged.Add(dm0Off + b);
                }

                var actualChanged = new HashSet<int>(
                    Enumerable.Range(0, beforeBytes.Length).Where(i => beforeBytes[i] != afterBytes[i]));
                Assert.Equal(expectedChanged.OrderBy(x => x), actualChanged.OrderBy(x => x));

                // Verify semantic values after reload
                var afterTr06 = afterFile.GetEntries(RoomTr06);
                for (var i = 0; i < 3; i++)
                {
                    Assert.Equal(ArrangeEntityType.Cerberus, afterTr06[i].EntityType);
                    Assert.Equal(0, afterTr06[i].EnemyState);
                    Assert.Equal(0, afterTr06[i].EnemyParam);
                    Assert.Equal(tr06Room.Entries[i].EnemyFlag, afterTr06[i].EnemyFlag);
                    Assert.Equal(tr06Room.Entries[i].Position, afterTr06[i].Position);
                    Assert.Equal(tr06Room.Entries[i].Rotation, afterTr06[i].Rotation);
                }

                var afterDm00 = afterFile.GetEntries(RoomDm00);
                Assert.Equal(ArrangeEntityType.ZombieVestTwoStraps, afterDm00[0].EntityType);
                Assert.Equal(0, afterDm00[0].EnemyState);
                Assert.Equal(0, afterDm00[0].EnemyParam);
                Assert.Equal(0f, afterDm00[0].Position.Y);

                Assert.Equal(ArrangeEntityType.ZombieVestTwoStraps, afterDm00[1].EntityType);
                Assert.Equal(0, afterDm00[1].EnemyState);
                Assert.Equal(0, afterDm00[1].EnemyParam);
                Assert.Equal(295f, afterDm00[1].Position.Y);
            }
            finally
            {
                File.Delete(outputPath);
            }
        }

        /// <summary>
        /// Scans all 218 <c>.bes2</c> scripts in <c>nativePC/arc/scene/*.arc</c> for opcode
        /// <c>0x0B2</c> (<see cref="EventScriptOpcode.EnemyDeathTypeAll"/>) and confirms an exact
        /// 14-room match with <see cref="ArrangeEnemyInfo.EnemyDeathTypeAllRooms"/> as well as
        /// matching canonical <c>loctbl0100</c> enemy records.
        /// </summary>
        [Re0Fact]
        public void VerifyEnemyDeathTypeAllRooms_MatchShippedTables()
        {
            var normal = ReadTable(ReadLocTblArc(), LocTbl.Normal);
            foreach (var check in ArrangeEnemyInfo.EnemyDeathTypeAllRooms)
            {
                var entries = normal.GetEntries(check.CanonicalRoomId);
                Assert.NotEmpty(entries);
                Assert.Contains(entries, e => e.IsEnemy && check.Matches(e.EntityType, e.EnemySubId));
            }

            Assert.True(ArcResourceTypes.TryGetHash("bes2", out var bes2Hash));
            var sceneDirectory = Path.Combine(NativePcDirectory, "arc", "scene");
            var arcFiles = Directory.GetFiles(sceneDirectory, "*.arc").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.NotEmpty(arcFiles);

            var bes2Count = 0;
            var foundByRoom = new Dictionary<string, HashSet<(byte Type, byte SubId)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var arcPath in arcFiles)
            {
                var arc = new ArcFile(arcPath);
                var roomCode = Path.GetFileNameWithoutExtension(arcPath).ToLowerInvariant();
                for (var i = 0; i < arc.Count; i++)
                {
                    if (arc[i].TypeHash != bes2Hash)
                        continue;

                    bes2Count++;
                    var script = new EventScriptFile(arc.GetFileData(i));
                    foreach (var insn in script.Instructions)
                    {
                        if (insn.Opcode != EventScriptOpcode.EnemyDeathTypeAll)
                            continue;

                        if (!foundByRoom.TryGetValue(roomCode, out var checks))
                        {
                            checks = new HashSet<(byte Type, byte SubId)>();
                            foundByRoom.Add(roomCode, checks);
                        }
                        checks.Add((insn.GetByte(0), insn.GetByte(1)));
                    }
                }
            }

            Assert.Equal(218, bes2Count);

            var expectedByRoom = new Dictionary<string, HashSet<(byte Type, byte SubId)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var check in ArrangeEnemyInfo.EnemyDeathTypeAllRooms)
            {
                var set = new HashSet<(byte Type, byte SubId)>();
                foreach (var type in check.EnemyTypes)
                    set.Add((type, check.SubId));
                expectedByRoom.Add(check.RoomCode.ToLowerInvariant(), set);
            }

            Assert.Equal(14, expectedByRoom.Count);
            Assert.Equal(
                expectedByRoom.Keys.OrderBy(x => x, StringComparer.Ordinal),
                foundByRoom.Keys.OrderBy(x => x, StringComparer.Ordinal));
            foreach (var kvp in expectedByRoom)
            {
                Assert.Equal(
                    kvp.Value.OrderBy(x => x.Type).ThenBy(x => x.SubId),
                    foundByRoom[kvp.Key].OrderBy(x => x.Type).ThenBy(x => x.SubId));
            }
        }

        /// <summary>
        /// Scans all 218 <c>.bes2</c> scripts in <c>nativePC/arc/scene/*.arc</c> for
        /// <c>EnemyDeathTypeAll</c> opcode <c>0x0B2</c>, <c>cond = 25</c> triggers, and enemy
        /// <c>ObjPosSetOff</c> (<c>0x0F1</c>) / <c>ObjPosSet</c> (<c>0x0D4</c>) instructions, verifying
        /// an exact 22-room match against <see cref="ArrangeEnemyInfo.ScriptChecks"/> and
        /// canonical <c>loctbl0100</c> enemy records.
        /// </summary>
        [Re0Fact]
        public void VerifyEnemyScriptChecks_MatchShippedBes2Corpus()
        {
            var normal = ReadTable(ReadLocTblArc(), LocTbl.Normal);
            foreach (var check in ArrangeEnemyInfo.ScriptChecks)
            {
                var entries = normal.GetEntries(check.CanonicalRoomId);
                Assert.NotEmpty(entries);
                Assert.Contains(entries, e => e.IsEnemy && check.Matches(e.EntityType, e.EnemySubId));
            }

            Assert.True(ArcResourceTypes.TryGetHash("bes2", out var bes2Hash));
            var sceneDirectory = Path.Combine(NativePcDirectory, "arc", "scene");
            var arcFiles = Directory.GetFiles(sceneDirectory, "*.arc").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.NotEmpty(arcFiles);

            var bes2Count = 0;
            var cond25Count = 0;
            var enemyObjPosSetOffCount = 0;
            var foundByRoom = new Dictionary<string, (HashSet<(byte Type, byte SubId)> Targets, ArrangeEnemyScriptCheckKind Kinds)>(StringComparer.OrdinalIgnoreCase);

            void Record(string room, byte type, byte subId, ArrangeEnemyScriptCheckKind kind)
            {
                if (!foundByRoom.TryGetValue(room, out var state))
                {
                    state = (new HashSet<(byte Type, byte SubId)>(), ArrangeEnemyScriptCheckKind.None);
                    foundByRoom.Add(room, state);
                }
                state.Targets.Add((type, subId));
                foundByRoom[room] = (state.Targets, state.Kinds | kind);
            }

            foreach (var arcPath in arcFiles)
            {
                var arc = new ArcFile(arcPath);
                var roomCode = Path.GetFileNameWithoutExtension(arcPath).ToLowerInvariant();
                for (var i = 0; i < arc.Count; i++)
                {
                    if (arc[i].TypeHash != bes2Hash)
                        continue;

                    bes2Count++;
                    var script = new EventScriptFile(arc.GetFileData(i));

                    for (var t = 0; t < script.Triggers.Count; t++)
                    {
                        var trigger = script.Triggers[t];
                        if (trigger.ConditionType != EventScriptConditionType.EnemyDeathTypeAll)
                            continue;

                        cond25Count++;
                        Assert.False(trigger.IsDisabled, $"{roomCode} T{t:D2} cond=25 trigger is disabled.");
                        Assert.True(trigger.Param1 <= byte.MaxValue, $"{roomCode} T{t:D2} cond=25 p1={trigger.Param1} exceeds byte.");
                        Assert.True(trigger.Param2 <= byte.MaxValue, $"{roomCode} T{t:D2} cond=25 p2={trigger.Param2} exceeds byte.");
                        Record(roomCode, (byte)trigger.Param1, (byte)trigger.Param2, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger);
                    }

                    foreach (var insn in script.Instructions)
                    {
                        if (insn.Opcode == EventScriptOpcode.EnemyDeathTypeAll)
                        {
                            Record(roomCode, insn.GetByte(0), insn.GetByte(1), ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode);
                        }
                        else if (insn.Opcode == EventScriptOpcode.ObjPosSetOff)
                        {
                            var type = insn.GetUInt16(0);
                            var subId = insn.GetUInt16(1);
                            Assert.True(type <= byte.MaxValue && subId <= byte.MaxValue,
                                $"{roomCode} ObjPosSetOff at 0x{insn.Offset:X4} has out-of-range type={type}, subId={subId}.");
                            var byteType = (byte)type;
                            if (ArrangeEntityType.IsEnemy(byteType) || ArrangeEntityType.IsInternalEnemy(byteType))
                            {
                                enemyObjPosSetOffCount++;
                                Record(roomCode, byteType, (byte)subId, ArrangeEnemyScriptCheckKind.ObjPosSetOffOpcode);
                            }
                            else
                            {
                                Assert.Equal(ArrangeEntityType.Obstacle, byteType);
                            }
                        }
                        else if (insn.Opcode == EventScriptOpcode.ObjPosSet)
                        {
                            var type = insn.GetUInt16(0);
                            Assert.True(type <= byte.MaxValue,
                                $"{roomCode} ObjPosSet at 0x{insn.Offset:X4} has out-of-range type={type}.");
                            var byteType = (byte)type;
                            Assert.False(ArrangeEntityType.IsEnemy(byteType) || ArrangeEntityType.IsInternalEnemy(byteType),
                                $"{roomCode} ObjPosSet at 0x{insn.Offset:X4} unexpectedly targets enemy 0x{byteType:X2}.");
                            Assert.Equal(ArrangeEntityType.Obstacle, byteType);
                        }
                    }
                }
            }

            Assert.Equal(218, bes2Count);
            Assert.Equal(18, cond25Count);
            Assert.Equal(4, enemyObjPosSetOffCount);

            var expectedByRoom = new Dictionary<string, (HashSet<(byte Type, byte SubId)> Targets, ArrangeEnemyScriptCheckKind Kinds)>(StringComparer.OrdinalIgnoreCase);
            foreach (var check in ArrangeEnemyInfo.ScriptChecks)
            {
                var set = new HashSet<(byte Type, byte SubId)>();
                foreach (var type in check.EnemyTypes)
                    set.Add((type, check.SubId));
                expectedByRoom.Add(check.RoomCode.ToLowerInvariant(), (set, check.Kinds));
            }

            Assert.Equal(22, expectedByRoom.Count);
            Assert.Equal(
                expectedByRoom.Keys.OrderBy(x => x, StringComparer.Ordinal),
                foundByRoom.Keys.OrderBy(x => x, StringComparer.Ordinal));
            foreach (var kvp in expectedByRoom)
            {
                var actual = foundByRoom[kvp.Key];
                Assert.Equal(kvp.Value.Kinds, actual.Kinds);
                Assert.Equal(
                    kvp.Value.Targets.OrderBy(x => x.Type).ThenBy(x => x.SubId),
                    actual.Targets.OrderBy(x => x.Type).ThenBy(x => x.SubId));
            }

            Assert.Equal(
                expectedByRoom.Where(x => (x.Value.Kinds & ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode) != 0)
                    .Select(x => x.Key)
                    .OrderBy(x => x, StringComparer.Ordinal),
                ArrangeEnemyInfo.EnemyDeathTypeAllRooms.Select(x => x.RoomCode.ToLowerInvariant())
                    .OrderBy(x => x, StringComparer.Ordinal));
            Assert.Equal(
                expectedByRoom.Where(x => (x.Value.Kinds & ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger) != 0)
                    .Select(x => x.Key)
                    .OrderBy(x => x, StringComparer.Ordinal),
                ArrangeEnemyInfo.EnemyDeathTypeAllTriggerRooms.Select(x => x.RoomCode.ToLowerInvariant())
                    .OrderBy(x => x, StringComparer.Ordinal));
            Assert.Equal(
                new[] { "dm0a" },
                ArrangeEnemyInfo.ObjPosSetOffEnemyRooms.Select(x => x.RoomCode.ToLowerInvariant()).ToArray());
        }
    }
}
