using System;
using System.Buffers.Binary;
using System.Diagnostics;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// A single bytecode instruction of an <see cref="EventScriptFile"/>.
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public readonly struct EventScriptInstruction
    {
        /// <summary>
        /// Absolute byte offset of this instruction from the start of the <c>.bes2</c> file.
        /// </summary>
        public int Offset { get; }

        /// <summary>
        /// Raw big-endian instruction bytes (2-byte opcode followed by operand bytes).
        /// </summary>
        public ReadOnlyMemory<byte> Data { get; }

        public EventScriptOpcodeInfo Info { get; }

        public EventScriptInstruction(int offset, ReadOnlyMemory<byte> data)
        {
            if (offset < 0)
                throw new ArgumentOutOfRangeException(nameof(offset));
            if (data.Length < 2)
                throw new ArgumentException("Instruction data must be at least 2 bytes.", nameof(data));

            var opcodeId = BinaryPrimitives.ReadUInt16BigEndian(data.Span);
            var info = EventScriptOpcodes.TryGetInfo(opcodeId);
            if (info == null)
                throw new ArgumentException($"Unknown event script opcode 0x{opcodeId:X4}.", nameof(data));
            if (data.Length != info.InstructionSize)
                throw new ArgumentException($"Instruction {info.Name} (0x{opcodeId:X4}) requires {info.InstructionSize} bytes, got {data.Length}.", nameof(data));

            Offset = offset;
            Data = data;
            Info = info;
        }

        private ReadOnlySpan<byte> Span => Data.Span;

        public EventScriptOpcode Opcode => Info.Opcode;
        public int Length => Data.Length;
        public int OperandCount => Info.Operands.Count;

        public byte GetByte(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.U1, EventScriptOperandType.Rn);
            return Span[Info.OperandOffsets[operandIndex]];
        }

        public sbyte GetSByte(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.S1);
            return unchecked((sbyte)Span[Info.OperandOffsets[operandIndex]]);
        }

        public ushort GetUInt16(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.U2, EventScriptOperandType.Fn);
            return BinaryPrimitives.ReadUInt16BigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
        }

        public short GetInt16(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.S2);
            return BinaryPrimitives.ReadInt16BigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
        }

        public uint GetUInt32(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.U4);
            return BinaryPrimitives.ReadUInt32BigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
        }

        public int GetInt32(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.S4);
            return BinaryPrimitives.ReadInt32BigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
        }

        public float GetSingle(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.F4);
            return ReadSingleBigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
        }

        public int GetSingleBits(int operandIndex)
        {
            RequireOperand(Info, operandIndex, EventScriptOperandType.F4);
            return BinaryPrimitives.ReadInt32BigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
        }

        public ReadOnlyMemory<byte> GetOperandBytes(int operandIndex)
        {
            ValidateOperandIndex(Info, operandIndex);
            var start = Info.OperandOffsets[operandIndex];
            var size = EventScriptOpcodes.GetOperandSize(Info.Operands[operandIndex]);
            return Data.Slice(start, size);
        }

        public object GetOperandValue(int operandIndex) => ReadOperandValue(Info, Span, operandIndex);

        public bool HasBranchTarget => Info.HasBranchTarget;

        /// <summary>
        /// Absolute file offset of the branch/call/fork target, or null if this instruction has none.
        /// </summary>
        public uint? BranchTargetOffset => ReadBranchTargetOffset(Info, Span);

        public bool IsDoor => EventScriptOpcodes.IsDoorOpcode(Opcode);
        public bool HasCameraCut => EventScriptOpcodes.HasCameraCut(Opcode);
        public EventScriptDoorTarget DoorTarget => new EventScriptDoorTarget(TargetRoomId, TargetEntry);

        public ushort TargetRoomId
        {
            get
            {
                RequireDoor(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(Span.Slice(Info.OperandOffsets[0]));
            }
        }

        public byte TargetEntry
        {
            get
            {
                RequireDoor(Info);
                return Span[Info.OperandOffsets[1]];
            }
        }

        public ushort DoorModelId
        {
            get
            {
                RequireDoor(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(Span.Slice(Info.OperandOffsets[2]));
            }
        }

        public ushort DoorDirection
        {
            get
            {
                RequireDoor(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(Span.Slice(Info.OperandOffsets[3]));
            }
        }

        public ushort CameraCut
        {
            get
            {
                var operandIndex = GetCameraCutOperandIndex(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(Span.Slice(Info.OperandOffsets[operandIndex]));
            }
        }

        public bool HasItemId => EventScriptOpcodes.HasItemId(Opcode);
        public bool HasItemCount => EventScriptOpcodes.HasItemCount(Opcode);

        public ushort ItemId => ReadItemId(Info, Span);
        public short ItemCount => ReadItemCount(Info, Span);

        public bool HasFlagId => EventScriptOpcodes.HasFlagId(Opcode);
        public bool HasFlagValue => EventScriptOpcodes.HasFlagValue(Opcode);

        public ushort FlagId => ReadFlagId(Info, Span);
        public byte FlagValue => ReadFlagValue(Info, Span);

        public override string ToString() => EventScriptDisassembler.FormatInstruction(this);

        internal static void ValidateOperandIndex(EventScriptOpcodeInfo info, int operandIndex)
        {
            if ((uint)operandIndex >= (uint)info.Operands.Count)
                throw new ArgumentOutOfRangeException(nameof(operandIndex), $"Opcode {info.Name} has {info.Operands.Count} operands.");
        }

        internal static EventScriptOperandType RequireOperand(EventScriptOpcodeInfo info, int operandIndex, EventScriptOperandType expected)
        {
            ValidateOperandIndex(info, operandIndex);
            var actual = info.Operands[operandIndex];
            if (actual != expected)
                throw new InvalidOperationException($"Operand {operandIndex} of {info.Name} is {actual}, not {expected}.");
            return actual;
        }

        internal static EventScriptOperandType RequireOperand(EventScriptOpcodeInfo info, int operandIndex, EventScriptOperandType expected1, EventScriptOperandType expected2)
        {
            ValidateOperandIndex(info, operandIndex);
            var actual = info.Operands[operandIndex];
            if (actual != expected1 && actual != expected2)
                throw new InvalidOperationException($"Operand {operandIndex} of {info.Name} is {actual}, not {expected1} or {expected2}.");
            return actual;
        }

        internal static unsafe float ReadSingleBigEndian(ReadOnlySpan<byte> span)
        {
            var bits = BinaryPrimitives.ReadInt32BigEndian(span);
            return *(float*)&bits;
        }

        internal static unsafe void WriteSingleBigEndian(Span<byte> span, float value)
        {
            BinaryPrimitives.WriteInt32BigEndian(span, *(int*)&value);
        }

        internal static object ReadOperandValue(EventScriptOpcodeInfo info, ReadOnlySpan<byte> data, int operandIndex)
        {
            ValidateOperandIndex(info, operandIndex);
            var offset = info.OperandOffsets[operandIndex];
            switch (info.Operands[operandIndex])
            {
                case EventScriptOperandType.U1:
                case EventScriptOperandType.Rn:
                    return data[offset];
                case EventScriptOperandType.S1:
                    return unchecked((sbyte)data[offset]);
                case EventScriptOperandType.U2:
                case EventScriptOperandType.Fn:
                    return BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset));
                case EventScriptOperandType.S2:
                    return BinaryPrimitives.ReadInt16BigEndian(data.Slice(offset));
                case EventScriptOperandType.U4:
                    return BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset));
                case EventScriptOperandType.S4:
                    return BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset));
                case EventScriptOperandType.F4:
                    return ReadSingleBigEndian(data.Slice(offset));
                default:
                    throw new ArgumentOutOfRangeException(nameof(operandIndex));
            }
        }

        internal static uint? ReadBranchTargetOffset(EventScriptOpcodeInfo info, ReadOnlySpan<byte> data)
        {
            if (!info.HasBranchTarget)
                return null;

            var idx = info.TargetOperandIndex;
            var offset = info.OperandOffsets[idx];
            if (info.Operands[idx] == EventScriptOperandType.U4)
                return BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset));
            return BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset));
        }

        internal static void RequireDoor(EventScriptOpcodeInfo info)
        {
            if (!EventScriptOpcodes.IsDoorOpcode(info.Opcode))
                throw new InvalidOperationException($"Instruction {info.Name} is not a door opcode.");
        }

        internal static int GetCameraCutOperandIndex(EventScriptOpcodeInfo info)
        {
            switch (info.Opcode)
            {
                case EventScriptOpcode.door_camera:
                    return 4;
                case EventScriptOpcode.UpCutDoor_Camera:
                    return 6;
                default:
                    throw new InvalidOperationException($"Instruction {info.Name} does not have a camera cut operand.");
            }
        }

        internal static ushort ReadItemId(EventScriptOpcodeInfo info, ReadOnlySpan<byte> data)
        {
            if (!EventScriptOpcodes.HasItemId(info.Opcode))
                throw new InvalidOperationException($"Instruction {info.Name} does not have an item id operand.");
            if (info.Opcode == EventScriptOpcode.UseKey)
            {
                var value = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(info.OperandOffsets[0]));
                if (value > ushort.MaxValue)
                    throw new OverflowException($"UseKey item id {value} exceeds {ushort.MaxValue}.");
                return (ushort)value;
            }
            return BinaryPrimitives.ReadUInt16BigEndian(data.Slice(info.OperandOffsets[0]));
        }

        internal static short ReadItemCount(EventScriptOpcodeInfo info, ReadOnlySpan<byte> data)
        {
            if (!EventScriptOpcodes.HasItemCount(info.Opcode))
                throw new InvalidOperationException($"Instruction {info.Name} does not have an item count operand.");
            return BinaryPrimitives.ReadInt16BigEndian(data.Slice(info.OperandOffsets[1]));
        }

        internal static ushort ReadFlagId(EventScriptOpcodeInfo info, ReadOnlySpan<byte> data)
        {
            if (info.FlagOperandIndex < 0)
                throw new InvalidOperationException($"Instruction {info.Name} does not have a flag id operand.");
            var offset = info.OperandOffsets[info.FlagOperandIndex];
            if (info.Operands[info.FlagOperandIndex] == EventScriptOperandType.U1)
                return data[offset];
            return BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset));
        }

        internal static byte ReadFlagValue(EventScriptOpcodeInfo info, ReadOnlySpan<byte> data)
        {
            if (!EventScriptOpcodes.HasFlagValue(info.Opcode))
                throw new InvalidOperationException($"Instruction {info.Name} does not have a flag value operand.");
            return data[info.OperandOffsets[1]];
        }
    }
}
