using System.Collections.Generic;
using System.Diagnostics;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// A room block of an <see cref="ArrangeFile"/>.
    /// </summary>
    [DebuggerDisplay("Room {RoomId}, {Entries.Count} entries")]
    public sealed class ArrangeRoom
    {
        private readonly ArrangeEntry[] _entries;

        /// <summary>
        /// Engine room index: <c>tr00</c> is 0, <c>tr07</c> is 7, <c>sh00</c> is 36, <c>dm00</c> is 86,
        /// <c>ch00</c> is 99, <c>bt00</c> is 132 and <c>pl00</c> is 141.
        /// </summary>
        public ushort RoomId { get; }

        /// <summary>
        /// Offset of the room header in <see cref="ArrangeFile.Data"/>.
        /// </summary>
        public int Offset { get; }

        public IReadOnlyList<ArrangeEntry> Entries => _entries;

        internal ArrangeRoom(ushort roomId, int offset, ArrangeEntry[] entries)
        {
            RoomId = roomId;
            Offset = offset;
            _entries = entries;
        }

        public override string ToString() => $"Room {RoomId}, {_entries.Length} entries";
    }
}
