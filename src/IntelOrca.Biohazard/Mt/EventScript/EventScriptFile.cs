using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// A Resident Evil 0 HD room event script (<c>rEventScript</c>, <c>.bes2</c>).
    /// Scripts live loose under <c>nativePC/event/*.bes2</c> and packed inside
    /// <c>nativePC/arc/scene/*.arc</c>.
    /// </summary>
    /// <remarks>
    /// Layout (big-endian):
    /// <code>
    /// 0x00  u32              trigger count
    /// 0x04  u8[12]           padding (always zero in shipped scripts)
    /// 0x10  trigger[count]   16 bytes each, see <see cref="EventScriptTrigger"/>
    /// ...   instruction[]    variable-length big-endian bytecode to EOF, see <see cref="EventScriptInstruction"/>
    /// </code>
    /// </remarks>
    public sealed partial class EventScriptFile
    {
        public const int HeaderSize = 16;
        public const int TriggerSize = EventScriptTrigger.Size;

        private readonly EventScriptTrigger[] _triggers;
        private readonly EventScriptInstruction[] _instructions;
        private readonly Dictionary<int, int> _offsetToInstructionIndex;

        public ReadOnlyMemory<byte> Data { get; }
        public ReadOnlyMemory<byte> HeaderPadding => Data.Slice(4, 12);
        public int BytecodeOffset => HeaderSize + _triggers.Length * TriggerSize;

        public IReadOnlyList<EventScriptTrigger> Triggers => _triggers;
        public IReadOnlyList<EventScriptInstruction> Instructions => _instructions;

        public EventScriptFile(string path)
            : this(File.ReadAllBytes(path))
        {
        }

        public EventScriptFile(ReadOnlyMemory<byte> data)
        {
            Data = data;
            var span = data.Span;
            if (span.Length < HeaderSize)
                throw new InvalidDataException("bes2 file is too short.");

            var triggerCount = BinaryPrimitives.ReadUInt32BigEndian(span);
            if (triggerCount > (uint)(span.Length - HeaderSize) / TriggerSize)
                throw new InvalidDataException("bes2 trigger table is truncated.");

            _triggers = new EventScriptTrigger[triggerCount];
            var bytecodeOffset = HeaderSize + (int)triggerCount * TriggerSize;
            for (var i = 0; i < _triggers.Length; i++)
            {
                var trigger = new EventScriptTrigger(data.Slice(HeaderSize + i * TriggerSize, TriggerSize));
                if (trigger.CodeOffset != 0 &&
                    (trigger.CodeOffset < (uint)bytecodeOffset || trigger.CodeOffset >= (uint)span.Length))
                {
                    throw new InvalidDataException($"bes2 trigger {i} offset 0x{trigger.CodeOffset:X} lies outside bytecode.");
                }
                _triggers[i] = trigger;
            }

            var instructions = new List<EventScriptInstruction>();
            _offsetToInstructionIndex = new Dictionary<int, int>();

            var offset = bytecodeOffset;
            while (offset < span.Length)
            {
                if (span.Length - offset < 2)
                    throw new InvalidDataException($"bes2 instruction at 0x{offset:X} is truncated.");

                var opcodeId = BinaryPrimitives.ReadUInt16BigEndian(span.Slice(offset));
                var info = EventScriptOpcodes.TryGetInfo(opcodeId);
                if (info == null)
                    throw new InvalidDataException($"Unknown bes2 opcode 0x{opcodeId:X4} at 0x{offset:X}.");
                if (span.Length - offset < info.InstructionSize)
                    throw new InvalidDataException($"bes2 instruction {info.Name} (0x{opcodeId:X4}) at 0x{offset:X} is truncated.");

                _offsetToInstructionIndex.Add(offset, instructions.Count);
                instructions.Add(new EventScriptInstruction(offset, data.Slice(offset, info.InstructionSize)));
                offset += info.InstructionSize;
            }

            _instructions = instructions.ToArray();

            for (var i = 0; i < _triggers.Length; i++)
            {
                var codeOffset = _triggers[i].CodeOffset;
                if (codeOffset != 0 && !_offsetToInstructionIndex.ContainsKey((int)codeOffset))
                    throw new InvalidDataException($"bes2 trigger {i} offset 0x{codeOffset:X} does not point to an instruction boundary.");
            }
        }

        /// <summary>
        /// Gets the index in <see cref="Instructions"/> of the instruction starting at <paramref name="offset"/>,
        /// or -1 if no instruction begins at that file offset.
        /// </summary>
        public int IndexOfInstructionAtOffset(int offset)
        {
            return _offsetToInstructionIndex.TryGetValue(offset, out var index) ? index : -1;
        }

        public bool TryGetInstructionAtOffset(int offset, out EventScriptInstruction instruction)
        {
            if (_offsetToInstructionIndex.TryGetValue(offset, out var index))
            {
                instruction = _instructions[index];
                return true;
            }
            instruction = default;
            return false;
        }

        public string Disassemble(EventScriptDisassembleOptions? options = null)
        {
            return EventScriptDisassembler.Disassemble(this, options);
        }

        public IReadOnlyList<EventScriptInstruction> GetDoorInstructions()
        {
            var doors = new List<EventScriptInstruction>();
            for (var i = 0; i < _instructions.Length; i++)
            {
                if (_instructions[i].IsDoor)
                    doors.Add(_instructions[i]);
            }
            return doors;
        }

        /// <summary>
        /// Enumerates all door instructions in file order together with the sorted list of
        /// trigger indices whose control-flow graph can reach each door.
        /// </summary>
        public IReadOnlyList<EventScriptDoorInfo> GetDoors()
        {
            var doorTriggers = BuildDoorTriggerLookup();
            if (doorTriggers.Count == 0)
                return Array.Empty<EventScriptDoorInfo>();

            var result = new List<EventScriptDoorInfo>(doorTriggers.Count);
            for (var i = 0; i < _instructions.Length; i++)
            {
                if (doorTriggers.TryGetValue(i, out var triggers))
                    result.Add(new EventScriptDoorInfo(i, _instructions[i], triggers));
            }
            return result;
        }

        /// <summary>
        /// Analyzes one trigger's reachable control-flow graph, doors, flags, items, and character checks.
        /// </summary>
        public EventScriptTriggerAnalysis AnalyzeTrigger(int triggerIndex)
        {
            if ((uint)triggerIndex >= (uint)_triggers.Length)
                throw new ArgumentOutOfRangeException(nameof(triggerIndex));

            var doorTriggers = BuildDoorTriggerLookup();
            return EventScriptTriggerAnalysis.Analyze(this, triggerIndex, doorTriggers);
        }

        /// <summary>
        /// Analyzes every trigger in <see cref="Triggers"/> in table order.
        /// </summary>
        public IReadOnlyList<EventScriptTriggerAnalysis> AnalyzeTriggers()
        {
            if (_triggers.Length == 0)
                return Array.Empty<EventScriptTriggerAnalysis>();

            var doorTriggers = BuildDoorTriggerLookup();
            var result = new EventScriptTriggerAnalysis[_triggers.Length];
            for (var i = 0; i < _triggers.Length; i++)
                result[i] = EventScriptTriggerAnalysis.Analyze(this, i, doorTriggers);
            return result;
        }

        internal Dictionary<int, int[]> BuildDoorTriggerLookup()
        {
            var raw = new Dictionary<int, List<int>>();
            for (var i = 0; i < _instructions.Length; i++)
            {
                if (_instructions[i].IsDoor)
                    raw.Add(i, new List<int>());
            }

            if (raw.Count == 0)
                return new Dictionary<int, int[]>(0);

            var visited = new bool[_instructions.Length];
            var stack = new Stack<int>();

            for (var t = 0; t < _triggers.Length; t++)
            {
                var trigger = _triggers[t];
                if (trigger.IsDisabled || trigger.CodeOffset > int.MaxValue)
                    continue;

                var startIndex = IndexOfInstructionAtOffset((int)trigger.CodeOffset);
                if (startIndex == -1)
                    continue;

                Array.Clear(visited, 0, visited.Length);
                stack.Clear();
                CollectReachableInstructionIndices(startIndex, visited, stack);

                for (var i = 0; i < visited.Length; i++)
                {
                    if (visited[i] && raw.TryGetValue(i, out var triggers))
                        triggers.Add(t);
                }
            }

            var result = new Dictionary<int, int[]>(raw.Count);
            foreach (var kvp in raw)
                result.Add(kvp.Key, kvp.Value.ToArray());
            return result;
        }

        internal void CollectReachableInstructionIndices(int startIndex, bool[] visited, Stack<int> stack)
        {
            stack.Push(startIndex);
            while (stack.Count > 0)
            {
                var idx = stack.Pop();
                if ((uint)idx >= (uint)_instructions.Length || visited[idx])
                    continue;

                visited[idx] = true;
                var insn = _instructions[idx];

                if (insn.HasBranchTarget)
                {
                    var targetOffset = insn.BranchTargetOffset!.Value;
                    if (targetOffset != 0 && targetOffset <= int.MaxValue)
                    {
                        var targetIndex = IndexOfInstructionAtOffset((int)targetOffset);
                        if (targetIndex != -1 && !visited[targetIndex])
                            stack.Push(targetIndex);
                    }
                }

                if (!EventScriptOpcodes.IsTerminatorOpcode(insn.Opcode) &&
                    idx + 1 < _instructions.Length &&
                    !visited[idx + 1])
                {
                    stack.Push(idx + 1);
                }
            }
        }

        public EventScriptFile PatchDoorAtOffset(
            int offset,
            EventScriptDoorTarget newTarget,
            ushort? doorModelId = null,
            ushort? doorDirection = null,
            ushort? cameraCut = null,
            bool clearCameraCut = false)
        {
            var builder = ToBuilder();
            builder.PatchDoorAtOffset(offset, newTarget, doorModelId, doorDirection, cameraCut, clearCameraCut);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoorAtOffset(int offset, EventScriptDoorPatch patch)
        {
            var builder = ToBuilder();
            builder.PatchDoorAtOffset(offset, patch);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoorsAtOffsets(IReadOnlyDictionary<int, EventScriptDoorPatch> patchesByOffset)
        {
            var builder = ToBuilder();
            builder.PatchDoorsAtOffsets(patchesByOffset);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoorsAtOffsets(
            IReadOnlyDictionary<int, EventScriptDoorTarget> targetsByOffset,
            bool clearCameraCut = false)
        {
            var builder = ToBuilder();
            builder.PatchDoorsAtOffsets(targetsByOffset, clearCameraCut);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoorsByTarget(
            EventScriptDoorTarget oldTarget,
            EventScriptDoorTarget newTarget,
            ushort? doorModelId = null,
            ushort? doorDirection = null,
            ushort? cameraCut = null,
            bool clearCameraCut = false)
        {
            var builder = ToBuilder();
            builder.PatchDoorsByTarget(oldTarget, newTarget, doorModelId, doorDirection, cameraCut, clearCameraCut);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoorsByTarget(EventScriptDoorTarget oldTarget, EventScriptDoorPatch patch)
        {
            var builder = ToBuilder();
            builder.PatchDoorsByTarget(oldTarget, patch);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoors(
            IReadOnlyDictionary<EventScriptDoorTarget, EventScriptDoorTarget> targetMap,
            bool clearCameraCut = false)
        {
            var builder = ToBuilder();
            builder.PatchDoors(targetMap, clearCameraCut);
            return builder.ToEventScriptFile();
        }

        public EventScriptFile PatchDoors(IReadOnlyDictionary<EventScriptDoorTarget, EventScriptDoorPatch> patchMap)
        {
            var builder = ToBuilder();
            builder.PatchDoors(patchMap);
            return builder.ToEventScriptFile();
        }

        public Builder ToBuilder()
        {
            var builder = new Builder();
            HeaderPadding.Span.CopyTo(builder.HeaderPadding);

            foreach (var instruction in _instructions)
                builder.Instructions.Add(new EventScriptBuilderInstruction(instruction));

            foreach (var trigger in _triggers)
            {
                EventScriptBuilderInstruction? target = null;
                if (trigger.CodeOffset != 0 &&
                    trigger.CodeOffset <= int.MaxValue &&
                    _offsetToInstructionIndex.TryGetValue((int)trigger.CodeOffset, out var targetIndex))
                {
                    target = builder.Instructions[targetIndex];
                }
                builder.Triggers.Add(new EventScriptBuilderTrigger(trigger, target));
            }

            for (var i = 0; i < _instructions.Length; i++)
            {
                var instruction = _instructions[i];
                if (instruction.HasBranchTarget)
                {
                    var targetOffset = instruction.BranchTargetOffset!.Value;
                    if (targetOffset != 0 &&
                        targetOffset <= int.MaxValue &&
                        _offsetToInstructionIndex.TryGetValue((int)targetOffset, out var targetIndex))
                    {
                        builder.Instructions[i].BranchTarget = builder.Instructions[targetIndex];
                    }
                }
            }

            return builder;
        }
    }
}
