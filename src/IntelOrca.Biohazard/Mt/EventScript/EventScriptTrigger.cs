using System;
using System.Buffers.Binary;
using System.Diagnostics;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// A 16-byte trigger table entry of an <see cref="EventScriptFile"/>.
    /// </summary>
    /// <remarks>
    /// Layout (big-endian):
    /// <code>
    /// 0x00  u32  condition type (0..44, indexing 0xD97368 in re0hd.exe)
    /// 0x04  u32  absolute file offset into bytecode (0 = disabled)
    /// 0x08  u32  param1 (condition-specific, typically zone index in *b.evc2 or entry index)
    /// 0x0C  u32  param2 (condition-specific, e.g. item id or 0x20000/0x30000)
    /// </code>
    /// </remarks>
    [DebuggerDisplay("{ToString(),nq}")]
    public readonly struct EventScriptTrigger
    {
        public const int Size = 16;

        internal const int OffsetConditionType = 0x00;
        internal const int OffsetCodeOffset = 0x04;
        internal const int OffsetParam1 = 0x08;
        internal const int OffsetParam2 = 0x0C;

        /// <summary>
        /// The trigger entry as stored in the file, always <see cref="Size"/> bytes.
        /// </summary>
        public ReadOnlyMemory<byte> Data { get; }

        public EventScriptTrigger(ReadOnlyMemory<byte> data)
        {
            if (data.Length != Size)
                throw new ArgumentException($"An event script trigger is {Size} bytes.", nameof(data));
            Data = data;
        }

        private ReadOnlySpan<byte> Span => Data.Span;

        /// <summary>
        /// Trigger condition evaluator index (<c>0..44</c>), see <see cref="EventScriptConditionType"/>.
        /// </summary>
        public uint ConditionType => BinaryPrimitives.ReadUInt32BigEndian(Span.Slice(OffsetConditionType));

        /// <summary>
        /// Absolute byte offset from the start of the <c>.bes2</c> file, or <c>0</c> if disabled.
        /// </summary>
        public uint CodeOffset => BinaryPrimitives.ReadUInt32BigEndian(Span.Slice(OffsetCodeOffset));

        public uint Param1 => BinaryPrimitives.ReadUInt32BigEndian(Span.Slice(OffsetParam1));
        public uint Param2 => BinaryPrimitives.ReadUInt32BigEndian(Span.Slice(OffsetParam2));

        public bool IsDisabled => CodeOffset == 0;

        internal static string Describe(uint conditionType, uint codeOffset, uint param1, uint param2)
        {
            var name = EventScriptConditionType.GetName(conditionType);
            var condStr = name != null ? $"{name} ({conditionType})" : $"cond {conditionType}";
            var offsetStr = codeOffset == 0 ? "<disabled>" : $"0x{codeOffset:X4}";
            return $"{condStr} -> {offsetStr} (p1={param1}, p2={param2})";
        }

        public override string ToString() => Describe(ConditionType, CodeOffset, Param1, Param2);
    }
}
