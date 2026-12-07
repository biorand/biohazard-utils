using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// An editable bytecode instruction of an <see cref="EventScriptFile.Builder"/>.
    /// Properties read and write directly into <see cref="Data"/>, preserving exact bit patterns
    /// (such as negative zero or NaN payloads in floats) unless modified.
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public sealed class EventScriptBuilderInstruction
    {
        private readonly byte[] _data;
        private EventScriptBuilderInstruction? _branchTarget;

        public EventScriptOpcodeInfo Info { get; }
        public EventScriptOpcode Opcode => Info.Opcode;
        public int Length => _data.Length;
        public int OperandCount => Info.Operands.Count;

        /// <summary>
        /// The raw instruction bytes (2-byte opcode followed by operand bytes).
        /// </summary>
        public Span<byte> Data => _data;

        /// <summary>
        /// Symbolic branch/call/fork target instruction. When non-null, <see cref="EventScriptFile.Builder.ToEventScriptFile"/>
        /// computes and writes this target's relocated file offset.
        /// </summary>
        public EventScriptBuilderInstruction? BranchTarget
        {
            get => _branchTarget;
            set
            {
                if (value != null && !Info.HasBranchTarget)
                    throw new InvalidOperationException($"Instruction {Info.Name} does not have a branch target.");
                _branchTarget = value;
            }
        }

        /// <summary>
        /// Raw branch target offset stored in <see cref="Data"/>, or null if this instruction has no branch target.
        /// Setting this clears <see cref="BranchTarget"/>.
        /// </summary>
        public uint? RawBranchTargetOffset
        {
            get => EventScriptInstruction.ReadBranchTargetOffset(Info, _data);
            set
            {
                if (!Info.HasBranchTarget)
                    throw new InvalidOperationException($"Instruction {Info.Name} does not have a branch target.");
                if (value == null)
                    throw new ArgumentNullException(nameof(value));

                var idx = Info.TargetOperandIndex;
                var offset = Info.OperandOffsets[idx];
                if (Info.Operands[idx] == EventScriptOperandType.U4)
                {
                    BinaryPrimitives.WriteUInt32BigEndian(_data.AsSpan(offset), value.Value);
                }
                else
                {
                    if (value.Value > ushort.MaxValue)
                        throw new ArgumentOutOfRangeException(nameof(value), $"Branch target offset {value.Value} exceeds {ushort.MaxValue} for {Info.Name}.");
                    BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(offset), (ushort)value.Value);
                }
                _branchTarget = null;
            }
        }

        public EventScriptBuilderInstruction(EventScriptOpcode opcode)
        {
            var info = EventScriptOpcodes.GetInfo(opcode);
            Info = info;
            _data = new byte[info.InstructionSize];
            BinaryPrimitives.WriteUInt16BigEndian(_data, info.Id);
        }

        public EventScriptBuilderInstruction(EventScriptInstruction instruction)
            : this(instruction.Data.Span)
        {
        }

        public EventScriptBuilderInstruction(ReadOnlySpan<byte> data)
        {
            if (data.Length < 2)
                throw new ArgumentException("Instruction data must be at least 2 bytes.", nameof(data));

            var opcodeId = BinaryPrimitives.ReadUInt16BigEndian(data);
            var info = EventScriptOpcodes.TryGetInfo(opcodeId);
            if (info == null)
                throw new ArgumentException($"Unknown event script opcode 0x{opcodeId:X4}.", nameof(data));
            if (data.Length != info.InstructionSize)
                throw new ArgumentException($"Instruction {info.Name} (0x{opcodeId:X4}) requires {info.InstructionSize} bytes, got {data.Length}.", nameof(data));

            Info = info;
            _data = data.ToArray();
        }

        private EventScriptBuilderInstruction(EventScriptOpcodeInfo info, byte[] data, EventScriptBuilderInstruction? branchTarget)
        {
            Info = info;
            _data = data;
            _branchTarget = branchTarget;
        }

        public byte GetByte(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.U1, EventScriptOperandType.Rn);
            return _data[Info.OperandOffsets[operandIndex]];
        }

        public void SetByte(int operandIndex, byte value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.U1, EventScriptOperandType.Rn);
            _data[Info.OperandOffsets[operandIndex]] = value;
        }

        public sbyte GetSByte(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.S1);
            return unchecked((sbyte)_data[Info.OperandOffsets[operandIndex]]);
        }

        public void SetSByte(int operandIndex, sbyte value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.S1);
            _data[Info.OperandOffsets[operandIndex]] = unchecked((byte)value);
        }

        public ushort GetUInt16(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.U2, EventScriptOperandType.Fn);
            return BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
        }

        public void SetUInt16(int operandIndex, ushort value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.U2, EventScriptOperandType.Fn);
            BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), value);
            if (operandIndex == Info.TargetOperandIndex)
                _branchTarget = null;
        }

        public short GetInt16(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.S2);
            return BinaryPrimitives.ReadInt16BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
        }

        public void SetInt16(int operandIndex, short value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.S2);
            BinaryPrimitives.WriteInt16BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), value);
        }

        public uint GetUInt32(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.U4);
            return BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
        }

        public void SetUInt32(int operandIndex, uint value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.U4);
            BinaryPrimitives.WriteUInt32BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), value);
            if (operandIndex == Info.TargetOperandIndex)
                _branchTarget = null;
        }

        public int GetInt32(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.S4);
            return BinaryPrimitives.ReadInt32BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
        }

        public void SetInt32(int operandIndex, int value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.S4);
            BinaryPrimitives.WriteInt32BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), value);
        }

        public float GetSingle(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.F4);
            return EventScriptInstruction.ReadSingleBigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
        }

        public void SetSingle(int operandIndex, float value)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.F4);
            EventScriptInstruction.WriteSingleBigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), value);
        }

        public int GetSingleBits(int operandIndex)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.F4);
            return BinaryPrimitives.ReadInt32BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
        }

        public void SetSingleBits(int operandIndex, int bits)
        {
            EventScriptInstruction.RequireOperand(Info, operandIndex, EventScriptOperandType.F4);
            BinaryPrimitives.WriteInt32BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), bits);
        }

        public Span<byte> GetOperandSpan(int operandIndex)
        {
            EventScriptInstruction.ValidateOperandIndex(Info, operandIndex);
            var start = Info.OperandOffsets[operandIndex];
            var size = EventScriptOpcodes.GetOperandSize(Info.Operands[operandIndex]);
            return _data.AsSpan(start, size);
        }

        public object GetOperandValue(int operandIndex) => EventScriptInstruction.ReadOperandValue(Info, _data, operandIndex);

        public bool HasBranchTarget => Info.HasBranchTarget;
        public bool IsDoor => EventScriptOpcodes.IsDoorOpcode(Opcode);
        public bool HasCameraCut => EventScriptOpcodes.HasCameraCut(Opcode);

        public EventScriptDoorTarget DoorTarget
        {
            get => new EventScriptDoorTarget(TargetRoomId, TargetEntry);
            set => SetDoorTarget(value);
        }

        public void SetDoorTarget(ushort targetRoomId, byte targetEntry)
        {
            TargetRoomId = targetRoomId;
            TargetEntry = targetEntry;
        }

        public void SetDoorTarget(EventScriptDoorTarget target)
        {
            SetDoorTarget(target.RoomId, target.Entry);
        }

        public ushort TargetRoomId
        {
            get
            {
                EventScriptInstruction.RequireDoor(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[0]));
            }
            set
            {
                EventScriptInstruction.RequireDoor(Info);
                BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[0]), value);
            }
        }

        public byte TargetEntry
        {
            get
            {
                EventScriptInstruction.RequireDoor(Info);
                return _data[Info.OperandOffsets[1]];
            }
            set
            {
                EventScriptInstruction.RequireDoor(Info);
                _data[Info.OperandOffsets[1]] = value;
            }
        }

        public ushort DoorModelId
        {
            get
            {
                EventScriptInstruction.RequireDoor(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[2]));
            }
            set
            {
                EventScriptInstruction.RequireDoor(Info);
                BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[2]), value);
            }
        }

        public ushort DoorDirection
        {
            get
            {
                EventScriptInstruction.RequireDoor(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[3]));
            }
            set
            {
                EventScriptInstruction.RequireDoor(Info);
                BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[3]), value);
            }
        }

        public ushort CameraCut
        {
            get
            {
                var operandIndex = EventScriptInstruction.GetCameraCutOperandIndex(Info);
                return BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]));
            }
            set
            {
                var operandIndex = EventScriptInstruction.GetCameraCutOperandIndex(Info);
                BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[operandIndex]), value);
            }
        }

        public bool HasItemId => EventScriptOpcodes.HasItemId(Opcode);
        public bool HasItemCount => EventScriptOpcodes.HasItemCount(Opcode);

        public ushort ItemId
        {
            get => EventScriptInstruction.ReadItemId(Info, _data);
            set
            {
                if (!EventScriptOpcodes.HasItemId(Opcode))
                    throw new InvalidOperationException($"Instruction {Info.Name} does not have an item id operand.");
                if (Opcode == EventScriptOpcode.UseKey)
                    BinaryPrimitives.WriteUInt32BigEndian(_data.AsSpan(Info.OperandOffsets[0]), value);
                else
                    BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(Info.OperandOffsets[0]), value);
            }
        }

        public short ItemCount
        {
            get => EventScriptInstruction.ReadItemCount(Info, _data);
            set
            {
                if (!EventScriptOpcodes.HasItemCount(Opcode))
                    throw new InvalidOperationException($"Instruction {Info.Name} does not have an item count operand.");
                BinaryPrimitives.WriteInt16BigEndian(_data.AsSpan(Info.OperandOffsets[1]), value);
            }
        }

        public bool HasFlagId => EventScriptOpcodes.HasFlagId(Opcode);
        public bool HasFlagValue => EventScriptOpcodes.HasFlagValue(Opcode);

        public ushort FlagId
        {
            get => EventScriptInstruction.ReadFlagId(Info, _data);
            set
            {
                if (Info.FlagOperandIndex < 0)
                    throw new InvalidOperationException($"Instruction {Info.Name} does not have a flag id operand.");
                var offset = Info.OperandOffsets[Info.FlagOperandIndex];
                if (Info.Operands[Info.FlagOperandIndex] == EventScriptOperandType.U1)
                {
                    if (value > byte.MaxValue)
                        throw new ArgumentOutOfRangeException(nameof(value), $"Local flag id {value} exceeds {byte.MaxValue}.");
                    _data[offset] = (byte)value;
                }
                else
                {
                    BinaryPrimitives.WriteUInt16BigEndian(_data.AsSpan(offset), value);
                }
            }
        }

        public byte FlagValue
        {
            get => EventScriptInstruction.ReadFlagValue(Info, _data);
            set
            {
                if (!EventScriptOpcodes.HasFlagValue(Opcode))
                    throw new InvalidOperationException($"Instruction {Info.Name} does not have a flag value operand.");
                _data[Info.OperandOffsets[1]] = value;
            }
        }

        public static EventScriptBuilderInstruction Create(EventScriptOpcode opcode, params object[] operands)
        {
            if (operands == null)
                throw new ArgumentNullException(nameof(operands));

            var info = EventScriptOpcodes.GetInfo(opcode);
            if (operands.Length != info.Operands.Count)
                throw new ArgumentException($"Opcode {info.Name} requires {info.Operands.Count} operand(s), got {operands.Length}.", nameof(operands));

            var instruction = new EventScriptBuilderInstruction(opcode);
            for (var i = 0; i < operands.Length; i++)
            {
                var value = operands[i] ?? throw new ArgumentNullException(nameof(operands), $"Operand {i} is null.");
                if (i == info.TargetOperandIndex && value is EventScriptBuilderInstruction target)
                {
                    instruction.BranchTarget = target;
                    continue;
                }

                switch (info.Operands[i])
                {
                    case EventScriptOperandType.U1:
                    case EventScriptOperandType.Rn:
                        instruction.SetByte(i, Convert.ToByte(value, CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.S1:
                        instruction.SetSByte(i, Convert.ToSByte(value, CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.U2:
                    case EventScriptOperandType.Fn:
                        instruction.SetUInt16(i, Convert.ToUInt16(value, CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.S2:
                        instruction.SetInt16(i, Convert.ToInt16(value, CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.U4:
                        instruction.SetUInt32(i, Convert.ToUInt32(value, CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.S4:
                        instruction.SetInt32(i, Convert.ToInt32(value, CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.F4:
                        instruction.SetSingle(i, Convert.ToSingle(value, CultureInfo.InvariantCulture));
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(operands));
                }
            }
            return instruction;
        }

        public static EventScriptBuilderInstruction CreateDoor(ushort targetRoomId, byte targetEntry, ushort doorModelId, ushort doorDirection)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.door)
            {
                TargetRoomId = targetRoomId,
                TargetEntry = targetEntry,
                DoorModelId = doorModelId,
                DoorDirection = doorDirection,
            };
        }

        public static EventScriptBuilderInstruction CreateDoorCamera(ushort targetRoomId, byte targetEntry, ushort doorModelId, ushort doorDirection, ushort cameraCut)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.door_camera)
            {
                TargetRoomId = targetRoomId,
                TargetEntry = targetEntry,
                DoorModelId = doorModelId,
                DoorDirection = doorDirection,
                CameraCut = cameraCut,
            };
        }

        public static EventScriptBuilderInstruction CreateDoorNoFadeOut(ushort targetRoomId, byte targetEntry, ushort doorModelId, ushort doorDirection)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.door_no_fade_out)
            {
                TargetRoomId = targetRoomId,
                TargetEntry = targetEntry,
                DoorModelId = doorModelId,
                DoorDirection = doorDirection,
            };
        }

        public static EventScriptBuilderInstruction CreateItemGet(ushort itemId, short count = 1)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.item_get)
            {
                ItemId = itemId,
                ItemCount = count,
            };
        }

        public static EventScriptBuilderInstruction CreateItemCheck(ushort itemId)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.item_check)
            {
                ItemId = itemId,
            };
        }

        public static EventScriptBuilderInstruction CreateItemSub(ushort itemId, short count = 1)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.item_sub)
            {
                ItemId = itemId,
                ItemCount = count,
            };
        }

        public static EventScriptBuilderInstruction CreateKeyCheck(ushort itemId)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.key_check)
            {
                ItemId = itemId,
            };
        }

        public static EventScriptBuilderInstruction CreateFlagSet(ushort flagId, byte value)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.FlagSet)
            {
                FlagId = flagId,
                FlagValue = value,
            };
        }

        public static EventScriptBuilderInstruction CreateResFlag(ushort flagId)
        {
            return new EventScriptBuilderInstruction(EventScriptOpcode.ResFlag)
            {
                FlagId = flagId,
            };
        }

        public static EventScriptBuilderInstruction CreateBranch(EventScriptOpcode opcode, EventScriptBuilderInstruction target)
        {
            if (target == null)
                throw new ArgumentNullException(nameof(target));
            var info = EventScriptOpcodes.GetInfo(opcode);
            if (!info.HasBranchTarget)
                throw new ArgumentException($"Opcode {info.Name} does not have a branch target.", nameof(opcode));
            return new EventScriptBuilderInstruction(opcode)
            {
                BranchTarget = target,
            };
        }

        /// <summary>
        /// A read-only copy of the instruction bytes as they are now.
        /// </summary>
        public EventScriptInstruction ToInstruction(int offset = 0)
        {
            return new EventScriptInstruction(offset, (byte[])_data.Clone());
        }

        public EventScriptBuilderInstruction Clone()
        {
            return new EventScriptBuilderInstruction(Info, (byte[])_data.Clone(), _branchTarget);
        }

        public override string ToString() => EventScriptDisassembler.FormatInstruction(this);
    }
}
