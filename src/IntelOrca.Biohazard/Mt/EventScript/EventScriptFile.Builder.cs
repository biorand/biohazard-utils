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

            public EventScriptBuilderInstruction PatchDoor(
                EventScriptBuilderInstruction doorInstruction,
                EventScriptDoorPatch patch)
            {
                if (doorInstruction == null)
                    throw new ArgumentNullException(nameof(doorInstruction));
                ValidatePatchForInstruction(doorInstruction, patch, nameof(patch));
                return PatchDoor(doorInstruction, patch.Target, patch.DoorModelId, patch.DoorDirection, patch.CameraCut, patch.ClearCameraCut);
            }

            /// <summary>
            /// Patches the door instruction at <paramref name="offset"/> in this builder's current layout.
            /// </summary>
            /// <remarks>
            /// <paramref name="offset"/> is resolved against <see cref="ComputeInstructionOffsets"/> at the
            /// moment of the call. Converting between <c>door</c> and <c>door_camera</c> (or
            /// <c>UpCutDoor</c> and <c>UpCutDoor_Camera</c>) changes instruction length by 2 bytes and
            /// shifts subsequent layout offsets. When patching multiple doors using original file offsets
            /// from an unpatched <see cref="EventScriptFile"/>, use
            /// <see cref="PatchDoorsAtOffsets(IReadOnlyDictionary{int, EventScriptDoorPatch})"/> so all
            /// instructions are resolved before any mutation is applied.
            /// </remarks>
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

            /// <summary>
            /// Patches the door instruction at <paramref name="offset"/> in this builder's current layout.
            /// See <see cref="PatchDoorsAtOffsets(IReadOnlyDictionary{int, EventScriptDoorPatch})"/> when
            /// patching multiple doors using original file offsets.
            /// </summary>
            public EventScriptBuilderInstruction PatchDoorAtOffset(int offset, EventScriptDoorPatch patch)
            {
                var offsets = ComputeInstructionOffsets();
                foreach (var kvp in offsets)
                {
                    if (kvp.Value == offset)
                    {
                        ValidatePatchForInstruction(kvp.Key, patch, nameof(patch), offset);
                        return PatchDoor(kvp.Key, patch.Target, patch.DoorModelId, patch.DoorDirection, patch.CameraCut, patch.ClearCameraCut);
                    }
                }
                throw new ArgumentException($"No instruction starts at file offset 0x{offset:X}.", nameof(offset));
            }

            /// <summary>
            /// Resolves every door instruction referenced by <paramref name="patchesByOffset"/> against the
            /// builder's current layout before applying any mutations, so <c>door</c> &lt;-&gt; <c>door_camera</c>
            /// length changes never shift subsequent offset lookups in the batch.
            /// </summary>
            /// <remarks>
            /// When <see cref="EventScriptDoorPatch.ExpectedTarget"/> is set, each resolved door instruction is
            /// verified against its expected original target during the resolve pass before any mutation occurs.
            /// </remarks>
            /// <returns>
            /// A map from each original key in <paramref name="patchesByOffset"/> to the resulting
            /// <see cref="EventScriptBuilderInstruction"/> in <see cref="Instructions"/>.
            /// </returns>
            public IReadOnlyDictionary<int, EventScriptBuilderInstruction> PatchDoorsAtOffsets(
                IReadOnlyDictionary<int, EventScriptDoorPatch> patchesByOffset)
            {
                if (patchesByOffset == null)
                    throw new ArgumentNullException(nameof(patchesByOffset));
                if (patchesByOffset.Count == 0)
                    return new Dictionary<int, EventScriptBuilderInstruction>();

                var offsets = ComputeInstructionOffsets();
                var instructionByOffset = new Dictionary<int, EventScriptBuilderInstruction>(offsets.Count);
                foreach (var kvp in offsets)
                    instructionByOffset.Add(kvp.Value, kvp.Key);

                var resolved = new List<PendingOffsetPatch>(patchesByOffset.Count);
                foreach (var kvp in patchesByOffset)
                {
                    if (!instructionByOffset.TryGetValue(kvp.Key, out var insn))
                        throw new ArgumentException($"No instruction starts at file offset 0x{kvp.Key:X}.", nameof(patchesByOffset));

                    ValidatePatchForInstruction(insn, kvp.Value, nameof(patchesByOffset), kvp.Key);
                    resolved.Add(new PendingOffsetPatch(kvp.Key, insn, kvp.Value));
                }

                var result = new Dictionary<int, EventScriptBuilderInstruction>(resolved.Count);
                for (var i = 0; i < resolved.Count; i++)
                {
                    var item = resolved[i];
                    var updated = PatchDoor(
                        item.Instruction,
                        item.Patch.Target,
                        item.Patch.DoorModelId,
                        item.Patch.DoorDirection,
                        item.Patch.CameraCut,
                        item.Patch.ClearCameraCut);
                    result.Add(item.Offset, updated);
                }
                return result;
            }

            /// <summary>
            /// Resolves every door instruction referenced by <paramref name="targetsByOffset"/> against the
            /// builder's current layout before applying any mutations.
            /// </summary>
            public IReadOnlyDictionary<int, EventScriptBuilderInstruction> PatchDoorsAtOffsets(
                IReadOnlyDictionary<int, EventScriptDoorTarget> targetsByOffset,
                bool clearCameraCut = false)
            {
                if (targetsByOffset == null)
                    throw new ArgumentNullException(nameof(targetsByOffset));

                var patches = new Dictionary<int, EventScriptDoorPatch>(targetsByOffset.Count);
                foreach (var kvp in targetsByOffset)
                    patches.Add(kvp.Key, new EventScriptDoorPatch(kvp.Value, clearCameraCut: clearCameraCut));

                return PatchDoorsAtOffsets(patches);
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

            public int PatchDoorsByTarget(EventScriptDoorTarget oldTarget, EventScriptDoorPatch patch)
            {
                var matches = FindDoorsByTarget(oldTarget);
                for (var i = 0; i < matches.Count; i++)
                    ValidatePatchForInstruction(matches[i], patch, nameof(patch));

                for (var i = 0; i < matches.Count; i++)
                    PatchDoor(matches[i], patch);
                return matches.Count;
            }

            /// <summary>
            /// Non-cascadingly rewrites all doors whose current <see cref="EventScriptBuilderInstruction.DoorTarget"/>
            /// appears in <paramref name="targetMap"/>.
            /// </summary>
            /// <remarks>
            /// When <paramref name="clearCameraCut"/> is <see langword="false"/>, any remapped <c>door_camera</c>
            /// instruction retains its original camera cut index. For example, shipped <c>tr0f.bes2</c> at
            /// <c>0x011C</c> (<c>tr0f -&gt; tr11:1</c>) uses <c>door_camera cut=4</c> (whereas <c>0x0193</c>
            /// and <c>0x01FF</c> to <c>tr11:0</c> use <c>cut=0</c>); leaving <c>cut=4</c> intact when
            /// rewiring to a room with fewer than five cameras can point at an invalid camera. Pass
            /// <paramref name="clearCameraCut"/> as <see langword="true"/> or use
            /// <see cref="PatchDoors(IReadOnlyDictionary{EventScriptDoorTarget, EventScriptDoorPatch})"/>
            /// for per-target camera-cut control.
            /// </remarks>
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

            /// <summary>
            /// Non-cascadingly rewrites all doors whose current <see cref="EventScriptBuilderInstruction.DoorTarget"/>
            /// appears in <paramref name="patchMap"/>, allowing per-target model, direction, and camera-cut overrides.
            /// </summary>
            public int PatchDoors(IReadOnlyDictionary<EventScriptDoorTarget, EventScriptDoorPatch> patchMap)
            {
                if (patchMap == null)
                    throw new ArgumentNullException(nameof(patchMap));

                var pending = new List<PendingTargetPatch>();
                for (var i = 0; i < Instructions.Count; i++)
                {
                    var insn = Instructions[i];
                    if (insn != null && insn.IsDoor && patchMap.TryGetValue(insn.DoorTarget, out var patch))
                    {
                        ValidatePatchForInstruction(insn, patch, nameof(patchMap));
                        pending.Add(new PendingTargetPatch(insn, patch));
                    }
                }

                for (var i = 0; i < pending.Count; i++)
                    PatchDoor(pending[i].Instruction, pending[i].Patch);

                return pending.Count;
            }

            private static void ValidatePatchForInstruction(
                EventScriptBuilderInstruction doorInstruction,
                EventScriptDoorPatch patch,
                string paramName,
                int? offset = null)
            {
                if (!doorInstruction.IsDoor)
                {
                    var message = offset.HasValue
                        ? $"Instruction {doorInstruction.Info.Name} at file offset 0x{offset.Value:X} is not a door opcode."
                        : $"Instruction {doorInstruction.Info.Name} is not a door opcode.";
                    throw new ArgumentException(message, paramName);
                }
                if (patch.CameraCut.HasValue && patch.ClearCameraCut)
                    throw new ArgumentException("Cannot specify both cameraCut and clearCameraCut.", paramName);
                if (patch.ExpectedTarget.HasValue && doorInstruction.DoorTarget != patch.ExpectedTarget.Value)
                {
                    var location = offset.HasValue
                        ? $"Door at file offset 0x{offset.Value:X}"
                        : "Door instruction";
                    throw new InvalidOperationException(
                        $"{location} targets ({doorInstruction.DoorTarget}), expected ({patch.ExpectedTarget.Value}).");
                }
                if (patch.CameraCut.HasValue && doorInstruction.Opcode == EventScriptOpcode.door_no_fade_out)
                    throw new InvalidOperationException("door_no_fade_out does not have a camera cut variant.");
            }

            private readonly struct PendingOffsetPatch
            {
                public int Offset { get; }
                public EventScriptBuilderInstruction Instruction { get; }
                public EventScriptDoorPatch Patch { get; }

                public PendingOffsetPatch(int offset, EventScriptBuilderInstruction instruction, EventScriptDoorPatch patch)
                {
                    Offset = offset;
                    Instruction = instruction;
                    Patch = patch;
                }
            }

            private readonly struct PendingTargetPatch
            {
                public EventScriptBuilderInstruction Instruction { get; }
                public EventScriptDoorPatch Patch { get; }

                public PendingTargetPatch(EventScriptBuilderInstruction instruction, EventScriptDoorPatch patch)
                {
                    Instruction = instruction;
                    Patch = patch;
                }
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
