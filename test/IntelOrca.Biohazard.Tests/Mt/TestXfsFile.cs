using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using IntelOrca.Biohazard.Mt.Xfs;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestXfsFile
    {
        private sealed class PropSpec
        {
            public string Name { get; }
            public XfsPropertyType Type { get; }
            public byte Attributes { get; }
            public ushort ElementSize { get; }

            public PropSpec(string name, XfsPropertyType type, ushort elementSize, byte attributes = 0)
            {
                Name = name;
                Type = type;
                ElementSize = elementSize;
                Attributes = attributes;
            }
        }

        private sealed class ClassSpec
        {
            public uint TypeHash { get; }
            public uint Flags { get; }
            public IReadOnlyList<PropSpec> Properties { get; }

            public ClassSpec(uint typeHash, IReadOnlyList<PropSpec> properties, uint flags = 0)
            {
                TypeHash = typeHash;
                Properties = properties;
                Flags = flags;
            }
        }

        private static byte[] BuildXfs(
            IReadOnlyList<ClassSpec> classes,
            Action<BinaryWriter> writeBody,
            ushort version = 15,
            ushort minor = 1,
            uint objectCount = 1,
            uint reserved = 0)
        {
            var namesMs = new MemoryStream();
            var classTableSize = classes.Count * 4;
            var defsSize = 0;
            foreach (var c in classes)
                defsSize += 8 + c.Properties.Count * 0x18;

            var namesStart = classTableSize + defsSize;
            var nameOffsets = new List<uint[]>(classes.Count);
            foreach (var c in classes)
            {
                var offs = new uint[c.Properties.Count];
                for (var i = 0; i < c.Properties.Count; i++)
                {
                    offs[i] = (uint)(namesStart + namesMs.Length);
                    var bytes = Encoding.ASCII.GetBytes(c.Properties[i].Name);
                    namesMs.Write(bytes, 0, bytes.Length);
                    namesMs.WriteByte(0);
                }
                nameOffsets.Add(offs);
            }

            var schemaSize = (uint)(namesStart + namesMs.Length);

            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true))
            {
                bw.Write(Encoding.ASCII.GetBytes("XFS\0"));
                bw.Write(version);
                bw.Write(minor);
                bw.Write(objectCount);
                bw.Write(reserved);
                bw.Write((uint)classes.Count);
                bw.Write(schemaSize);

                var offset = (uint)classTableSize;
                foreach (var c in classes)
                {
                    bw.Write(offset);
                    offset += (uint)(8 + c.Properties.Count * 0x18);
                }

                for (var ci = 0; ci < classes.Count; ci++)
                {
                    var c = classes[ci];
                    bw.Write(c.TypeHash);
                    bw.Write((uint)c.Properties.Count | (c.Flags << 15));
                    for (var pi = 0; pi < c.Properties.Count; pi++)
                    {
                        var p = c.Properties[pi];
                        bw.Write(nameOffsets[ci][pi]);
                        bw.Write((byte)p.Type);
                        bw.Write(p.Attributes);
                        bw.Write(p.ElementSize);
                        bw.Write(0u);
                        bw.Write(0u);
                        bw.Write(0u);
                        bw.Write(0u);
                    }
                }

                namesMs.Position = 0;
                namesMs.CopyTo(ms);
                writeBody(bw);
                bw.Flush();
                return ms.ToArray();
            }
        }

        private static long BeginObject(BinaryWriter bw, int classIndex, ushort id)
        {
            bw.Write((ushort)((classIndex << 1) | 1));
            bw.Write(id);
            var sizePos = bw.BaseStream.Position;
            bw.Write(0u);
            return sizePos;
        }

        private static void EndObject(BinaryWriter bw, long sizePos)
        {
            var endPos = bw.BaseStream.Position;
            var objSize = (uint)(endPos - sizePos);
            bw.BaseStream.Position = sizePos;
            bw.Write(objSize);
            bw.BaseStream.Position = endPos;
        }

        private static void WriteNullRef(BinaryWriter bw)
        {
            bw.Write((ushort)0);
            bw.Write((ushort)0);
        }

        private static void WriteCString(BinaryWriter bw, string text)
        {
            bw.Write(Encoding.ASCII.GetBytes(text));
            bw.Write((byte)0);
        }

        private static byte[] CreateAllTypesFixture()
        {
            var classes = new[]
            {
                new ClassSpec(
                    0x11111111,
                    new[]
                    {
                        new PropSpec("b", XfsPropertyType.Bool, 1),
                        new PropSpec("i8", XfsPropertyType.S8, 1),
                        new PropSpec("i16", XfsPropertyType.S16, 2),
                        new PropSpec("i32", XfsPropertyType.S32, 4),
                        new PropSpec("i64", XfsPropertyType.S64, 8),
                        new PropSpec("u8", XfsPropertyType.U8, 1),
                        new PropSpec("u16", XfsPropertyType.U16, 2),
                        new PropSpec("u32", XfsPropertyType.U32, 4),
                        new PropSpec("u64", XfsPropertyType.U64, 8),
                        new PropSpec("f32", XfsPropertyType.F32, 4),
                        new PropSpec("f64", XfsPropertyType.F64, 8),
                        new PropSpec("str", XfsPropertyType.String, 4),
                        new PropSpec("clr", XfsPropertyType.Color, 4),
                        new PropSpec("pt", XfsPropertyType.Point, 8),
                        new PropSpec("v3p", XfsPropertyType.Vector3Padded, 16),
                        new PropSpec("v4", XfsPropertyType.Vector4, 16),
                        new PropSpec("f3", XfsPropertyType.Float3, 12),
                        new PropSpec("tri", XfsPropertyType.EventCollisionTriangle, 48),
                        new PropSpec("res", XfsPropertyType.Custom, 4),
                        new PropSpec("child", XfsPropertyType.Class, 4),
                        new PropSpec("refs", XfsPropertyType.ClassRef, 4),
                    },
                    flags: 2),
                new ClassSpec(
                    0x22222222,
                    new[]
                    {
                        new PropSpec("val", XfsPropertyType.S32, 4, attributes: 0x91),
                    }),
            };

            return BuildXfs(classes, bw =>
            {
                var root = BeginObject(bw, 0, 0);

                bw.Write(1); bw.Write((byte)1); // b
                bw.Write(1); bw.Write((sbyte)-42); // i8
                bw.Write(1); bw.Write((short)-1234); // i16
                bw.Write(2); bw.Write(-100); bw.Write(200); // i32
                bw.Write(1); bw.Write(-9000000000L); // i64
                bw.Write(1); bw.Write((byte)250); // u8
                bw.Write(2); bw.Write((ushort)0x1234); bw.Write((ushort)0xFFFF); // u16
                bw.Write(1); bw.Write(0xDEADBEEFu); // u32
                bw.Write(1); bw.Write(0x0123456789ABCDEFul); // u64
                bw.Write(1); bw.Write(3.5f); // f32
                bw.Write(1); bw.Write(-12.25); // f64

                bw.Write(2);
                WriteCString(bw, "scene\\tr05");
                WriteCString(bw, "alpha");

                bw.Write(1); bw.Write(0xAABBCCDDu); // clr
                bw.Write(1); bw.Write(-7); bw.Write(42); // pt

                bw.Write(1); // v3p (16 bytes)
                bw.Write(1.0f); bw.Write(2.0f); bw.Write(3.0f); bw.Write(99.0f);

                bw.Write(1); // v4 (16 bytes)
                bw.Write(4.0f); bw.Write(5.0f); bw.Write(6.0f); bw.Write(1.0f);

                bw.Write(1); // f3 (12 bytes)
                bw.Write(10.0f); bw.Write(20.0f); bw.Write(30.0f);

                bw.Write(1); // tri (48 bytes)
                for (var k = 0; k < 12; k++)
                    bw.Write((float)k);

                bw.Write(1); // res (custom tag 2)
                bw.Write((byte)2);
                WriteCString(bw, "rEffectList");
                WriteCString(bw, "effect\\hd\\test");

                bw.Write(1); // child (inline Class)
                var child = BeginObject(bw, 1, 1);
                bw.Write(1); bw.Write(777);
                EndObject(bw, child);

                bw.Write(2); // refs (ClassRef with 1 object + 1 null)
                var refObj = BeginObject(bw, 1, 2);
                bw.Write(1); bw.Write(888);
                EndObject(bw, refObj);
                WriteNullRef(bw);

                EndObject(bw, root);
            }, version: 15, minor: 8, objectCount: 3, reserved: 0);
        }

        [Fact]
        public void Read_Synthetic_AllPropertyTypes()
        {
            var data = CreateAllTypesFixture();
            var xfs = new XfsFile(data);

            Assert.Equal(15, xfs.Version);
            Assert.Equal(8, xfs.MinorVersion);
            Assert.Equal(3u, xfs.ObjectCount);
            Assert.Equal(0u, xfs.Reserved);
            Assert.Equal(2, xfs.Classes.Count);
            Assert.Equal(2u, xfs.Classes[0].Flags);

            var root = xfs.Root;
            Assert.Equal(0x11111111u, root.TypeHash);
            Assert.True(root.GetProperty("b").GetBool());
            Assert.Equal((sbyte)-42, root.GetProperty("i8").GetSByte());
            Assert.Equal((short)-1234, root.GetProperty("i16").GetInt16());
            Assert.Equal(new[] { -100, 200 }, root.GetProperty("i32").GetInt32Array());
            Assert.Equal(-9000000000L, root.GetProperty("i64").GetInt64());
            Assert.Equal((byte)250, root.GetProperty("u8").GetByte());
            Assert.Equal(new ushort[] { 0x1234, 0xFFFF }, root.GetProperty("u16").GetUInt16Array());
            Assert.Equal(0xDEADBEEFu, root.GetProperty("u32").GetUInt32());
            Assert.Equal(0x0123456789ABCDEFul, root.GetProperty("u64").GetUInt64());
            Assert.Equal(3.5f, root.GetProperty("f32").GetSingle());
            Assert.Equal(-12.25, root.GetProperty("f64").GetDouble());

            var strs = root.GetProperty("str");
            Assert.Equal(2, strs.Count);
            Assert.Equal("scene\\tr05", strs.GetString(0));
            Assert.Equal("alpha", strs.GetString(1));

            Assert.Equal(0xAABBCCDDu, root.GetProperty("clr").GetUInt32());
            Assert.Equal(new XfsPoint(-7, 42), root.GetProperty("pt").GetPoint());
            Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), root.GetProperty("v3p").GetVector3());
            Assert.Equal(new Vector4(4.0f, 5.0f, 6.0f, 1.0f), root.GetProperty("v4").GetVector4());
            Assert.Equal(new Vector3(10.0f, 20.0f, 30.0f), root.GetProperty("f3").GetVector3());
            Assert.Equal(48, root.GetProperty("tri").GetElementBytes().Length);

            var res = root.GetProperty("res").GetResource();
            Assert.Equal(new XfsResourceReference(2, "rEffectList", "effect\\hd\\test"), res);

            var child = root.GetProperty("child").GetObject();
            Assert.Equal(0x22222222u, child.TypeHash);
            Assert.Equal(777, child.GetProperty("val").GetInt32());
            Assert.Equal((byte)0x91, child.Class.Properties[0].Attributes);

            var refs = root.GetProperty("refs");
            Assert.Equal(2, refs.Count);
            Assert.Equal(888, refs.GetObject(0).GetProperty("val").GetInt32());
            Assert.Null(refs.GetObjectOrNull(1));
            Assert.Throws<InvalidDataException>(() => refs.GetObject(1));
        }

        [Fact]
        public void Read_TruncatedAtEveryOffset_ThrowsInvalidData()
        {
            var good = CreateAllTypesFixture();
            for (var len = 0; len < good.Length; len++)
            {
                var truncated = new byte[len];
                Array.Copy(good, truncated, len);
                Assert.Throws<InvalidDataException>(() => new XfsFile(truncated));
            }
        }

        [Fact]
        public void Read_BadHeader_Throws()
        {
            var good = CreateAllTypesFixture();

            var badMagic = (byte[])good.Clone();
            badMagic[0] = (byte)'Y';
            Assert.Throws<InvalidDataException>(() => new XfsFile(badMagic));

            var badVersion14 = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badVersion14.AsSpan(4), 14);
            Assert.Throws<NotSupportedException>(() => new XfsFile(badVersion14));

            var badVersion16 = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt16LittleEndian(badVersion16.AsSpan(4), 16);
            Assert.Throws<NotSupportedException>(() => new XfsFile(badVersion16));

            var zeroClasses = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(zeroClasses.AsSpan(0x10), 0);
            Assert.Throws<InvalidDataException>(() => new XfsFile(zeroClasses));

            var maxClasses = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(maxClasses.AsSpan(0x10), 0xFFFFFFFFu);
            Assert.Throws<InvalidDataException>(() => new XfsFile(maxClasses));

            var smallSchema = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(smallSchema.AsSpan(0x14), 7); // < 2 * 4
            Assert.Throws<InvalidDataException>(() => new XfsFile(smallSchema));

            var hugeSchema = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(hugeSchema.AsSpan(0x14), (uint)hugeSchema.Length);
            Assert.Throws<InvalidDataException>(() => new XfsFile(hugeSchema));
        }

        [Fact]
        public void Read_MalformedSchemaOffsets_Throws()
        {
            var classes = new[]
            {
                new ClassSpec(0x0B2FACE7, new[] { new PropSpec("mQuality", XfsPropertyType.S32, 4) }),
                new ClassSpec(0x71134D41, new[] { new PropSpec("mAutoDelete", XfsPropertyType.Bool, 1) }),
            };
            var good = BuildXfs(classes, bw =>
            {
                var root = BeginObject(bw, 0, 0);
                bw.Write(1);
                bw.Write(2);
                EndObject(bw, root);
            });

            var schemaSize = BinaryPrimitives.ReadUInt32LittleEndian(good.AsSpan(0x14));
            var badOffsets = new uint[]
            {
                0xFFFFFFE8u,
                0xFFFFFFE4u,
                0xFFFFFFFFu,
                schemaSize,
                schemaSize - 4,
            };

            foreach (var off in badOffsets)
            {
                var bad = (byte[])good.Clone();
                BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan(0x18), off);
                Assert.Throws<InvalidDataException>(() => new XfsFile(bad));
            }

            // propCount overflow into data
            var class0Off = BinaryPrimitives.ReadInt32LittleEndian(good.AsSpan(0x18));
            var overflowPropCount = (uint)((schemaSize - class0Off - 8) / 0x18 + 1);

            var badPropCount = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(badPropCount.AsSpan(0x18 + class0Off + 4), overflowPropCount);
            Assert.Throws<InvalidDataException>(() => new XfsFile(badPropCount));

            var maxPropCount = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(maxPropCount.AsSpan(0x18 + class0Off + 4), 0x7FFFu);
            Assert.Throws<InvalidDataException>(() => new XfsFile(maxPropCount));

            // nameOffset past schemaSize and straddling schemaEnd without NUL inside schema
            var badNameOff = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(badNameOff.AsSpan(0x18 + class0Off + 8), schemaSize);
            Assert.Throws<InvalidDataException>(() => new XfsFile(badNameOff));

            var noNulInSchema = (byte[])good.Clone();
            // Point nameOffset to the last byte of schema and overwrite that NUL with 'x'
            var lastSchemaOffset = schemaSize - 1;
            noNulInSchema[0x18 + (int)lastSchemaOffset] = (byte)'x';
            BinaryPrimitives.WriteUInt32LittleEndian(noNulInSchema.AsSpan(0x18 + class0Off + 8), lastSchemaOffset);
            Assert.Throws<InvalidDataException>(() => new XfsFile(noNulInSchema));
        }

        [Fact]
        public void Read_MalformedObjectBounds_Throws()
        {
            var classes = new[]
            {
                new ClassSpec(
                    0x0B2FACE7,
                    new[]
                    {
                        new PropSpec("mQuality", XfsPropertyType.S32, 4),
                        new PropSpec("mChild", XfsPropertyType.Class, 4),
                    }),
                new ClassSpec(0x4EDFC3C1, new[] { new PropSpec("v", XfsPropertyType.S32, 4) }),
            };
            var good = BuildXfs(classes, bw =>
            {
                var root = BeginObject(bw, 0, 0);
                bw.Write(1);
                bw.Write(2);
                bw.Write(1);
                var child = BeginObject(bw, 1, 1);
                bw.Write(1);
                bw.Write(42);
                EndObject(bw, child);
                EndObject(bw, root);
            });

            var schemaSize = BinaryPrimitives.ReadInt32LittleEndian(good.AsSpan(0x14));
            var rootPos = 0x18 + schemaSize;
            var childPos = rootPos + 8 + 8 + 4;

            // 1. Null object inside non-nullable Class property
            var nullInClass = (byte[])good.Clone();
            nullInClass[childPos] = 0;
            nullInClass[childPos + 1] = 0;
            Assert.Throws<InvalidDataException>(() => new XfsFile(nullInClass));

            // 2. Child object exceeding enclosing root object end even when file is padded
            var childExceedsParent = new byte[good.Length + 64];
            Array.Copy(good, childExceedsParent, good.Length);
            var origChildSize = BinaryPrimitives.ReadUInt32LittleEndian(childExceedsParent.AsSpan(childPos + 4));
            BinaryPrimitives.WriteUInt32LittleEndian(childExceedsParent.AsSpan(childPos + 4), origChildSize + 32);
            Assert.Throws<InvalidDataException>(() => new XfsFile(childExceedsParent));

            // 3. 32-bit count * elementSize multiplication overflow (0x40000001 * 4 == 4 in 32-bit)
            var countOverflow = (byte[])good.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(countOverflow.AsSpan(rootPos + 8), 0x40000001u);
            Assert.Throws<InvalidDataException>(() => new XfsFile(countOverflow));

            // 4. Unread bytes inside object (inflate root size + trailing padding)
            var unreadInObject = new byte[good.Length + 4];
            Array.Copy(good, unreadInObject, good.Length);
            var origRootSize = BinaryPrimitives.ReadUInt32LittleEndian(unreadInObject.AsSpan(rootPos + 4));
            BinaryPrimitives.WriteUInt32LittleEndian(unreadInObject.AsSpan(rootPos + 4), origRootSize + 4);
            Assert.Throws<InvalidDataException>(() => new XfsFile(unreadInObject));

            // 5. Trailing bytes after root object
            var trailingBytes = new byte[good.Length + 1];
            Array.Copy(good, trailingBytes, good.Length);
            Assert.Throws<InvalidDataException>(() => new XfsFile(trailingBytes));

            // 6. Excessive object nesting depth (> XfsFile.MaxDepth)
            var deepClasses = new[]
            {
                new ClassSpec(0x12345678, new[] { new PropSpec("next", XfsPropertyType.Class, 4) }),
            };
            var deep = BuildXfs(deepClasses, bw =>
            {
                var positions = new Stack<long>();
                for (var d = 0; d <= XfsFile.MaxDepth; d++)
                {
                    positions.Push(BeginObject(bw, 0, (ushort)d));
                    bw.Write(d < XfsFile.MaxDepth ? 1 : 0);
                }
                while (positions.Count > 0)
                    EndObject(bw, positions.Pop());
            });
            Assert.Throws<InvalidDataException>(() => new XfsFile(deep));
        }

        [Fact]
        public void Read_ZeroElementSizeAndMismatchedWireSize_ThrowsInvalidData()
        {
            // IntelOrca repro: 74-byte XFS with one class, one U16 property, elementSize = 0, count = 0x7FFFFFFF
            var u16Zero = BuildXfs(
                new[] { new ClassSpec(0x11111111, new[] { new PropSpec("x", XfsPropertyType.U16, 0) }) },
                bw =>
                {
                    var root = BeginObject(bw, 0, 0);
                    bw.Write(0x7FFFFFFFu);
                    EndObject(bw, root);
                });
            Assert.Equal(74, u16Zero.Length);
            Assert.Throws<InvalidDataException>(() => new XfsFile(u16Zero));

            // Unknown property type with elementSize = 0 and non-zero count is also rejected in ReadObject
            var unknownZero = BuildXfs(
                new[] { new ClassSpec(0x11111111, new[] { new PropSpec("x", (XfsPropertyType)0x7F, 0) }) },
                bw =>
                {
                    var root = BeginObject(bw, 0, 0);
                    bw.Write(0x7FFFFFFFu);
                    EndObject(bw, root);
                });
            Assert.Throws<InvalidDataException>(() => new XfsFile(unknownZero));

            // Known fixed-size types with mismatched non-zero elementSize fail schema validation
            var mismatchedCases = new[]
            {
                new PropSpec("i32", XfsPropertyType.S32, 2),
                new PropSpec("f3", XfsPropertyType.Float3, 8),
                new PropSpec("b", XfsPropertyType.Bool, 4),
                new PropSpec("pt", XfsPropertyType.Point, 4),
            };
            foreach (var prop in mismatchedCases)
            {
                var bad = BuildXfs(
                    new[] { new ClassSpec(0x11111111, new[] { prop }) },
                    bw =>
                    {
                        var root = BeginObject(bw, 0, 0);
                        bw.Write(0u);
                        EndObject(bw, root);
                    });
                Assert.Throws<InvalidDataException>(() => new XfsFile(bad));
            }

            // GetArrayElements / GetInt32Array / GetUInt16Array reject non-matching property kinds
            var xfs = new XfsFile(CreateAllTypesFixture());
            Assert.Throws<InvalidDataException>(() => xfs.Root.GetProperty("str").GetInt32Array());
            Assert.Throws<InvalidDataException>(() => xfs.Root.GetProperty("child").GetUInt16Array());
            Assert.Throws<InvalidDataException>(() => xfs.Root.GetProperty("b").GetUInt16Array());

            var badContainer = BuildXfs(
                new[] { new ClassSpec(0x71134D41, new[] { new PropSpec("mpArray", XfsPropertyType.S32, 4) }) },
                bw =>
                {
                    var root = BeginObject(bw, 0, 0);
                    bw.Write(1);
                    bw.Write(42);
                    EndObject(bw, root);
                });
            Assert.Throws<InvalidDataException>(() => new XfsFile(badContainer).Root.GetArrayElements());
        }
    }
}
