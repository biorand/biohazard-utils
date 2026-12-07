using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// Reader for Capcom MT Framework binary XFS v15 files (such as <c>.bscn</c>, <c>.evc2</c>,
    /// <c>.bds2</c>, <c>.efcc</c>, <c>.epv</c>, <c>.msd</c>, and <c>.tde</c> in Resident Evil 0 HD).
    /// </summary>
    /// <remarks>
    /// Layout (little-endian):
    /// <code>
    /// 0x00  char[4]  magic "XFS\0"
    /// 0x04  u16      version (15)
    /// 0x06  u16      minor version
    /// 0x08  u32      object count (instances serialized in body)
    /// 0x0C  u32      reserved (0)
    /// 0x10  u32      class count
    /// 0x14  u32      schema size in bytes
    /// 0x18  u32[classCount]  class offsets relative to 0x18
    /// ...   class descriptors (u32 typeHash, u32 propCount &amp; flags, propCount x 0x18-byte descriptors) + NUL-terminated names
    /// 0x18 + schemaSize  root object tree
    /// </code>
    /// </remarks>
    public sealed class XfsFile
    {
        public const uint Magic = 0x00534658; // "XFS\0"
        public const ushort SupportedVersion = 15;
        public const int HeaderSize = 0x18;
        public const int PropertyDefinitionSize = 0x18;
        public const int MaxClasses = 4096;
        public const int MaxDepth = 64;

        private readonly XfsClassDefinition[] _classes;

        public ReadOnlyMemory<byte> Data { get; }
        public ushort Version { get; }
        public ushort MinorVersion { get; }
        public uint ObjectCount { get; }
        public uint Reserved { get; }
        public int SchemaSize { get; }
        public IReadOnlyList<XfsClassDefinition> Classes => _classes;
        public XfsObject Root { get; }

        public XfsFile(string path)
            : this(File.ReadAllBytes(path))
        {
        }

        public XfsFile(ReadOnlyMemory<byte> data)
        {
            Data = data;
            var span = data.Span;
            if (span.Length < HeaderSize)
                throw new InvalidDataException("XFS file is too short.");
            if (BinaryPrimitives.ReadUInt32LittleEndian(span) != Magic)
                throw new InvalidDataException("Invalid XFS magic.");

            Version = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(4));
            if (Version != SupportedVersion)
                throw new NotSupportedException($"XFS version {Version} is not supported.");

            MinorVersion = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(6));
            ObjectCount = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(8));
            Reserved = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(0x0C));

            var classCount = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(0x10));
            var schemaSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(0x14));
            if (classCount == 0 || classCount > MaxClasses)
                throw new InvalidDataException($"Invalid XFS class count {classCount}.");
            if (schemaSize > (uint)(span.Length - HeaderSize) || schemaSize < (ulong)classCount * 4)
                throw new InvalidDataException($"Invalid XFS schema size 0x{schemaSize:X}.");

            SchemaSize = (int)schemaSize;
            var schemaEnd = HeaderSize + SchemaSize;
            _classes = ReadSchema(span, (int)classCount, schemaSize, schemaEnd);

            Root = ReadObject(data, schemaEnd, span.Length, allowNull: false, depth: 0, out var rootEnd)
                ?? throw new InvalidDataException("XFS root object cannot be null.");

            if (rootEnd != span.Length)
                throw new InvalidDataException($"XFS file has {span.Length - rootEnd} unexpected trailing bytes.");
        }

        private static XfsClassDefinition[] ReadSchema(ReadOnlySpan<byte> span, int classCount, uint schemaSize, int schemaEnd)
        {
            var classes = new XfsClassDefinition[classCount];
            for (var ci = 0; ci < classCount; ci++)
            {
                var classOffset = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(HeaderSize + ci * 4));
                if (classOffset > schemaSize || schemaSize - classOffset < 8)
                    throw new InvalidDataException($"XFS class {ci} offset 0x{classOffset:X} lies outside the schema.");

                var classPos = HeaderSize + (int)classOffset;
                var typeHash = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(classPos));
                var rawPropCount = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(classPos + 4));
                var propCount = (int)(rawPropCount & 0x7FFF);
                var flags = rawPropCount >> 15;

                if ((ulong)propCount * PropertyDefinitionSize > (ulong)(schemaSize - classOffset - 8))
                    throw new InvalidDataException($"XFS class {ci} (0x{typeHash:X8}) property table exceeds schema bounds.");

                var props = propCount == 0 ? Array.Empty<XfsPropertyDefinition>() : new XfsPropertyDefinition[propCount];
                for (var pi = 0; pi < propCount; pi++)
                {
                    var defPos = classPos + 8 + pi * PropertyDefinitionSize;
                    var nameOffset = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(defPos));
                    var propType = (XfsPropertyType)span[defPos + 4];
                    var attributes = span[defPos + 5];
                    var elementSize = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(defPos + 6));

                    if (nameOffset >= schemaSize)
                        throw new InvalidDataException($"XFS class {ci} property {pi} name offset 0x{nameOffset:X} lies outside the schema.");

                    var name = ReadAsciiStringZ(span, HeaderSize + (int)nameOffset, schemaEnd, out _);
                    if (TryGetExpectedWireSize(propType, out var expectedSize) && elementSize != expectedSize)
                        throw new InvalidDataException($"XFS class {ci} property '{name}' ({propType}) has element size {elementSize}, expected {expectedSize}.");

                    props[pi] = new XfsPropertyDefinition(name, propType, attributes, elementSize);
                }

                classes[ci] = new XfsClassDefinition(typeHash, flags, props);
            }
            return classes;
        }

        private XfsObject? ReadObject(ReadOnlyMemory<byte> data, int pos, int limit, bool allowNull, int depth, out int nextPos)
        {
            if (depth >= MaxDepth)
                throw new InvalidDataException($"XFS object nesting exceeds maximum depth {MaxDepth}.");

            var span = data.Span;
            if (limit - pos < 4)
                throw new InvalidDataException($"XFS object header at 0x{pos:X} is truncated.");

            var classWord = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(pos));
            var objectId = BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(pos + 2));
            if ((classWord & 1) == 0)
            {
                if (allowNull && classWord == 0 && objectId == 0)
                {
                    nextPos = pos + 4;
                    return null;
                }
                throw new InvalidDataException($"Invalid XFS object header word 0x{classWord:X4} (id=0x{objectId:X4}) at 0x{pos:X}.");
            }

            if (limit - pos < 8)
                throw new InvalidDataException($"XFS object size at 0x{pos:X} is truncated.");

            var objSize = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(pos + 4));
            var classIndex = classWord >> 1;
            if ((uint)classIndex >= (uint)_classes.Length)
                throw new InvalidDataException($"XFS object at 0x{pos:X} references invalid class index {classIndex}.");
            if (objSize < 4 || objSize > (uint)(limit - (pos + 4)))
                throw new InvalidDataException($"XFS object at 0x{pos:X} has invalid size 0x{objSize:X}.");

            var end = pos + 4 + (int)objSize;
            var p = pos + 8;
            var cls = _classes[classIndex];
            var props = cls.Properties;
            var values = props.Count == 0 ? Array.Empty<XfsPropertyValue>() : new XfsPropertyValue[props.Count];

            for (var i = 0; i < props.Count; i++)
            {
                var prop = props[i];
                if (end - p < 4)
                    throw new InvalidDataException($"XFS property '{prop.Name}' count at 0x{p:X} is truncated.");

                var rawCount = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(p));
                p += 4;
                if (rawCount > int.MaxValue)
                    throw new InvalidDataException($"XFS property '{prop.Name}' count {rawCount} is out of range.");

                var count = (int)rawCount;
                switch (prop.Type)
                {
                    case XfsPropertyType.Class:
                    case XfsPropertyType.ClassRef:
                    {
                        if (count > (end - p) / 4)
                            throw new InvalidDataException($"XFS object array '{prop.Name}' count {count} exceeds remaining object bytes.");
                        var allowChildNull = prop.Type == XfsPropertyType.ClassRef;
                        var objs = count == 0 ? Array.Empty<XfsObject?>() : new XfsObject?[count];
                        for (var k = 0; k < count; k++)
                            objs[k] = ReadObject(data, p, end, allowChildNull, depth + 1, out p);
                        values[i] = XfsPropertyValue.FromObjects(prop, objs);
                        break;
                    }
                    case XfsPropertyType.String:
                    {
                        if (count > end - p)
                            throw new InvalidDataException($"XFS string array '{prop.Name}' count {count} exceeds remaining object bytes.");
                        var strs = count == 0 ? Array.Empty<string>() : new string[count];
                        for (var k = 0; k < count; k++)
                            strs[k] = ReadAsciiStringZ(span, p, end, out p);
                        values[i] = XfsPropertyValue.FromStrings(prop, strs);
                        break;
                    }
                    case XfsPropertyType.Custom:
                    {
                        if (count > end - p)
                            throw new InvalidDataException($"XFS custom array '{prop.Name}' count {count} exceeds remaining object bytes.");
                        var refs = count == 0 ? Array.Empty<XfsResourceReference>() : new XfsResourceReference[count];
                        for (var k = 0; k < count; k++)
                        {
                            if (p >= end)
                                throw new InvalidDataException($"XFS custom property '{prop.Name}' is truncated.");
                            var tag = span[p++];
                            if (tag != 2)
                                throw new InvalidDataException($"Unsupported XFS custom property tag 0x{tag:X2} in '{prop.Name}' at 0x{p - 1:X}.");
                            var typeName = ReadAsciiStringZ(span, p, end, out p);
                            var path = ReadAsciiStringZ(span, p, end, out p);
                            refs[k] = new XfsResourceReference(tag, typeName, path);
                        }
                        values[i] = XfsPropertyValue.FromResources(prop, refs);
                        break;
                    }
                    default:
                    {
                        if (rawCount > 0 && prop.ElementSize == 0)
                            throw new InvalidDataException($"XFS property '{prop.Name}' has count {rawCount} with zero element size.");
                        var byteLength = (ulong)rawCount * prop.ElementSize;
                        if (byteLength > (ulong)(end - p))
                            throw new InvalidDataException($"XFS property '{prop.Name}' payload ({byteLength} bytes) exceeds remaining object bytes.");
                        var raw = data.Slice(p, (int)byteLength);
                        p += (int)byteLength;
                        values[i] = XfsPropertyValue.FromRawData(prop, count, raw);
                        break;
                    }
                }
            }

            if (p != end)
                throw new InvalidDataException($"XFS object 0x{cls.TypeHash:X8} at 0x{pos:X} has {end - p} unread bytes.");

            nextPos = end;
            return new XfsObject(classIndex, cls, objectId, values);
        }

        private static bool TryGetExpectedWireSize(XfsPropertyType type, out ushort size)
        {
            switch (type)
            {
                case XfsPropertyType.Bool:
                case XfsPropertyType.S8:
                case XfsPropertyType.U8:
                    size = 1;
                    return true;
                case XfsPropertyType.S16:
                case XfsPropertyType.U16:
                    size = 2;
                    return true;
                case XfsPropertyType.S32:
                case XfsPropertyType.U32:
                case XfsPropertyType.F32:
                case XfsPropertyType.Color:
                    size = 4;
                    return true;
                case XfsPropertyType.S64:
                case XfsPropertyType.U64:
                case XfsPropertyType.F64:
                case XfsPropertyType.Point:
                case XfsPropertyType.Size:
                case XfsPropertyType.Float2:
                    size = 8;
                    return true;
                case XfsPropertyType.Float3:
                    size = 12;
                    return true;
                case XfsPropertyType.Rect:
                case XfsPropertyType.Vector3Padded:
                case XfsPropertyType.Vector4:
                case XfsPropertyType.Quaternion:
                case XfsPropertyType.Float4:
                    size = 16;
                    return true;
                case XfsPropertyType.EventCollisionTriangle:
                    size = 48;
                    return true;
                case XfsPropertyType.Matrix44:
                    size = 64;
                    return true;
                default:
                    size = 0;
                    return false;
            }
        }

        private static string ReadAsciiStringZ(ReadOnlySpan<byte> span, int pos, int limit, out int nextPos)
        {
            if (pos < 0 || pos >= limit || limit > span.Length)
                throw new InvalidDataException($"XFS string offset 0x{pos:X} lies outside limit 0x{limit:X}.");

            var nulIndex = span.Slice(pos, limit - pos).IndexOf((byte)0);
            if (nulIndex < 0)
                throw new InvalidDataException($"Unterminated XFS string at 0x{pos:X}.");

            var chars = new char[nulIndex];
            for (var i = 0; i < nulIndex; i++)
                chars[i] = (char)span[pos + i];

            nextPos = pos + nulIndex + 1;
            return new string(chars);
        }
    }
}
