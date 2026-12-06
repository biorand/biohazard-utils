using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// A Resident Evil 0 HD placement table (<c>rArrange</c>, <c>.loc2</c>). These hold the item pickups,
    /// enemies, player start points and fixed obstacles of every room, see <see cref="LocTbl"/>.
    /// </summary>
    /// <remarks>
    /// Layout (little endian):
    /// <code>
    /// 0x00  char[4] magic "loc2"
    /// 0x04  u32     version (1)
    /// 0x08  u32     room count
    /// 0x0C  room[count]:
    ///         u16      room id (engine room index, 0 = tr00, 7 = tr07, 36 = sh00, ...)
    ///         u16      entry count
    ///         entry[count], 32 bytes each, see <see cref="ArrangeEntry"/>
    /// ...   u16     demo room count (0 except for the attract mode tables)
    ///       u16     demo room id[count]
    /// </code>
    /// </remarks>
    public sealed partial class ArrangeFile
    {
        public const uint Magic = 0x32636F6C; // "loc2"
        public const uint DefaultVersion = 1;
        public const int HeaderSize = 12;
        public const int RoomHeaderSize = 4;
        public const int EntrySize = ArrangeEntry.Size;

        private readonly ArrangeRoom[] _rooms;
        private readonly ushort[] _demoRoomIds;

        public ReadOnlyMemory<byte> Data { get; }
        public uint Version { get; }

        public ArrangeFile(string path)
            : this(File.ReadAllBytes(path))
        {
        }

        public ArrangeFile(ReadOnlyMemory<byte> data)
        {
            Data = data;
            var span = data.Span;
            if (span.Length < HeaderSize)
                throw new InvalidDataException("loc2 file is too short.");
            if (BinaryPrimitives.ReadUInt32LittleEndian(span) != Magic)
                throw new InvalidDataException("Invalid loc2 magic.");

            Version = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(4));
            if (Version != DefaultVersion)
                throw new NotSupportedException($"loc2 version {Version} is not supported.");

            var roomCount = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8));
            // Every room takes at least its header, so this also guards against huge counts
            if (roomCount > (uint)(span.Length - HeaderSize) / RoomHeaderSize)
                throw new InvalidDataException("loc2 room table is truncated.");

            _rooms = new ArrangeRoom[roomCount];
            var offset = HeaderSize;
            for (var i = 0; i < _rooms.Length; i++)
            {
                if (span.Length - offset < RoomHeaderSize)
                    throw new InvalidDataException($"loc2 room {i} is truncated.");
                var roomId = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset));
                var entryCount = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset + 2));
                var roomOffset = offset;
                offset += RoomHeaderSize;
                if (span.Length - offset < entryCount * EntrySize)
                    throw new InvalidDataException($"loc2 room {i} (id {roomId}) is truncated.");

                var entries = new ArrangeEntry[entryCount];
                for (var j = 0; j < entries.Length; j++)
                {
                    entries[j] = new ArrangeEntry(data.Slice(offset, EntrySize));
                    offset += EntrySize;
                }
                _rooms[i] = new ArrangeRoom(roomId, roomOffset, entries);
            }

            if (span.Length - offset < 2)
                throw new InvalidDataException("loc2 demo room table is missing.");
            var demoRoomCount = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset));
            offset += 2;
            if (span.Length - offset < demoRoomCount * 2)
                throw new InvalidDataException("loc2 demo room table is truncated.");
            _demoRoomIds = new ushort[demoRoomCount];
            for (var i = 0; i < _demoRoomIds.Length; i++)
            {
                _demoRoomIds[i] = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset));
                offset += 2;
            }

            if (offset != span.Length)
                throw new InvalidDataException($"loc2 file has {span.Length - offset} unexpected bytes after the demo room table.");
        }

        public int Count => _rooms.Length;
        public ArrangeRoom this[int index] => _rooms[index];
        public IReadOnlyList<ArrangeRoom> Rooms => _rooms;

        /// <summary>
        /// Room ids listed after the room blocks. Only the attract mode tables (<c>loctbl0400</c>,
        /// <c>loctbl0500</c>) have any; the game copies them aside when it loads mode 4 or higher.
        /// </summary>
        public IReadOnlyList<ushort> DemoRoomIds => _demoRoomIds;

        /// <summary>
        /// Gets the index of the room block with the given room id, or -1 if the table has none.
        /// </summary>
        public int IndexOfRoom(int roomId)
        {
            for (var i = 0; i < _rooms.Length; i++)
            {
                if (_rooms[i].RoomId == roomId)
                    return i;
            }
            return -1;
        }

        /// <summary>
        /// Gets the entries of a room, or an empty list if the table has no block for it.
        /// </summary>
        public IReadOnlyList<ArrangeEntry> GetEntries(int roomId)
        {
            var index = IndexOfRoom(roomId);
            return index == -1 ? Array.Empty<ArrangeEntry>() : _rooms[index].Entries;
        }

        public Builder ToBuilder()
        {
            var builder = new Builder();
            builder.Version = Version;
            foreach (var room in _rooms)
            {
                var builderRoom = new ArrangeBuilderRoom(room.RoomId);
                foreach (var entry in room.Entries)
                    builderRoom.Entries.Add(new ArrangeBuilderEntry(entry));
                builder.Rooms.Add(builderRoom);
            }
            builder.DemoRoomIds.AddRange(_demoRoomIds);
            return builder;
        }
    }
}
