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
        /// Records in the order they are written. The game tracks picked up items by their position in
        /// the loaded table, so reordering or removing records changes which saved state applies to them.
        /// </summary>
        public List<ArrangeBuilderEntry> Entries { get; } = new List<ArrangeBuilderEntry>();

        public ArrangeBuilderRoom(ushort roomId)
        {
            RoomId = roomId;
        }

        public override string ToString() => $"Room {RoomId}, {Entries.Count} entries";
    }
}
