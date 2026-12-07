using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// A 32 byte placement record of an <see cref="ArrangeFile"/>: one item, enemy, player start or
    /// obstacle. The typed properties read from <see cref="Data"/>, which holds the record as stored.
    /// </summary>
    /// <remarks>
    /// Layout (little endian):
    /// <code>
    /// 0x00  u8     entity type, see <see cref="ArrangeEntityType"/>
    /// 0x01  u8     sub type; the item id for items (0x71) and script items (0x78), 0 for enemies
    /// 0x02  u8     flag; the record only spawns once flag (0x312 + flag) is set, 0 = always
    /// 0x03  u8     param 3; items: bit 0 marks a pickup that a room script hands out,
    ///              enemies: AI activation flag (0x612 + n)
    /// 0x04  u8     param 4; enemies: visibility flag (0x712 + n), 0 for every item
    /// 0x05  u8     param 5; enemies: initial state / pose, 0xFF for every item
    /// 0x06  u16    amount; items: quantity (0xFFFF = infinite), enemies: HP tier,
    ///              150 / 250 for the player records
    /// 0x08  f32[3] position (x, y, z)
    /// 0x14  f32[3] rotation (x, y, z) in radians
    /// </code>
    /// </remarks>
    [DebuggerDisplay("{ToString(),nq}")]
    public readonly struct ArrangeEntry
    {
        public const int Size = 32;

        internal const int OffsetEntityType = 0x00;
        internal const int OffsetSubType = 0x01;
        internal const int OffsetFlag = 0x02;
        internal const int OffsetParam3 = 0x03;
        internal const int OffsetParam4 = 0x04;
        internal const int OffsetParam5 = 0x05;
        internal const int OffsetAmount = 0x06;
        internal const int OffsetPosition = 0x08;
        internal const int OffsetRotation = 0x14;

        /// <summary>
        /// The record as stored in the file, always <see cref="Size"/> bytes.
        /// </summary>
        public ReadOnlyMemory<byte> Data { get; }

        public ArrangeEntry(ReadOnlyMemory<byte> data)
        {
            if (data.Length != Size)
                throw new ArgumentException($"An arrange entry is {Size} bytes.", nameof(data));
            Data = data;
        }

        private ReadOnlySpan<byte> Span => Data.Span;

        public byte EntityType => Span[OffsetEntityType];
        public byte SubType => Span[OffsetSubType];

        /// <summary>
        /// The item id of an item (<see cref="ArrangeEntityType.Item"/>) or script item
        /// (<see cref="ArrangeEntityType.ScriptItem"/>). Same byte as <see cref="SubType"/>.
        /// </summary>
        public byte ItemId => Span[OffsetSubType];

        /// <summary>
        /// The record is only spawned once global flag <c>0x312 + Flag</c> (the enemy flag set of room
        /// scripts) is set; 0 means always.
        /// </summary>
        public byte Flag => Span[OffsetFlag];

        /// <summary>
        /// For items, bit 0 marks a visual pickup whose pickup prompt comes from a room script
        /// (<c>.bes2</c>); changing such an item also needs the script changed. For enemies, this is
        /// the AI activation gate flag (<see cref="ActFlag"/>, <c>0x612 + n</c>): <c>0</c> means
        /// active at spawn, while a non-zero value keeps the enemy passive until that flag is set
        /// (verified in game).
        /// </summary>
        public byte Param3 => Span[OffsetParam3];

        /// <summary>
        /// 0 for every item. For enemies, static analysis says it is a visibility flag
        /// (<c>0x712 + n</c>). Not verified in game.
        /// </summary>
        public byte Param4 => Span[OffsetParam4];

        /// <summary>
        /// 0xFF for every item (an item that has not been moved). For enemies, static analysis says
        /// it is the initial state or pose. Not verified in game.
        /// </summary>
        public byte Param5 => Span[OffsetParam5];

        /// <summary>
        /// Item quantity or ammo (0xFFFF is infinite). For enemies, HP tier index passed to
        /// <c>calcEnemyHP</c>; the player records have 150 or 250.
        /// </summary>
        public ushort Amount => BinaryPrimitives.ReadUInt16LittleEndian(Span.Slice(OffsetAmount));

        /// <summary>
        /// Enemy variation id (<see cref="SubType"/>), 0 for every enemy in the shipped tables.
        /// </summary>
        public byte EnemySubId => Span[OffsetSubType];

        /// <summary>
        /// Enemy spawn condition flag (<see cref="Flag"/>): only spawns once <c>0x312 + EnemyFlag</c>
        /// is set, 0 = always.
        /// </summary>
        public byte EnemyFlag => Span[OffsetFlag];

        /// <summary>
        /// Enemy AI activation gate flag (<see cref="Param3"/>), mapped to <c>0x612 + ActFlag</c>:
        /// <c>0</c> means active at spawn, while a non-zero value keeps the enemy passive until flag
        /// <c>0x612 + ActFlag</c> is set (verified in game with <c>0x07</c> idle vs <c>0x00</c> active).
        /// </summary>
        public byte ActFlag => Span[OffsetParam3];

        /// <summary>
        /// Enemy initial/live visibility gate flag (<see cref="Param4"/>), mapped to <c>0x712 + DisplayFlag</c>.
        /// </summary>
        public byte DisplayFlag => Span[OffsetParam4];

        /// <summary>
        /// Class-specific initial enemy pose or AI state (<see cref="Param5"/>).
        /// </summary>
        public byte EnemyState => Span[OffsetParam5];

        /// <summary>
        /// Raw enemy spawn parameter (<see cref="Amount"/>); serves as the <c>Enemy_Life_tbl</c> HP tier index.
        /// </summary>
        public ushort EnemyParam => Amount;

        /// <summary>
        /// Enemy HP tier index (<see cref="EnemyParam"/>) into <c>Enemy_Life_tbl</c>.
        /// </summary>
        public ushort EnemyHpTier => EnemyParam;

        public Vector3 Position => ReadVector3(Span.Slice(OffsetPosition));

        /// <summary>
        /// Euler angles in radians.
        /// </summary>
        public Vector3 Rotation => ReadVector3(Span.Slice(OffsetRotation));

        public bool IsItem => EntityType == ArrangeEntityType.Item;
        public bool IsEnemy => ArrangeEntityType.IsEnemy(EntityType);

        /// <summary>
        /// True for an item whose pickup is handed out by a room script, see <see cref="Param3"/>.
        /// </summary>
        public bool IsScriptLinkedItem => IsItem && (Param3 & 1) != 0;

        internal static unsafe Vector3 ReadVector3(ReadOnlySpan<byte> span)
        {
            var x = BinaryPrimitives.ReadInt32LittleEndian(span);
            var y = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(4));
            var z = BinaryPrimitives.ReadInt32LittleEndian(span.Slice(8));
            return new Vector3(*(float*)&x, *(float*)&y, *(float*)&z);
        }

        internal static unsafe void WriteVector3(Span<byte> span, Vector3 value)
        {
            var x = value.X;
            var y = value.Y;
            var z = value.Z;
            BinaryPrimitives.WriteInt32LittleEndian(span, *(int*)&x);
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(4), *(int*)&y);
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(8), *(int*)&z);
        }

        internal static string Describe(byte entityType, byte subType, ushort amount, Vector3 position)
        {
            var name = ArrangeEntityType.GetName(entityType);
            return $"{name} (0x{entityType:X2}) sub {subType} amount {amount} at ({position.X}, {position.Y}, {position.Z})";
        }

        public override string ToString() => Describe(EntityType, SubType, Amount, Position);
    }
}
