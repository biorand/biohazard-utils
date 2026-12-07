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

            /// <summary>
            /// Replaces <paramref name="oldInstruction"/> with <paramref name="newInstruction"/> in
            /// <see cref="Instructions"/> and retargets all trigger and branch references pointing to it.
            /// </summary>
            public void ReplaceInstruction(EventScriptBuilderInstruction oldInstruction, EventScriptBuilderInstruction newInstruction)
            {
                if (oldInstruction == null)
                    throw new ArgumentNullException(nameof(oldInstruction));
                if (newInstruction == null)
                    throw new ArgumentNullException(nameof(newInstruction));

                var index = Instructions.IndexOf(oldInstruction);
                if (index == -1)
                    throw new ArgumentException("Instruction is not present in the builder.", nameof(oldInstruction));

                if (ReferenceEquals(oldInstruction, newInstruction))
                    return;

                if (Instructions.Contains(newInstruction))
                    throw new InvalidOperationException("The replacement instruction is already in the builder.");

                Instructions[index] = newInstruction;

                for (var i = 0; i < Triggers.Count; i++)
                {
                    var trigger = Triggers[i];
                    if (trigger != null && ReferenceEquals(trigger.Target, oldInstruction))
                        trigger.Target = newInstruction;
                }

                for (var i = 0; i < Instructions.Count; i++)
                {
                    var insn = Instructions[i];
                    if (insn != null && ReferenceEquals(insn.BranchTarget, oldInstruction))
                        insn.BranchTarget = newInstruction;
                }
            }

            public IReadOnlyList<EventScriptBuilderInstruction> GetDoorInstructions()
            {
                var doors = new List<EventScriptBuilderInstruction>();
                for (var i = 0; i < Instructions.Count; i++)
                {
                    var insn = Instructions[i];
                    if (insn != null && insn.IsDoor)
                        doors.Add(insn);
                }
                return doors;
            }

            public IReadOnlyList<EventScriptBuilderInstruction> FindDoorsByTarget(EventScriptDoorTarget target)
            {
                var doors = new List<EventScriptBuilderInstruction>();
                for (var i = 0; i < Instructions.Count; i++)
                {
                    var insn = Instructions[i];
                    if (insn != null && insn.IsDoor && insn.DoorTarget == target)
                        doors.Add(insn);
                }
                return doors;
            }

            public IReadOnlyList<EventScriptBuilderInstruction> FindDoorsByTarget(ushort targetRoomId, byte targetEntry)
            {
                return FindDoorsByTarget(new EventScriptDoorTarget(targetRoomId, targetEntry));
            }

            public IReadOnlyList<EventScriptBuilderInstruction> FindDoorsReachableFromTrigger(int triggerIndex)
            {
                if ((uint)triggerIndex >= (uint)Triggers.Count)
                    throw new ArgumentOutOfRangeException(nameof(triggerIndex));

                var trigger = Triggers[triggerIndex];
                if (trigger == null || trigger.Target == null)
                    return Array.Empty<EventScriptBuilderInstruction>();

                var indexByInstruction = new Dictionary<EventScriptBuilderInstruction, int>(Instructions.Count);
                for (var i = 0; i < Instructions.Count; i++)
                {
                    var insn = Instructions[i];
                    if (insn == null)
                        throw new InvalidOperationException("Event script builder contains a null instruction.");
                    if (indexByInstruction.ContainsKey(insn))
                        throw new InvalidOperationException("The same instruction instance appears in the builder more than once.");
                    indexByInstruction.Add(insn, i);
                }

                if (!indexByInstruction.TryGetValue(trigger.Target, out var startIndex))
                    throw new InvalidOperationException($"Trigger {triggerIndex} references an instruction that is not in the builder.");

                var visited = new bool[Instructions.Count];
                var stack = new Stack<int>();
                stack.Push(startIndex);

                var reachableDoors = new List<int>();
                while (stack.Count > 0)
                {
                    var idx = stack.Pop();
                    if ((uint)idx >= (uint)Instructions.Count || visited[idx])
                        continue;

                    visited[idx] = true;
                    var insn = Instructions[idx];
                    if (insn.IsDoor)
                        reachableDoors.Add(idx);

                    if (insn.BranchTarget != null && indexByInstruction.TryGetValue(insn.BranchTarget, out var targetIndex) && !visited[targetIndex])
                        stack.Push(targetIndex);

                    if (!EventScriptOpcodes.IsTerminatorOpcode(insn.Opcode) &&
                        idx + 1 < Instructions.Count &&
                        !visited[idx + 1])
                    {
                        stack.Push(idx + 1);
                    }
                }

                reachableDoors.Sort();
                var result = new List<EventScriptBuilderInstruction>(reachableDoors.Count);
                foreach (var idx in reachableDoors)
                    result.Add(Instructions[idx]);
                return result;
            }

            public EventScriptBuilderInstruction PatchDoor(
                EventScriptBuilderInstruction doorInstruction,
                EventScriptDoorTarget newTarget,
                ushort? doorModelId = null,
                ushort? doorDirection = null,
                ushort? cameraCut = null,
                bool clearCameraCut = false)
            {
                if (doorInstruction == null)
                    throw new ArgumentNullException(nameof(doorInstruction));
                if (!doorInstruction.IsDoor)
                    throw new ArgumentException($"Instruction {doorInstruction.Info.Name} is not a door opcode.", nameof(doorInstruction));
                if (cameraCut.HasValue && clearCameraCut)
                    throw new ArgumentException("Cannot specify both cameraCut and clearCameraCut.", nameof(clearCameraCut));
                if (!Instructions.Contains(doorInstruction))
                    throw new ArgumentException("Instruction is not present in the builder.", nameof(doorInstruction));

                var effectiveModel = doorModelId ?? doorInstruction.DoorModelId;
                var effectiveDir = doorDirection ?? doorInstruction.DoorDirection;

                if (clearCameraCut)
                {
                    if (doorInstruction.Opcode == EventScriptOpcode.door_camera)
                    {
                        var replacement = EventScriptBuilderInstruction.CreateDoor(newTarget.RoomId, newTarget.Entry, effectiveModel, effectiveDir);
                        ReplaceInstruction(doorInstruction, replacement);
                        return replacement;
                    }

                    if (doorInstruction.Opcode == EventScriptOpcode.UpCutDoor_Camera)
                    {
                        var replacement = new EventScriptBuilderInstruction(EventScriptOpcode.UpCutDoor)
                        {
                            TargetRoomId = newTarget.RoomId,
                            TargetEntry = newTarget.Entry,
                            DoorModelId = effectiveModel,
                            DoorDirection = effectiveDir,
                        };
                        replacement.SetByte(4, doorInstruction.GetByte(4));
                        replacement.SetInt16(5, doorInstruction.GetInt16(5));
                        ReplaceInstruction(doorInstruction, replacement);
                        return replacement;
                    }
                }
                else if (cameraCut.HasValue)
                {
                    if (doorInstruction.Opcode == EventScriptOpcode.door)
                    {
                        var replacement = EventScriptBuilderInstruction.CreateDoorCamera(newTarget.RoomId, newTarget.Entry, effectiveModel, effectiveDir, cameraCut.Value);
                        ReplaceInstruction(doorInstruction, replacement);
                        return replacement;
                    }

                    if (doorInstruction.Opcode == EventScriptOpcode.UpCutDoor)
                    {
                        var replacement = new EventScriptBuilderInstruction(EventScriptOpcode.UpCutDoor_Camera)
                        {
                            TargetRoomId = newTarget.RoomId,
                            TargetEntry = newTarget.Entry,
                            DoorModelId = effectiveModel,
                            DoorDirection = effectiveDir,
                            CameraCut = cameraCut.Value,
                        };
                        replacement.SetByte(4, doorInstruction.GetByte(4));
                        replacement.SetInt16(5, doorInstruction.GetInt16(5));
                        ReplaceInstruction(doorInstruction, replacement);
                        return replacement;
                    }

                    if (doorInstruction.Opcode == EventScriptOpcode.door_no_fade_out)
                        throw new InvalidOperationException("door_no_fade_out does not have a camera cut variant.");

                    doorInstruction.TargetRoomId = newTarget.RoomId;
                    doorInstruction.TargetEntry = newTarget.Entry;
                    doorInstruction.DoorModelId = effectiveModel;
                    doorInstruction.DoorDirection = effectiveDir;
                    doorInstruction.CameraCut = cameraCut.Value;
                    return doorInstruction;
                }

                doorInstruction.TargetRoomId = newTarget.RoomId;
                doorInstruction.TargetEntry = newTarget.Entry;
                doorInstruction.DoorModelId = effectiveModel;
                doorInstruction.DoorDirection = effectiveDir;
                return doorInstruction;
            }

            public EventScriptBuilderInstruction PatchDoorAtOffset(
                int offset,
                EventScriptDoorTarget newTarget,
                ushort? doorModelId = null,
                ushort? doorDirection = null,
                ushort? cameraCut = null,
                bool clearCameraCut = false)
            {
                var offsets = ComputeInstructionOffsets();
                foreach (var kvp in offsets)
                {
                    if (kvp.Value == offset)
                        return PatchDoor(kvp.Key, newTarget, doorModelId, doorDirection, cameraCut, clearCameraCut);
                }
                throw new ArgumentException($"No instruction starts at file offset 0x{offset:X}.", nameof(offset));
            }

            public int PatchDoorsByTarget(
                EventScriptDoorTarget oldTarget,
                EventScriptDoorTarget newTarget,
                ushort? doorModelId = null,
                ushort? doorDirection = null,
                ushort? cameraCut = null,
                bool clearCameraCut = false)
            {
                var matches = FindDoorsByTarget(oldTarget);
                for (var i = 0; i < matches.Count; i++)
                    PatchDoor(matches[i], newTarget, doorModelId, doorDirection, cameraCut, clearCameraCut);
                return matches.Count;
            }

            public int PatchDoors(IReadOnlyDictionary<EventScriptDoorTarget, EventScriptDoorTarget> targetMap, bool clearCameraCut = false)
            {
                if (targetMap == null)
                    throw new ArgumentNullException(nameof(targetMap));

                var pending = new List<KeyValuePair<EventScriptBuilderInstruction, EventScriptDoorTarget>>();
                for (var i = 0; i < Instructions.Count; i++)
                {
                    var insn = Instructions[i];
                    if (insn != null && insn.IsDoor && targetMap.TryGetValue(insn.DoorTarget, out var newTarget))
                        pending.Add(new KeyValuePair<EventScriptBuilderInstruction, EventScriptDoorTarget>(insn, newTarget));
                }

                for (var i = 0; i < pending.Count; i++)
                    PatchDoor(pending[i].Key, pending[i].Value, clearCameraCut: clearCameraCut);

                return pending.Count;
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
