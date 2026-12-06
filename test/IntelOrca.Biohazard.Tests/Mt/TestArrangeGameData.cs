using System;
using System.IO;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.Arrange;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArrangeGameData
    {
        private const ushort RoomTr05 = 0x05;
        private const byte ItemHuntingGun = 5;
        private const byte ItemHandgunAmmo = 32;

        private readonly ITestOutputHelper _output;

        public TestArrangeGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static ArcFile ReadLocTblArc()
        {
            var path = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", LocTbl.ArcPath.Replace('\\', Path.DirectorySeparatorChar));
            return new ArcFile(path);
        }

        private static ArrangeFile ReadTable(ArcFile arc, string path)
        {
            return new ArrangeFile(arc.GetFileData(LocTbl.WithExtension(path)));
        }

        /// <summary>
        /// Every .loc2 in loctbl.arc parses and rebuilds byte for byte, both as is and with every
        /// record copied through its typed properties.
        /// </summary>
        [Re0Fact]
        public void RoundTrip_AllTables()
        {
            var arc = ReadLocTblArc();
            ArcResourceTypes.TryGetHash("loc2", out var loc2Hash);
            var indices = Enumerable.Range(0, arc.Count).Where(i => arc[i].TypeHash == loc2Hash).ToArray();
            Assert.Equal(14, indices.Length);

            foreach (var i in indices)
            {
                var data = arc.GetFileData(i);
                var file = new ArrangeFile(data);
                Assert.True(data.Span.SequenceEqual(file.ToBuilder().ToArrangeFile().Data.Span), $"{arc[i].Path} differs after a rebuild.");

                // Rebuild from the typed fields alone: they must cover the whole record
                var builder = file.ToBuilder();
                foreach (var room in builder.Rooms)
                {
                    for (var j = 0; j < room.Entries.Count; j++)
                    {
                        var e = room.Entries[j];
                        room.Entries[j] = new ArrangeBuilderEntry
                        {
                            EntityType = e.EntityType,
                            SubType = e.SubType,
                            Flag = e.Flag,
                            Param3 = e.Param3,
                            Param4 = e.Param4,
                            Param5 = e.Param5,
                            Amount = e.Amount,
                            Position = e.Position,
                            Rotation = e.Rotation,
                        };
                    }
                }
                Assert.True(data.Span.SequenceEqual(builder.ToArrangeFile().Data.Span), $"{arc[i].Path} differs after a rebuild from typed fields.");

                var entries = file.Rooms.SelectMany(x => x.Entries).ToArray();
                _output.WriteLine($"{arc[i].Path}: {data.Length} bytes, {file.Count} rooms, {entries.Count(x => x.IsItem)} items, " +
                    $"{entries.Count(x => x.IsEnemy)} enemies, {entries.Count(x => x.EntityType == ArrangeEntityType.Obstacle)} obstacles, " +
                    $"demo rooms [{string.Join(", ", file.DemoRoomIds)}]");

                // Every entity type in the shipped tables is known
                var unknown = entries.Select(x => x.EntityType).Where(x => ArrangeEntityType.GetName(x) == null).Distinct().ToArray();
                Assert.True(unknown.Length == 0, $"{arc[i].Path} has unknown entity types {string.Join(", ", unknown.Select(x => $"0x{x:X2}"))}");
            }
        }

        /// <summary>
        /// The Normal table matches the counts on the wiki (Item Placement Format and Enemy IDs pages).
        /// </summary>
        [Re0Fact]
        public void Normal_Counts()
        {
            var file = ReadTable(ReadLocTblArc(), LocTbl.Normal);
            var entries = file.Rooms.SelectMany(x => x.Entries).ToArray();

            Assert.Equal(104, file.Count);
            Assert.Equal(220, entries.Count(x => x.IsItem));
            Assert.Equal(345, entries.Count(x => x.IsEnemy));
            Assert.Equal(76, file.Rooms.Count(r => r.Entries.Any(x => x.IsEnemy)));
            Assert.Equal(18, entries.Count(x => x.EntityType == ArrangeEntityType.ScriptItem));
            Assert.Equal(9, entries.Count(x => x.IsScriptLinkedItem));
            Assert.Equal(32, entries.Where(x => x.IsEnemy).Select(x => x.EntityType).Distinct().Count());
            Assert.Equal(entries.Length, entries.Count(x => x.IsItem || x.IsEnemy ||
                x.EntityType == ArrangeEntityType.ScriptItem ||
                x.EntityType == ArrangeEntityType.Rebecca ||
                x.EntityType == ArrangeEntityType.Billy));
            Assert.Empty(file.DemoRoomIds);

            // The new game start room (tr07) holds enemies and both player records, but no pickups
            var tr07 = file.GetEntries(0x07);
            Assert.DoesNotContain(tr07, x => x.IsItem);
            Assert.Contains(tr07, x => x.EntityType == ArrangeEntityType.Rebecca);

            // tr05: Handgun Ammo x15 at 0x02E4, the record the in-game test changes
            var tr05 = file[file.IndexOfRoom(RoomTr05)];
            var ammo = tr05.Entries[4];
            Assert.Equal(0x02E4, tr05.Offset + ArrangeFile.RoomHeaderSize + 4 * ArrangeEntry.Size);
            Assert.Equal(ItemHandgunAmmo, ammo.ItemId);
            Assert.Equal(15, ammo.Amount);
            Assert.Equal(0, ammo.Flag);
        }

        /// <summary>
        /// Example of the path the randomizer takes: change the Handgun Ammo x15 in tr05 (Normal) to a
        /// Hunting Gun and write a new loctbl.arc with <see cref="ArcFile.Builder"/>.
        /// </summary>
        [Re0Fact]
        public void Example_ChangeItemAndWriteArc()
        {
            var arc = ReadLocTblArc();
            var tablePath = LocTbl.WithExtension(LocTbl.Normal);

            // Edit the table
            var table = new ArrangeFile(arc.GetFileData(tablePath)).ToBuilder();
            var item = table.FindRoom(RoomTr05)!.Entries.First(x => x.IsItem && x.ItemId == ItemHandgunAmmo);
            item.ItemId = ItemHuntingGun;
            item.Amount = 2;

            // Put it back into the archive; every other entry keeps its original zlib stream
            var arcBuilder = arc.ToBuilder();
            arcBuilder.Replace(tablePath, table.ToArrangeFile().Data);
            var outputPath = Path.Combine(Path.GetTempPath(), $"loctbl-{Guid.NewGuid():N}.arc");
            try
            {
                File.WriteAllBytes(outputPath, arcBuilder.ToArcFile().Data.ToArray());

                // Read it back
                var patched = new ArcFile(outputPath);
                Assert.Equal(arc.Count, patched.Count);
                for (var i = 0; i < arc.Count; i++)
                {
                    Assert.Equal(arc[i].FullPath, patched[i].FullPath);
                    if (arc[i].FullPath != tablePath)
                        Assert.True(arc.GetCompressedData(i).Span.SequenceEqual(patched.GetCompressedData(i).Span));
                }

                var before = new ArrangeFile(arc.GetFileData(tablePath));
                var after = new ArrangeFile(patched.GetFileData(tablePath));
                var changed = before.Rooms.SelectMany(x => x.Entries)
                    .Zip(after.Rooms.SelectMany(x => x.Entries), (a, b) => (a, b))
                    .Where(x => !x.a.Data.Span.SequenceEqual(x.b.Data.Span))
                    .ToArray();
                var (old, @new) = Assert.Single(changed);
                Assert.Equal(ItemHandgunAmmo, old.ItemId);
                Assert.Equal(15, old.Amount);
                Assert.Equal(ItemHuntingGun, @new.ItemId);
                Assert.Equal(2, @new.Amount);
                Assert.Equal(old.Position, @new.Position);
            }
            finally
            {
                File.Delete(outputPath);
            }
        }
    }
}
