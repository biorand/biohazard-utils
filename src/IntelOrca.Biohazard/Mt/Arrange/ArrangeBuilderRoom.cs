using System.Collections.Generic;
using System.Diagnostics;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// An editable room block of an <see cref="ArrangeFile.Builder"/>.
    /// </summary>
    [DebuggerDisplay("Room {RoomId}, {Entries.Count} entries")]
    public sealed class ArrangeBuilderRoom
    {
        /// <inheritdoc cref="ArrangeRoom.RoomId"/>
        public ushort RoomId { get; set; }

        /// <summary>
        /// Records in the order they are written. The game gives every record a save slot by its
        /// position in the whole loaded table (rooms in id order, then records in file order), and
        /// tracks picked up items and dead enemies by that slot. Adding, removing or reordering records
        /// in any room therefore shifts the slots of every later room, so saves made with a different
        /// table no longer line up. A new game is not affected.
        /// </summary>
        public List<ArrangeBuilderEntry> Entries { get; } = new List<ArrangeBuilderEntry>();

        public ArrangeBuilderRoom(ushort roomId)
        {
            RoomId = roomId;
        }

        public override string ToString() => $"Room {RoomId}, {Entries.Count} entries";
    }
}
