using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    public sealed partial class EventScriptFile
    {
        /// <summary>
        /// Mutable builder for constructing or modifying a <see cref="EventScriptFile"/>.
        /// Trigger <see cref="EventScriptBuilderTrigger.Target"/> and instruction
        /// <see cref="EventScriptBuilderInstruction.BranchTarget"/> links are automatically
        /// relocated to exact byte offsets when building.
        /// </summary>
        public sealed class Builder
        {
            private readonly byte[] _headerPadding = new byte[HeaderSize - 4];

            /// <summary>
            /// The 12-byte header padding following the trigger count (zero in shipped scripts).
            /// </summary>
            public Span<byte> HeaderPadding => _headerPadding;

            public List<EventScriptBuilderTrigger> Triggers { get; } = new List<EventScriptBuilderTrigger>();
            public List<EventScriptBuilderInstruction> Instructions { get; } = new List<EventScriptBuilderInstruction>();

            /// <summary>
            /// Computes the absolute file offset each instruction in <see cref="Instructions"/> will
            /// have given the current <see cref="Triggers"/> count and instruction lengths.
            /// </summary>
            public Dictionary<EventScriptBuilderInstruction, int> ComputeInstructionOffsets()
            {
                return ComputeInstructionOffsets(out _);
            }

            private Dictionary<EventScriptBuilderInstruction, int> ComputeInstructionOffsets(out int totalSize)
            {
                long offset = HeaderSize + (long)Triggers.Count * TriggerSize;
                if (offset > int.MaxValue)
                    throw new InvalidOperationException("Event script trigger table exceeds maximum supported size.");

                var offsets = new Dictionary<EventScriptBuilderInstruction, int>(Instructions.Count);
                foreach (var instruction in Instructions)
                {
                    if (instruction == null)
                        throw new InvalidOperationException("Event script builder contains a null instruction.");
                    if (offsets.ContainsKey(instruction))
                        throw new InvalidOperationException("The same instruction instance appears in the builder more than once.");
                    if (offset > int.MaxValue - instruction.Length)
                        throw new InvalidOperationException("Event script exceeds maximum supported size.");

                    offsets.Add(instruction, (int)offset);
                    offset += instruction.Length;
                }

                totalSize = (int)offset;
                return offsets;
            }

            public EventScriptFile ToEventScriptFile()
            {
                var offsets = ComputeInstructionOffsets(out var totalSize);

                var data = new byte[totalSize];
                var span = data.AsSpan();
                BinaryPrimitives.WriteUInt32BigEndian(span, (uint)Triggers.Count);
                _headerPadding.CopyTo(span.Slice(4));

                var triggerOffset = HeaderSize;
                for (var i = 0; i < Triggers.Count; i++)
                {
                    var trigger = Triggers[i];
                    if (trigger == null)
                        throw new InvalidOperationException($"Trigger {i} is null.");

                    uint codeOffset;
                    if (trigger.Target != null)
                    {
                        if (!offsets.TryGetValue(trigger.Target, out var targetOffset))
                            throw new InvalidOperationException($"Trigger {i} references an instruction that is not in the builder.");
                        codeOffset = (uint)targetOffset;
                    }
                    else
                    {
                        codeOffset = trigger.RawCodeOffset;
                    }

                    var entry = span.Slice(triggerOffset, TriggerSize);
                    BinaryPrimitives.WriteUInt32BigEndian(entry.Slice(EventScriptTrigger.OffsetConditionType), trigger.ConditionType);
                    BinaryPrimitives.WriteUInt32BigEndian(entry.Slice(EventScriptTrigger.OffsetCodeOffset), codeOffset);
                    BinaryPrimitives.WriteUInt32BigEndian(entry.Slice(EventScriptTrigger.OffsetParam1), trigger.Param1);
                    BinaryPrimitives.WriteUInt32BigEndian(entry.Slice(EventScriptTrigger.OffsetParam2), trigger.Param2);
                    triggerOffset += TriggerSize;
                }

                foreach (var instruction in Instructions)
                {
                    var offset = offsets[instruction];
                    var dest = span.Slice(offset, instruction.Length);
                    instruction.Data.CopyTo(dest);

                    if (instruction.BranchTarget != null)
                    {
                        if (!offsets.TryGetValue(instruction.BranchTarget, out var targetOffset))
                            throw new InvalidOperationException($"Instruction {instruction.Info.Name} at 0x{offset:X4} references a branch target that is not in the builder.");

                        var targetOperandIndex = instruction.Info.TargetOperandIndex;
                        var targetFieldOffset = instruction.Info.OperandOffsets[targetOperandIndex];
                        if (instruction.Info.Operands[targetOperandIndex] == EventScriptOperandType.U4)
                        {
                            BinaryPrimitives.WriteUInt32BigEndian(dest.Slice(targetFieldOffset), (uint)targetOffset);
                        }
                        else
                        {
                            if (targetOffset > ushort.MaxValue)
                                throw new InvalidOperationException($"Branch target offset 0x{targetOffset:X} exceeds {ushort.MaxValue} for {instruction.Info.Name}.");
                            BinaryPrimitives.WriteUInt16BigEndian(dest.Slice(targetFieldOffset), (ushort)targetOffset);
                        }
                    }
                }

                return new EventScriptFile(data);
            }
        }
    }
}
