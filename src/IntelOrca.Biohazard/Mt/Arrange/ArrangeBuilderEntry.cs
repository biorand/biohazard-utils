using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// An editable placement record of an <see cref="ArrangeFile.Builder"/>. The properties read and
    /// write <see cref="Data"/>, so bytes that no property covers are kept as they are. See
    /// <see cref="ArrangeEntry"/> for the meaning of each field.
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public sealed class ArrangeBuilderEntry
    {
        private readonly byte[] _data = new byte[ArrangeEntry.Size];

        /// <summary>
        /// Creates an all zero record.
        /// </summary>
        public ArrangeBuilderEntry()
        {
        }

        public ArrangeBuilderEntry(ArrangeEntry entry)
            : this(entry.Data.Span)
        {
        }

        public ArrangeBuilderEntry(ReadOnlySpan<byte> data)
        {
            if (data.Length != ArrangeEntry.Size)
                throw new ArgumentException($"An arrange entry is {ArrangeEntry.Size} bytes.", nameof(data));
            data.CopyTo(_data);
        }

        /// <summary>
        /// Creates a floor pickup with the values every shipped item record uses for the fields that
        /// are not given (flag 0, param 3 0, param 4 0, param 5 0xFF).
        /// </summary>
        public static ArrangeBuilderEntry CreateItem(byte itemId, ushort amount, Vector3 position, Vector3 rotation)
        {
            return new ArrangeBuilderEntry
            {
                EntityType = ArrangeEntityType.Item,
                ItemId = itemId,
                Param5 = 0xFF,
                Amount = amount,
                Position = position,
                Rotation = rotation,
            };
        }

        /// <summary>
        /// The raw record, always <see cref="ArrangeEntry.Size"/> bytes.
        /// </summary>
        public Span<byte> Data => _data;

        public byte EntityType
        {
            get => _data[ArrangeEntry.OffsetEntityType];
            set => _data[ArrangeEntry.OffsetEntityType] = value;
        }

        public byte SubType
        {
            get => _data[ArrangeEntry.OffsetSubType];
            set => _data[ArrangeEntry.OffsetSubType] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.ItemId"/>
        public byte ItemId
        {
            get => _data[ArrangeEntry.OffsetSubType];
            set => _data[ArrangeEntry.OffsetSubType] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.Flag"/>
        public byte Flag
        {
            get => _data[ArrangeEntry.OffsetFlag];
            set => _data[ArrangeEntry.OffsetFlag] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.Param3"/>
        public byte Param3
        {
            get => _data[ArrangeEntry.OffsetParam3];
            set => _data[ArrangeEntry.OffsetParam3] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.Param4"/>
        public byte Param4
        {
            get => _data[ArrangeEntry.OffsetParam4];
            set => _data[ArrangeEntry.OffsetParam4] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.Param5"/>
        public byte Param5
        {
            get => _data[ArrangeEntry.OffsetParam5];
            set => _data[ArrangeEntry.OffsetParam5] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.Amount"/>
        public ushort Amount
        {
            get => BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(ArrangeEntry.OffsetAmount));
            set => BinaryPrimitives.WriteUInt16LittleEndian(_data.AsSpan(ArrangeEntry.OffsetAmount), value);
        }

        public Vector3 Position
        {
            get => ArrangeEntry.ReadVector3(_data.AsSpan(ArrangeEntry.OffsetPosition));
            set => ArrangeEntry.WriteVector3(_data.AsSpan(ArrangeEntry.OffsetPosition), value);
        }

        /// <inheritdoc cref="ArrangeEntry.Rotation"/>
        public Vector3 Rotation
        {
            get => ArrangeEntry.ReadVector3(_data.AsSpan(ArrangeEntry.OffsetRotation));
            set => ArrangeEntry.WriteVector3(_data.AsSpan(ArrangeEntry.OffsetRotation), value);
        }

        public bool IsItem => EntityType == ArrangeEntityType.Item;
        public bool IsEnemy => ArrangeEntityType.IsEnemy(EntityType);

        /// <inheritdoc cref="ArrangeEntry.IsScriptLinkedItem"/>
        public bool IsScriptLinkedItem => IsItem && (Param3 & 1) != 0;

        /// <summary>
        /// A copy of the record as it is now.
        /// </summary>
        public ArrangeEntry ToEntry() => new ArrangeEntry((byte[])_data.Clone());

        public ArrangeBuilderEntry Clone() => new ArrangeBuilderEntry(_data);

        public override string ToString() => ArrangeEntry.Describe(EntityType, SubType, Amount, Position);
    }
}
