using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using IntelOrca.Biohazard.Mt.Arrange;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArrangeFile
    {
        /// <summary>
        /// Builds a table by hand, independent of <see cref="ArrangeFile.Builder"/>: room 7 with an
        /// enemy and an item, an empty room 9, and one demo room id.
        /// </summary>
        private static byte[] CreateSyntheticLoc2()
        {
            var data = new byte[12 + 4 + 64 + 4 + 2 + 2];
            var span = data.AsSpan();
            Encoding.ASCII.GetBytes("loc2").CopyTo(data, 0);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(4), 1);
            BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(8), 2);

            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(12), 7);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(14), 2);
            WriteEntry(span.Slice(16, 32), 0x51, 0x00, 0x23, 0x07, 0x00, 0x86, 0, new Vector3(490, 0, 341), new Vector3(0, -1.5f, 0));
            WriteEntry(span.Slice(48, 32), 0x71, 0x20, 0x00, 0x00, 0x00, 0xFF, 15, new Vector3(182, 2, 121), new Vector3(0, 1.25f, -0.0f));

            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(80), 9);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(82), 0);

            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(84), 1);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(86), 151);
            return data;
        }

        private static void WriteEntry(Span<byte> span, byte type, byte sub, byte flag, byte p3, byte p4, byte p5, ushort amount, Vector3 pos, Vector3 rot)
        {
            span[0] = type;
            span[1] = sub;
            span[2] = flag;
            span[3] = p3;
            span[4] = p4;
            span[5] = p5;
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(6), amount);
            var floats = new[] { pos.X, pos.Y, pos.Z, rot.X, rot.Y, rot.Z };
            for (var i = 0; i < floats.Length; i++)
                BitConverter.GetBytes(floats[i]).CopyTo(span.Slice(8 + i * 4));
        }

        [Fact]
        public void Read_Synthetic()
        {
            var file = new ArrangeFile(CreateSyntheticLoc2());
            Assert.Equal(1u, file.Version);
            Assert.Equal(2, file.Count);
            Assert.Equal(new ushort[] { 151 }, file.DemoRoomIds);

            var room = file[0];
            Assert.Equal(7, room.RoomId);
            Assert.Equal(12, room.Offset);
            Assert.Equal(2, room.Entries.Count);

            var enemy = room.Entries[0];
            Assert.Equal(ArrangeEntityType.ZombiePassengerVest, enemy.EntityType);
            Assert.True(enemy.IsEnemy);
            Assert.False(enemy.IsItem);
            Assert.Equal(0x23, enemy.Flag);
            Assert.Equal(0x07, enemy.Param3);
            Assert.Equal(0x86, enemy.Param5);
            Assert.Equal(new Vector3(490, 0, 341), enemy.Position);
            Assert.Equal(new Vector3(0, -1.5f, 0), enemy.Rotation);

            var item = room.Entries[1];
            Assert.True(item.IsItem);
            Assert.False(item.IsEnemy);
            Assert.False(item.IsScriptLinkedItem);
            Assert.Equal(0x20, item.ItemId);
            Assert.Equal(item.ItemId, item.SubType);
            Assert.Equal(15, item.Amount);
            Assert.Equal(0xFF, item.Param5);
            Assert.Equal(new Vector3(182, 2, 121), item.Position);
            Assert.Equal(32, item.Data.Length);

            Assert.Equal(9, file[1].RoomId);
            Assert.Empty(file[1].Entries);

            Assert.Equal(0, file.IndexOfRoom(7));
            Assert.Equal(1, file.IndexOfRoom(9));
            Assert.Equal(-1, file.IndexOfRoom(8));
            Assert.Equal(2, file.GetEntries(7).Count);
            Assert.Empty(file.GetEntries(8));
        }

        [Fact]
        public void RoundTrip_Synthetic_ByteIdentical()
        {
            var original = CreateSyntheticLoc2();
            var rebuilt = new ArrangeFile(original).ToBuilder().ToArrangeFile();
            Assert.Equal(original, rebuilt.Data.ToArray());
        }

        [Fact]
        public void RoundTrip_KeepsNegativeZeroAndNaNPayloads()
        {
            var original = CreateSyntheticLoc2();
            // A float with an unusual NaN payload must come back bit for bit, even through the builder
            BinaryPrimitives.WriteUInt32LittleEndian(original.AsSpan(16 + 0x1C), 0x7FC12345);
            var builder = new ArrangeFile(original).ToBuilder();
            builder.Rooms[0].Entries[0].Amount = 0; // touch the entry without touching its floats
            Assert.Equal(original, builder.ToArrangeFile().Data.ToArray());
        }

        [Fact]
        public void Edit_Item()
        {
            var builder = new ArrangeFile(CreateSyntheticLoc2()).ToBuilder();
            var item = builder.FindRoom(7)!.Entries.Single(x => x.IsItem);
            item.ItemId = 5;
            item.Amount = 2;
            var file = builder.ToArrangeFile();

            var entry = file.GetEntries(7)[1];
            Assert.Equal(5, entry.ItemId);
            Assert.Equal(2, entry.Amount);

            // Only the item id and amount bytes changed
            var before = CreateSyntheticLoc2();
            var after = file.Data.ToArray();
            var changed = Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).ToArray();
            Assert.Equal(new[] { 48 + 1, 48 + 6 }, changed);
        }

        [Fact]
        public void Build_FromScratch()
        {
            var builder = new ArrangeFile.Builder();
            var room = builder.GetOrAddRoom(36);
            room.Entries.Add(ArrangeBuilderEntry.CreateItem(43, 1, new Vector3(1262, 0, 615), new Vector3(0, 1.5f, 0)));
            builder.GetOrAddRoom(5);
            builder.GetOrAddRoom(20).Entries.Add(new ArrangeBuilderEntry
            {
                EntityType = ArrangeEntityType.Hunter,
                Flag = 3,
                Param3 = 4,
                Param4 = 5,
                Param5 = 6,
                Amount = 1,
                Position = new Vector3(1, 2, 3),
                Rotation = new Vector3(-1, -2, -3),
            });
            Assert.Same(room, builder.GetOrAddRoom(36));

            var file = builder.ToArrangeFile();
            Assert.Equal(new ushort[] { 5, 20, 36 }, file.Rooms.Select(x => x.RoomId));
            Assert.Empty(file.DemoRoomIds);
            Assert.Equal(12 + 3 * 4 + 2 * 32 + 2, file.Data.Length);

            var item = file.GetEntries(36).Single();
            Assert.Equal(ArrangeEntityType.Item, item.EntityType);
            Assert.Equal(43, item.ItemId);
            Assert.Equal(1, item.Amount);
            Assert.Equal(0, item.Flag);
            Assert.Equal(0, item.Param3);
            Assert.Equal(0, item.Param4);
            Assert.Equal(0xFF, item.Param5);
            Assert.Equal(new Vector3(1262, 0, 615), item.Position);
            Assert.Equal(new Vector3(0, 1.5f, 0), item.Rotation);

            var hunter = file.GetEntries(20).Single();
            Assert.True(hunter.IsEnemy);
            Assert.Equal(new byte[] { ArrangeEntityType.Hunter, 0, 3, 4, 5, 6, 1, 0 }, hunter.Data.Slice(0, 8).ToArray());
            Assert.Equal(new Vector3(-1, -2, -3), hunter.Rotation);
        }

        [Fact]
        public void AddAndRemove_KeepsCountsAndOffsets()
        {
            var original = CreateSyntheticLoc2();
            var file = new ArrangeFile(original);
            var builder = file.ToBuilder();

            // Add a record to the first room, a new room 8 in between, and drop the enemy
            var added = ArrangeBuilderEntry.CreateItem(43, 1, new Vector3(1, 2, 3), Vector3.Zero);
            builder.Rooms[0].Entries.Add(added);
            builder.GetOrAddRoom(8).Entries.Add(builder.Rooms[0].Entries[1].Clone());
            builder.Rooms[0].Entries.RemoveAt(0);
            var rebuilt = builder.ToArrangeFile();

            Assert.Equal(new ushort[] { 7, 8, 9 }, rebuilt.Rooms.Select(x => x.RoomId));
            Assert.Equal(new[] { 2, 1, 0 }, rebuilt.Rooms.Select(x => x.Entries.Count));
            Assert.Equal(new[] { 12, 12 + 4 + 2 * 32, 12 + 4 + 2 * 32 + 4 + 32 }, rebuilt.Rooms.Select(x => x.Offset));
            Assert.Equal(new ushort[] { 151 }, rebuilt.DemoRoomIds);
            Assert.Equal(original.Length + 4 + 32, rebuilt.Data.Length);
            Assert.Equal(original.AsSpan(48, 32).ToArray(), rebuilt.GetEntries(7)[0].Data.ToArray());
            Assert.Equal(original.AsSpan(48, 32).ToArray(), rebuilt.GetEntries(8)[0].Data.ToArray());
            Assert.Equal(43, rebuilt.GetEntries(7)[1].ItemId);

            // The source file and the built file do not share state with the builder
            added.ItemId = 44;
            builder.Rooms.Clear();
            Assert.Equal(original, file.Data.ToArray());
            Assert.Equal(43, rebuilt.GetEntries(7)[1].ItemId);
            Assert.Equal(3, rebuilt.Count);
        }

        [Fact]
        public void BuilderEntry_RawData()
        {
            var entry = new ArrangeBuilderEntry();
            entry.Data[0] = ArrangeEntityType.Item;
            entry.Data[1] = 32;
            entry.Data[6] = 0x34;
            entry.Data[7] = 0x12;
            Assert.True(entry.IsItem);
            Assert.Equal(32, entry.ItemId);
            Assert.Equal(0x1234, entry.Amount);

            var copy = entry.Clone();
            copy.Amount = 1;
            Assert.Equal(0x1234, entry.Amount);
            Assert.Equal(1, copy.ToEntry().Amount);

            Assert.Throws<ArgumentException>(() => new ArrangeBuilderEntry(new byte[31]));
            Assert.Throws<ArgumentException>(() => new ArrangeEntry(new byte[33]));
        }

        [Fact]
        public void Build_DuplicateRoom_Throws()
        {
            var builder = new ArrangeFile.Builder();
            builder.Rooms.Add(new ArrangeBuilderRoom(7));
            builder.Rooms.Add(new ArrangeBuilderRoom(7));
            Assert.Throws<InvalidOperationException>(() => builder.ToArrangeFile());
        }

        [Fact]
        public void Read_Invalid_Throws()
        {
            var valid = CreateSyntheticLoc2();

            var badMagic = (byte[])valid.Clone();
            badMagic[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => new ArrangeFile(badMagic));

            var badVersion = (byte[])valid.Clone();
            badVersion[4] = 2;
            Assert.Throws<NotSupportedException>(() => new ArrangeFile(badVersion));

            var hugeRoomCount = (byte[])valid.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(hugeRoomCount.AsSpan(8), uint.MaxValue);
            Assert.Throws<InvalidDataException>(() => new ArrangeFile(hugeRoomCount));

            var trailing = valid.Concat(new byte[] { 0 }).ToArray();
            Assert.Throws<InvalidDataException>(() => new ArrangeFile(trailing));

            for (var length = 0; length < valid.Length; length++)
                Assert.ThrowsAny<Exception>(() => new ArrangeFile(valid.AsMemory(0, length)));
        }

        [Fact]
        public void EntityTypes()
        {
            Assert.Equal(32, ArrangeEntityType.Enemies.Count);
            Assert.Equal(32, ArrangeEntityType.Enemies.Distinct().Count());
            Assert.All(ArrangeEntityType.Enemies, x => Assert.True(ArrangeEntityType.IsEnemy(x)));
            Assert.All(ArrangeEntityType.Enemies, x => Assert.NotNull(ArrangeEntityType.GetName(x)));
            Assert.Equal(15, ArrangeEntityType.Enemies.Count(ArrangeEntityType.IsZombie));
            Assert.Equal(10, ArrangeEntityType.Enemies.Count(ArrangeEntityType.IsCreature));
            Assert.Equal(7, ArrangeEntityType.Enemies.Count(ArrangeEntityType.IsBoss));
            foreach (var other in new[] { ArrangeEntityType.Rebecca, ArrangeEntityType.Billy, ArrangeEntityType.Obstacle, ArrangeEntityType.Item, ArrangeEntityType.ScriptItem, (byte)0 })
                Assert.False(ArrangeEntityType.IsEnemy(other));
            Assert.Null(ArrangeEntityType.GetName(0xEE));
        }

        [Fact]
        public void LocTblPaths()
        {
            Assert.Equal(@"arrange\loctbl0100", LocTbl.Normal);
            Assert.Equal(@"arrange\loctbl0303", LocTbl.GetLeechHunter(3));
            Assert.Equal(@"arrange\loctbl0100.loc2", LocTbl.WithExtension(LocTbl.Normal));
            Assert.Throws<ArgumentOutOfRangeException>(() => LocTbl.GetLeechHunter(5));
        }
    }
}
