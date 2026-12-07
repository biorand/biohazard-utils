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
        /// Creates a placeable enemy spawn record with safe defaults for <see cref="EnemyState"/> and
        /// <see cref="EnemyParam"/>. Rejects internal/no-model classes such as
        /// <see cref="ArrangeEntityType.CenturionHelper"/> (<c>0x3E</c>).
        /// </summary>
        public static ArrangeBuilderEntry CreateEnemy(
            byte entityType,
            Vector3 position,
            Vector3 rotation,
            byte enemyFlag = 0,
            byte actFlag = 0,
            byte displayFlag = 0,
            byte? enemyState = null,
            ushort enemyParam = 0,
            byte enemySubId = 0)
        {
            var info = ArrangeEnemyInfo.Find(entityType);
            if (info == null || !info.IsPlaceable)
                throw new ArgumentException($"Entity type 0x{entityType:X2} is not a placeable enemy.", nameof(entityType));

            return new ArrangeBuilderEntry
            {
                EntityType = entityType,
                EnemySubId = enemySubId,
                EnemyFlag = enemyFlag,
                ActFlag = actFlag,
                DisplayFlag = displayFlag,
                EnemyState = enemyState ?? info.DefaultState,
                EnemyParam = enemyParam,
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

        /// <inheritdoc cref="ArrangeEntry.EnemySubId"/>
        public byte EnemySubId
        {
            get => _data[ArrangeEntry.OffsetSubType];
            set => _data[ArrangeEntry.OffsetSubType] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.EnemyFlag"/>
        public byte EnemyFlag
        {
            get => _data[ArrangeEntry.OffsetFlag];
            set => _data[ArrangeEntry.OffsetFlag] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.ActFlag"/>
        public byte ActFlag
        {
            get => _data[ArrangeEntry.OffsetParam3];
            set => _data[ArrangeEntry.OffsetParam3] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.DisplayFlag"/>
        public byte DisplayFlag
        {
            get => _data[ArrangeEntry.OffsetParam4];
            set => _data[ArrangeEntry.OffsetParam4] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.EnemyState"/>
        public byte EnemyState
        {
            get => _data[ArrangeEntry.OffsetParam5];
            set => _data[ArrangeEntry.OffsetParam5] = value;
        }

        /// <inheritdoc cref="ArrangeEntry.EnemyParam"/>
        public ushort EnemyParam
        {
            get => Amount;
            set => Amount = value;
        }

        /// <inheritdoc cref="ArrangeEntry.EnemyHpTier"/>
        public ushort EnemyHpTier
        {
            get => EnemyParam;
            set => EnemyParam = value;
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
        /// Safely changes an enemy record's type while resetting <see cref="EnemySubId"/> to 0,
        /// clamping <see cref="EnemyParam"/> to <see cref="ArrangeEnemyInfo.HpTierCount"/> (resetting
        /// out-of-range tiers to 0 to prevent <c>Enemy_Life_tbl</c> out-of-bounds reads), and
        /// resetting <see cref="EnemyState"/> to the target class's safe default (<c>0x01</c> for
        /// <see cref="ArrangeEntityType.QueenLeech"/>, <c>0x00</c> otherwise) unless
        /// <paramref name="preserveState"/> is <c>true</c>. Preserves <see cref="EnemyFlag"/>,
        /// <see cref="ActFlag"/>, <see cref="DisplayFlag"/>, X/Z coordinates, and <see cref="Rotation"/>.
        /// </summary>
        /// <remarks>
        /// When <paramref name="floorY"/> is provided, <see cref="Position"/>.Y is set to
        /// <c>floorY + targetInfo.DefaultElevationOffset</c>. When <paramref name="floorY"/> is
        /// <c>null</c>, ground-to-elevated swaps offset <see cref="Position"/>.Y by
        /// <see cref="ArrangeEnemyInfo.DefaultElevationOffset"/>, while swaps from sources with
        /// <see cref="ArrangeEnemyInfo.HasElevatedVanillaSpawns"/> (such as Crow, Giant Spider, Bat,
        /// or Infected Bat) leave <see cref="Position"/>.Y unchanged — callers must supply
        /// <paramref name="floorY"/> to place an elevated spawn onto the room floor.
        /// </remarks>
        public void SetEnemyType(byte newEnemyType, float? floorY = null, bool preserveState = false)
        {
            if (!IsEnemy)
                throw new InvalidOperationException($"Entry 0x{EntityType:X2} is not an enemy.");

            var targetInfo = ArrangeEnemyInfo.Find(newEnemyType);
            if (targetInfo == null || !targetInfo.IsPlaceable)
                throw new ArgumentException($"Entity type 0x{newEnemyType:X2} is not a placeable enemy.", nameof(newEnemyType));

            var sourceInfo = ArrangeEnemyInfo.Get(EntityType);
            EntityType = newEnemyType;
            EnemySubId = 0;
            if (!preserveState)
                EnemyState = targetInfo.DefaultState;
            EnemyParam = EnemyParam < targetInfo.HpTierCount ? EnemyParam : (ushort)0;

            if (floorY.HasValue)
            {
                var pos = Position;
                Position = new Vector3(pos.X, floorY.Value + targetInfo.DefaultElevationOffset, pos.Z);
            }
            else if (!sourceInfo.HasElevatedVanillaSpawns && targetInfo.SpawnsElevated)
            {
                var pos = Position;
                Position = new Vector3(pos.X, pos.Y + targetInfo.DefaultElevationOffset, pos.Z);
            }
        }

        /// <summary>
        /// A copy of the record as it is now.
        /// </summary>
        public ArrangeEntry ToEntry() => new ArrangeEntry((byte[])_data.Clone());

        public ArrangeBuilderEntry Clone() => new ArrangeBuilderEntry(_data);

        public override string ToString() => ArrangeEntry.Describe(EntityType, SubType, Amount, Position);
    }
}
