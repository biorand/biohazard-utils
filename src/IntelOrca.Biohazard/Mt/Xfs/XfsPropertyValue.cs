using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// Value payload for one property on an <see cref="XfsObject"/>.
    /// </summary>
    public sealed class XfsPropertyValue
    {
        public XfsPropertyDefinition Definition { get; }
        public string Name => Definition.Name;
        public XfsPropertyType Type => Definition.Type;
        public int Count { get; }
        public ReadOnlyMemory<byte> RawData { get; }
        public IReadOnlyList<XfsObject?> Objects { get; }
        public IReadOnlyList<string> Strings { get; }
        public IReadOnlyList<XfsResourceReference> Resources { get; }

        private XfsPropertyValue(
            XfsPropertyDefinition definition,
            int count,
            ReadOnlyMemory<byte> rawData,
            IReadOnlyList<XfsObject?> objects,
            IReadOnlyList<string> strings,
            IReadOnlyList<XfsResourceReference> resources)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Count = count;
            RawData = rawData;
            Objects = objects;
            Strings = strings;
            Resources = resources;
        }

        internal static XfsPropertyValue FromRawData(XfsPropertyDefinition definition, int count, ReadOnlyMemory<byte> rawData)
        {
            return new XfsPropertyValue(
                definition,
                count,
                rawData,
                Array.Empty<XfsObject?>(),
                Array.Empty<string>(),
                Array.Empty<XfsResourceReference>());
        }

        internal static XfsPropertyValue FromObjects(XfsPropertyDefinition definition, IReadOnlyList<XfsObject?> objects)
        {
            return new XfsPropertyValue(
                definition,
                objects.Count,
                ReadOnlyMemory<byte>.Empty,
                objects,
                Array.Empty<string>(),
                Array.Empty<XfsResourceReference>());
        }

        internal static XfsPropertyValue FromStrings(XfsPropertyDefinition definition, IReadOnlyList<string> strings)
        {
            return new XfsPropertyValue(
                definition,
                strings.Count,
                ReadOnlyMemory<byte>.Empty,
                Array.Empty<XfsObject?>(),
                strings,
                Array.Empty<XfsResourceReference>());
        }

        internal static XfsPropertyValue FromResources(XfsPropertyDefinition definition, IReadOnlyList<XfsResourceReference> resources)
        {
            return new XfsPropertyValue(
                definition,
                resources.Count,
                ReadOnlyMemory<byte>.Empty,
                Array.Empty<XfsObject?>(),
                Array.Empty<string>(),
                resources);
        }

        public ReadOnlySpan<byte> GetElementBytes(int index = 0)
        {
            if (Definition.IsObject || Type == XfsPropertyType.String || Type == XfsPropertyType.Custom)
                throw new InvalidDataException($"Property '{Name}' ({Type}) does not store fixed-size raw elements.");
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            int elementSize = Definition.ElementSize;
            if (elementSize == 0)
                return ReadOnlySpan<byte>.Empty;

            var offset = (long)index * elementSize;
            if (offset + elementSize > RawData.Length)
                throw new InvalidDataException($"Property '{Name}' element {index} exceeds raw payload length.");

            return RawData.Span.Slice((int)offset, elementSize);
        }

        private ReadOnlySpan<byte> GetElementSpan(int index, int requiredBytes)
        {
            var span = GetElementBytes(index);
            if (span.Length < requiredBytes)
                throw new InvalidDataException($"Property '{Name}' element size ({span.Length} bytes) is smaller than required ({requiredBytes} bytes).");
            return span;
        }

        public bool GetBool(int index = 0) => GetElementSpan(index, 1)[0] != 0;

        public sbyte GetSByte(int index = 0) => unchecked((sbyte)GetElementSpan(index, 1)[0]);

        public byte GetByte(int index = 0) => GetElementSpan(index, 1)[0];

        public short GetInt16(int index = 0) => BinaryPrimitives.ReadInt16LittleEndian(GetElementSpan(index, 2));

        public ushort GetUInt16(int index = 0) => BinaryPrimitives.ReadUInt16LittleEndian(GetElementSpan(index, 2));

        public int GetInt32(int index = 0) => BinaryPrimitives.ReadInt32LittleEndian(GetElementSpan(index, 4));

        public uint GetUInt32(int index = 0) => BinaryPrimitives.ReadUInt32LittleEndian(GetElementSpan(index, 4));

        public long GetInt64(int index = 0) => BinaryPrimitives.ReadInt64LittleEndian(GetElementSpan(index, 8));

        public ulong GetUInt64(int index = 0) => BinaryPrimitives.ReadUInt64LittleEndian(GetElementSpan(index, 8));

        public float GetSingle(int index = 0) => ReadSingle(GetElementSpan(index, 4));

        public double GetDouble(int index = 0) => ReadDouble(GetElementSpan(index, 8));

        public XfsPoint GetPoint(int index = 0)
        {
            var span = GetElementSpan(index, 8);
            return new XfsPoint(
                BinaryPrimitives.ReadInt32LittleEndian(span),
                BinaryPrimitives.ReadInt32LittleEndian(span.Slice(4)));
        }

        public Vector3 GetVector3(int index = 0)
        {
            var span = GetElementSpan(index, 12);
            return new Vector3(
                ReadSingle(span),
                ReadSingle(span.Slice(4)),
                ReadSingle(span.Slice(8)));
        }

        public Vector4 GetVector4(int index = 0)
        {
            var span = GetElementSpan(index, 16);
            return new Vector4(
                ReadSingle(span),
                ReadSingle(span.Slice(4)),
                ReadSingle(span.Slice(8)),
                ReadSingle(span.Slice(12)));
        }

        public string GetString(int index = 0)
        {
            if (Type != XfsPropertyType.String)
                throw new InvalidDataException($"Property '{Name}' is {Type}, expected {XfsPropertyType.String}.");
            if ((uint)index >= (uint)Strings.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return Strings[index];
        }

        public XfsResourceReference GetResource(int index = 0)
        {
            if (Type != XfsPropertyType.Custom)
                throw new InvalidDataException($"Property '{Name}' is {Type}, expected {XfsPropertyType.Custom}.");
            if ((uint)index >= (uint)Resources.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return Resources[index];
        }

        public XfsObject? GetObjectOrNull(int index = 0)
        {
            if (!Definition.IsObject)
                throw new InvalidDataException($"Property '{Name}' ({Type}) is not an object property.");
            if ((uint)index >= (uint)Objects.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return Objects[index];
        }

        public XfsObject GetObject(int index = 0)
        {
            return GetObjectOrNull(index) ?? throw new InvalidDataException($"Property '{Name}' element {index} is null.");
        }

        public int[] GetInt32Array()
        {
            EnsureRawArraySize(4);
            var result = new int[Count];
            for (var i = 0; i < result.Length; i++)
                result[i] = GetInt32(i);
            return result;
        }

        public ushort[] GetUInt16Array()
        {
            EnsureRawArraySize(2);
            var result = new ushort[Count];
            for (var i = 0; i < result.Length; i++)
                result[i] = GetUInt16(i);
            return result;
        }

        private void EnsureRawArraySize(int requiredBytes)
        {
            if (Definition.IsObject || Type == XfsPropertyType.String || Type == XfsPropertyType.Custom)
                throw new InvalidDataException($"Property '{Name}' ({Type}) does not store fixed-size raw elements.");
            if (Definition.ElementSize < requiredBytes)
                throw new InvalidDataException($"Property '{Name}' element size ({Definition.ElementSize} bytes) is smaller than required ({requiredBytes} bytes).");
            if ((long)Count * Definition.ElementSize > RawData.Length)
                throw new InvalidDataException($"Property '{Name}' array payload ({Count} x {Definition.ElementSize} bytes) exceeds raw payload length ({RawData.Length} bytes).");
        }

        private static unsafe float ReadSingle(ReadOnlySpan<byte> span)
        {
            var bits = BinaryPrimitives.ReadInt32LittleEndian(span);
            return *(float*)&bits;
        }

        private static unsafe double ReadDouble(ReadOnlySpan<byte> span)
        {
            var bits = BinaryPrimitives.ReadInt64LittleEndian(span);
            return *(double*)&bits;
        }

        public override string ToString() => $"{Name}: {Type}[{Count}]";
    }
}
