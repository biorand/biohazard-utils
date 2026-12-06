using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    public sealed partial class ArrangeFile
    {
        /// <remarks>
        /// The game copies every record of the loaded table into a fixed runtime table. The story and
        /// Leech Hunter tables share 980 saved slots with the items the player drops, and
        /// <see cref="LocTbl.Obstacles"/> has 256 slots of its own. A room shows at most 28 floor items,
        /// including dropped ones. Only room ids 0 to 174 are loaded. None of this is checked here.
        /// </remarks>
        public sealed class Builder
        {
            public uint Version { get; set; } = DefaultVersion;

            /// <summary>
            /// Room blocks in the order they are written. The game looks rooms up by id, so the order
            /// does not matter to it; the shipped tables are sorted by id.
            /// </summary>
            public List<ArrangeBuilderRoom> Rooms { get; } = new List<ArrangeBuilderRoom>();

            /// <summary>
            /// See <see cref="ArrangeFile.DemoRoomIds"/>. The game keeps at most 10.
            /// </summary>
            public List<ushort> DemoRoomIds { get; } = new List<ushort>();

            public int IndexOfRoom(int roomId)
            {
                for (var i = 0; i < Rooms.Count; i++)
                {
                    if (Rooms[i].RoomId == roomId)
                        return i;
                }
                return -1;
            }

            /// <summary>
            /// Gets the block of a room, or null if there is none.
            /// </summary>
            public ArrangeBuilderRoom? FindRoom(int roomId)
            {
                var index = IndexOfRoom(roomId);
                return index == -1 ? null : Rooms[index];
            }

            /// <summary>
            /// Gets the block of a room, adding an empty one in room id order if there is none.
            /// </summary>
            public ArrangeBuilderRoom GetOrAddRoom(ushort roomId)
            {
                var room = FindRoom(roomId);
                if (room != null)
                    return room;

                room = new ArrangeBuilderRoom(roomId);
                var insertAt = Rooms.FindIndex(x => x.RoomId > roomId);
                if (insertAt == -1)
                    Rooms.Add(room);
                else
                    Rooms.Insert(insertAt, room);
                return room;
            }

            public ArrangeFile ToArrangeFile()
            {
                var seen = new HashSet<ushort>();
                var size = HeaderSize + 2 + DemoRoomIds.Count * 2;
                foreach (var room in Rooms)
                {
                    if (!seen.Add(room.RoomId))
                        throw new InvalidOperationException($"Room {room.RoomId} is in the table more than once.");
                    if (room.Entries.Count > ushort.MaxValue)
                        throw new InvalidOperationException($"Room {room.RoomId} has more than {ushort.MaxValue} entries.");
                    size += RoomHeaderSize + room.Entries.Count * EntrySize;
                }
                if (DemoRoomIds.Count > ushort.MaxValue)
                    throw new InvalidOperationException($"A loc2 file can not have more than {ushort.MaxValue} demo rooms.");

                var data = new byte[size];
                var span = data.AsSpan();
                BinaryPrimitives.WriteUInt32LittleEndian(span, Magic);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(4), Version);
                BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(8), (uint)Rooms.Count);

                var offset = HeaderSize;
                foreach (var room in Rooms)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset), room.RoomId);
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset + 2), (ushort)room.Entries.Count);
                    offset += RoomHeaderSize;
                    foreach (var entry in room.Entries)
                    {
                        if (entry == null)
                            throw new InvalidOperationException($"Room {room.RoomId} has a null entry.");
                        entry.Data.CopyTo(span.Slice(offset));
                        offset += EntrySize;
                    }
                }

                BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset), (ushort)DemoRoomIds.Count);
                offset += 2;
                foreach (var roomId in DemoRoomIds)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset), roomId);
                    offset += 2;
                }
                return new ArrangeFile(data);
            }
        }
    }
}
