using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// Formatting options for <see cref="EventScriptDisassembler"/>.
    /// </summary>
    public sealed class EventScriptDisassembleOptions
    {
        public bool IncludeOffsets { get; set; } = true;
        public bool IncludeRawBytes { get; set; } = false;
        public bool IncludeTriggers { get; set; } = true;
        public string NewLine { get; set; } = "\n";
    }

    /// <summary>
    /// Human-readable disassembler for Resident Evil 0 HD (<c>.bes2</c>) room scripts.
    /// </summary>
    public static class EventScriptDisassembler
    {
        public static string Disassemble(EventScriptFile file, EventScriptDisassembleOptions? options = null)
        {
            if (file == null)
                throw new ArgumentNullException(nameof(file));

            using (var writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                Disassemble(file, writer, options);
                return writer.ToString();
            }
        }

        public static void Disassemble(EventScriptFile file, TextWriter writer, EventScriptDisassembleOptions? options = null)
        {
            if (file == null)
                throw new ArgumentNullException(nameof(file));
            if (writer == null)
                throw new ArgumentNullException(nameof(writer));

            options = options ?? new EventScriptDisassembleOptions();
            var nl = options.NewLine ?? "\n";

            var labels = CollectLabels(file, out var triggersByOffset);

            if (options.IncludeTriggers)
            {
                writer.Write($"; Triggers ({file.Triggers.Count}){nl}");
                for (var i = 0; i < file.Triggers.Count; i++)
                {
                    writer.Write(";   ");
                    writer.Write(FormatTrigger(i, file.Triggers[i], labels));
                    writer.Write(nl);
                }
                if (file.Instructions.Count > 0)
                    writer.Write(nl);
            }

            for (var i = 0; i < file.Instructions.Count; i++)
            {
                var insn = file.Instructions[i];
                if (labels.TryGetValue(insn.Offset, out var label))
                {
                    writer.Write(label);
                    writer.Write(':');
                    if (options.IncludeTriggers && triggersByOffset.TryGetValue(insn.Offset, out var triggerIndices))
                    {
                        writer.Write(" ; ");
                        for (var t = 0; t < triggerIndices.Count; t++)
                        {
                            if (t > 0)
                                writer.Write(", ");
                            var ti = triggerIndices[t];
                            var tr = file.Triggers[ti];
                            var name = EventScriptConditionType.GetName(tr.ConditionType);
                            if (name != null)
                                writer.Write(string.Format(CultureInfo.InvariantCulture, "T{0:D2}: {1} (cond={2}, p1={3}, p2={4})", ti, name, tr.ConditionType, tr.Param1, tr.Param2));
                            else
                                writer.Write(string.Format(CultureInfo.InvariantCulture, "T{0:D2}: cond={1} (p1={2}, p2={3})", ti, tr.ConditionType, tr.Param1, tr.Param2));
                        }
                    }
                    writer.Write(nl);
                }

                writer.Write("  ");
                if (options.IncludeOffsets)
                {
                    writer.Write(string.Format(CultureInfo.InvariantCulture, "0x{0:X4}: ", insn.Offset));
                }
                if (options.IncludeRawBytes)
                {
                    writer.Write('[');
                    AppendHexBytes(writer, insn.Data.Span);
                    writer.Write("] ");
                }

                writer.Write(FormatInstruction(insn, labels));
                writer.Write(nl);

                if (EventScriptOpcodes.IsTerminatorOpcode(insn.Opcode) && i + 1 < file.Instructions.Count)
                    writer.Write(nl);
            }
        }

        public static string FormatTrigger(int index, EventScriptTrigger trigger, IReadOnlyDictionary<int, string>? labels = null)
        {
            var condName = EventScriptConditionType.GetName(trigger.ConditionType);
            var condPart = condName != null
                ? string.Format(CultureInfo.InvariantCulture, "cond={0} ({1})", trigger.ConditionType, condName)
                : string.Format(CultureInfo.InvariantCulture, "cond={0}", trigger.ConditionType);

            string offsetPart;
            if (trigger.IsDisabled)
            {
                offsetPart = "offset=<disabled>";
            }
            else if (trigger.CodeOffset <= int.MaxValue && labels != null && labels.TryGetValue((int)trigger.CodeOffset, out var label))
            {
                offsetPart = string.Format(CultureInfo.InvariantCulture, "offset={0} (0x{1:X4})", label, trigger.CodeOffset);
            }
            else
            {
                offsetPart = string.Format(CultureInfo.InvariantCulture, "offset=0x{0:X4}", trigger.CodeOffset);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "T{0:D2}: {1} {2} {3} {4}",
                index,
                condPart,
                offsetPart,
                FormatTriggerParam("p1", trigger.Param1, hexByte: trigger.ConditionType == EventScriptConditionType.EnemyDeathTypeAll),
                FormatTriggerParam("p2", trigger.Param2));
        }

        public static string FormatInstruction(EventScriptInstruction instruction, IReadOnlyDictionary<int, string>? labels = null)
        {
            return FormatInstructionCore(instruction.Info, instruction.Data.Span, labels, null);
        }

        public static string FormatInstruction(EventScriptBuilderInstruction instruction)
        {
            if (instruction == null)
                throw new ArgumentNullException(nameof(instruction));
            return FormatInstructionCore(instruction.Info, instruction.Data, null, instruction.BranchTarget);
        }

        private static string FormatInstructionCore(
            EventScriptOpcodeInfo info,
            ReadOnlySpan<byte> data,
            IReadOnlyDictionary<int, string>? labels,
            EventScriptBuilderInstruction? symbolicBranchTarget)
        {
            if (info.Operands.Count == 0)
                return info.Name;

            var sb = new StringBuilder();
            sb.Append(info.Name);
            sb.Append(' ');

            if (EventScriptOpcodes.IsDoorOpcode(info.Opcode))
            {
                var room = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(info.OperandOffsets[0]));
                var entry = data[info.OperandOffsets[1]];
                var model = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(info.OperandOffsets[2]));
                var dir = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(info.OperandOffsets[3]));
                sb.AppendFormat(CultureInfo.InvariantCulture, "room={0}, entry={1}, model={2}, dir={3}", room, entry, model, dir);

                if (info.Opcode == EventScriptOpcode.door_camera)
                {
                    var cut = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(info.OperandOffsets[4]));
                    sb.AppendFormat(CultureInfo.InvariantCulture, ", cut={0}", cut);
                }
                else if (info.Opcode == EventScriptOpcode.UpCutDoor)
                {
                    var u = data[info.OperandOffsets[4]];
                    var s = BinaryPrimitives.ReadInt16BigEndian(data.Slice(info.OperandOffsets[5]));
                    sb.AppendFormat(CultureInfo.InvariantCulture, ", {0}, {1}", u, s);
                }
                else if (info.Opcode == EventScriptOpcode.UpCutDoor_Camera)
                {
                    var u = data[info.OperandOffsets[4]];
                    var s = BinaryPrimitives.ReadInt16BigEndian(data.Slice(info.OperandOffsets[5]));
                    var cut = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(info.OperandOffsets[6]));
                    sb.AppendFormat(CultureInfo.InvariantCulture, ", {0}, {1}, cut={2}", u, s, cut);
                }

                return sb.ToString();
            }

            for (var i = 0; i < info.Operands.Count; i++)
            {
                if (i > 0)
                    sb.Append(", ");

                var offset = info.OperandOffsets[i];
                var type = info.Operands[i];
                if (i == info.TargetOperandIndex)
                {
                    if (symbolicBranchTarget != null)
                    {
                        sb.Append('<');
                        sb.Append(symbolicBranchTarget.Info.Name);
                        sb.Append('>');
                    }
                    else
                    {
                        var target = type == EventScriptOperandType.U4
                            ? BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset))
                            : BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset));
                        if (target != 0 && target <= int.MaxValue && labels != null && labels.TryGetValue((int)target, out var label))
                        {
                            sb.Append(label);
                        }
                        else
                        {
                            sb.AppendFormat(CultureInfo.InvariantCulture, "0x{0:X4}", target);
                        }
                    }
                    continue;
                }

                switch (type)
                {
                    case EventScriptOperandType.Rn:
                        sb.AppendFormat(CultureInfo.InvariantCulture, "r{0}", data[offset]);
                        break;
                    case EventScriptOperandType.Fn:
                        sb.AppendFormat(CultureInfo.InvariantCulture, "flag[{0}]", BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset)));
                        break;
                    case EventScriptOperandType.U1:
                        sb.Append(data[offset].ToString(CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.S1:
                        sb.Append(unchecked((sbyte)data[offset]).ToString(CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.U2:
                        sb.Append(BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset)).ToString(CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.S2:
                        sb.Append(BinaryPrimitives.ReadInt16BigEndian(data.Slice(offset)).ToString(CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.U4:
                    {
                        var v = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset));
                        if (v > 0xFFFF)
                            sb.AppendFormat(CultureInfo.InvariantCulture, "0x{0:X8}", v);
                        else
                            sb.Append(v.ToString(CultureInfo.InvariantCulture));
                        break;
                    }
                    case EventScriptOperandType.S4:
                        sb.Append(BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset)).ToString(CultureInfo.InvariantCulture));
                        break;
                    case EventScriptOperandType.F4:
                    {
                        var bits = BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset));
                        if (bits == unchecked((int)0x80000000))
                        {
                            sb.Append("-0");
                        }
                        else
                        {
                            var f = EventScriptInstruction.ReadSingleBigEndian(data.Slice(offset));
                            sb.Append(f.ToString("G", CultureInfo.InvariantCulture));
                        }
                        break;
                    }
                }
            }

            return sb.ToString();
        }

        private static Dictionary<int, string> CollectLabels(EventScriptFile file, out Dictionary<int, List<int>> triggersByOffset)
        {
            var labels = new Dictionary<int, string>();
            triggersByOffset = new Dictionary<int, List<int>>();

            for (var i = 0; i < file.Triggers.Count; i++)
            {
                var tr = file.Triggers[i];
                if (tr.IsDisabled || tr.CodeOffset > int.MaxValue)
                    continue;
                var off = (int)tr.CodeOffset;
                if (file.IndexOfInstructionAtOffset(off) == -1)
                    continue;

                if (!labels.ContainsKey(off))
                    labels.Add(off, FormatLabel(off));

                if (!triggersByOffset.TryGetValue(off, out var list))
                {
                    list = new List<int>();
                    triggersByOffset.Add(off, list);
                }
                list.Add(i);
            }

            foreach (var insn in file.Instructions)
            {
                if (!insn.HasBranchTarget)
                    continue;
                var target = insn.BranchTargetOffset!.Value;
                if (target == 0 || target > int.MaxValue)
                    continue;
                var off = (int)target;
                if (file.IndexOfInstructionAtOffset(off) != -1 && !labels.ContainsKey(off))
                    labels.Add(off, FormatLabel(off));
            }

            return labels;
        }

        private static string FormatLabel(int offset)
        {
            return string.Format(CultureInfo.InvariantCulture, "L_{0:X4}", offset);
        }

        private static string FormatTriggerParam(string name, uint value, bool hexByte = false)
        {
            if (value > 0xFFFF)
                return string.Format(CultureInfo.InvariantCulture, "{0}={1} (0x{1:X8})", name, value);
            if (hexByte && value <= 0xFF)
                return string.Format(CultureInfo.InvariantCulture, "{0}={1} (0x{1:X2})", name, value);
            return string.Format(CultureInfo.InvariantCulture, "{0}={1}", name, value);
        }

        private static void AppendHexBytes(TextWriter writer, ReadOnlySpan<byte> bytes)
        {
            for (var i = 0; i < bytes.Length; i++)
            {
                if (i > 0)
                    writer.Write(' ');
                writer.Write(bytes[i].ToString("X2", CultureInfo.InvariantCulture));
            }
        }
    }
}
