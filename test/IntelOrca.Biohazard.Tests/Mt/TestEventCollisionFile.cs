using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventCollision;
using IntelOrca.Biohazard.Mt.Xfs;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestEventCollisionFile
    {
        private sealed class PropSpec
        {
            public string Name { get; }
            public XfsPropertyType Type { get; }
            public ushort ElementSize { get; }
            public byte Attributes { get; }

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
            public IReadOnlyList<PropSpec> Properties { get; }

            public ClassSpec(uint typeHash, IReadOnlyList<PropSpec> properties)
            {
                TypeHash = typeHash;
                Properties = properties;
            }
        }

        private static byte[] BuildXfs(IReadOnlyList<ClassSpec> classes, Action<BinaryWriter> writeBody, uint objectCount = 1)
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
                bw.Write((ushort)15);
                bw.Write((ushort)1);
                bw.Write(objectCount);
                bw.Write(0u);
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
                    bw.Write((uint)c.Properties.Count);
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
            bw.BaseStream.Position = sizePos;
            bw.Write((uint)(endPos - sizePos));
            bw.BaseStream.Position = endPos;
        }

        private static void WriteTriangle(BinaryWriter bw, Vector3 a, Vector3 b, Vector3 c, float aw = 0f, float bwPad = 0f, float cw = 0f)
        {
            bw.Write(a.X);
            bw.Write(a.Y);
            bw.Write(a.Z);
            bw.Write(aw);
            bw.Write(b.X);
            bw.Write(b.Y);
            bw.Write(b.Z);
            bw.Write(bwPad);
            bw.Write(c.X);
            bw.Write(c.Y);
            bw.Write(c.Z);
            bw.Write(cw);
        }

        private static IReadOnlyList<ClassSpec> DefaultEvc2Classes(
            uint rootHash = EventCollisionFile.RootTypeHash,
            uint meshHash = EventCollisionZone.TypeHash,
            ushort triangleElemSize = EventCollisionTriangle.WireSize,
            XfsPropertyType triangleType = XfsPropertyType.EventCollisionTriangle)
        {
            return new[]
            {
                new ClassSpec(rootHash, new[]
                {
                    new PropSpec("mData", XfsPropertyType.Class, 4),
                    new PropSpec("mQuality", XfsPropertyType.S32, 4, 0x91),
                }),
                new ClassSpec(EventCollisionFile.MtArrayTypeHash, new[]
                {
                    new PropSpec("mAutoDelete", XfsPropertyType.Bool, 1),
                    new PropSpec("mpArray", XfsPropertyType.ClassRef, 4, 0xA0),
                }),
                new ClassSpec(meshHash, new[]
                {
                    new PropSpec("data", triangleType, triangleElemSize, 0xA0),
                }),
            };
        }

        internal static byte[] BuildSyntheticEvc2(
            IReadOnlyList<(Vector3 A, Vector3 B, Vector3 C)[]> zones,
            int quality = 2,
            bool autoDelete = true)
        {
            var classes = DefaultEvc2Classes();
            var nextObjId = (ushort)2;

            return BuildXfs(classes, bw =>
            {
                var rootPos = BeginObject(bw, 0, 0);

                // mData
                bw.Write(1u);
                var arrPos = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)(autoDelete ? 1 : 0));
                bw.Write((uint)zones.Count);
                for (var zi = 0; zi < zones.Count; zi++)
                {
                    var meshPos = BeginObject(bw, 2, nextObjId++);
                    var tris = zones[zi];
                    bw.Write((uint)tris.Length);
                    for (var ti = 0; ti < tris.Length; ti++)
                        WriteTriangle(bw, tris[ti].A, tris[ti].B, tris[ti].C);
                    EndObject(bw, meshPos);
                }
                EndObject(bw, arrPos);

                // mQuality
                bw.Write(1u);
                bw.Write(quality);

                EndObject(bw, rootPos);
            }, objectCount: (uint)(2 + zones.Count));
        }

        [Fact]
        public void Read_ZeroZones_ParsesMetadata()
        {
            var bytes = BuildSyntheticEvc2(Array.Empty<(Vector3, Vector3, Vector3)[]>(), quality: 2, autoDelete: true);
            var evc = new EventCollisionFile(bytes);

            Assert.Equal(15, evc.Xfs.Version);
            Assert.Equal(1, evc.Xfs.MinorVersion);
            Assert.Equal(2, evc.Quality);
            Assert.True(evc.AutoDelete);
            Assert.Empty(evc.Zones);
        }

        [Fact]
        public void Read_EmptyAndPopulatedZones_ComputesBoundsAndCenters()
        {
            var bytes = BuildSyntheticEvc2(new[]
            {
                Array.Empty<(Vector3, Vector3, Vector3)>(),
                new[]
                {
                    (new Vector3(100f, -10f, 200f), new Vector3(140f, -10f, 200f), new Vector3(140f, 10f, 260f)),
                    (new Vector3(100f, -10f, 200f), new Vector3(140f, 10f, 260f), new Vector3(100f, 10f, 260f)),
                },
            });

            var evc = new EventCollisionFile(bytes);
            Assert.Equal(2, evc.Zones.Count);

            var z0 = evc.Zones[0];
            Assert.Equal(0, z0.Index);
            Assert.True(z0.IsEmpty);
            Assert.Empty(z0.Triangles);
            Assert.True(z0.Bounds.IsEmpty);
            Assert.Equal(Vector3.Zero, z0.Bounds.Size);
            Assert.Equal(Vector3.Zero, z0.Center);

            var z1 = evc.Zones[1];
            Assert.Equal(1, z1.Index);
            Assert.False(z1.IsEmpty);
            Assert.Equal(2, z1.Triangles.Count);
            Assert.Equal(new Vector3(100f, -10f, 200f), z1.Bounds.Min);
            Assert.Equal(new Vector3(140f, 10f, 260f), z1.Bounds.Max);
            Assert.Equal(new Vector3(40f, 20f, 60f), z1.Bounds.Size);
            Assert.Equal(new Vector3(120f, 0f, 230f), z1.Center);
        }

        [Fact]
        public void TriangleAndBoundsCenter_LargeFiniteCoordinates_DoNotOverflow()
        {
            var p = 3.0e38f;
            var tri = new EventCollisionTriangle(
                new Vector3(p, 0f, -p),
                new Vector3(p, 0f, -p),
                new Vector3(p, 0f, -p));
            Assert.Equal(p, tri.Center.X);
            Assert.Equal(-p, tri.Center.Z);

            var bounds = new EventCollisionBounds(new Vector3(2.5e38f, 0f, 0f), new Vector3(3.0e38f, 10f, 20f));
            Assert.False(float.IsInfinity(bounds.Center.X));
            Assert.Equal(2.75e38f, bounds.Center.X, 1e35f);
        }

        [Fact]
        public void EventCollisionLayers_And_RoomCodeNormalization_WorkAsExpected()
        {
            Assert.Equal(4, EventCollisionLayers.All.Count);
            Assert.Equal('b', EventCollisionLayers.GetSuffix(EventCollisionLayer.Event));
            Assert.Equal('c', EventCollisionLayers.GetSuffix(EventCollisionLayer.Camera));
            Assert.Equal('d', EventCollisionLayers.GetSuffix(EventCollisionLayer.Footstep));
            Assert.Equal('f', EventCollisionLayers.GetSuffix(EventCollisionLayer.NoDrop));

            Assert.Equal(EventCollisionLayer.Event, EventCollisionLayers.FromSuffix('B'));
            Assert.Equal(EventCollisionLayer.Camera, EventCollisionLayers.FromSuffix('c'));
            Assert.Equal(EventCollisionLayer.Footstep, EventCollisionLayers.FromSuffix('D'));
            Assert.Equal(EventCollisionLayer.NoDrop, EventCollisionLayers.FromSuffix('F'));
            Assert.False(EventCollisionLayers.TryFromSuffix('x', out _));
            Assert.Throws<ArgumentException>(() => EventCollisionLayers.FromSuffix('a'));
            Assert.Throws<ArgumentOutOfRangeException>(() => EventCollisionLayers.GetSuffix((EventCollisionLayer)99));

            // Room codes ending in b/c/d/f must not lose their last character
            Assert.Equal("scene\\event\\sh0bb", EventCollisionFile.GetArchiveEntryPath("sh0b", EventCollisionLayer.Event));
            Assert.Equal("scene\\event\\ch0cc", EventCollisionFile.GetArchiveEntryPath("ch0c", EventCollisionLayer.Camera));
            Assert.Equal("scene\\event\\ch0dd", EventCollisionFile.GetArchiveEntryPath("scene\\event\\ch0d.evc2", EventCollisionLayer.Footstep));
            Assert.Equal("scene\\event\\sh0ff.evc2", EventCollisionFile.GetArchiveFullPath("sh0f", EventCollisionLayer.NoDrop));
        }

        [Fact]
        public void RoomEventCollisionSet_FromSceneArc_And_FromDirectory()
        {
            var bData = BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitX, Vector3.UnitZ) } });
            var cData = BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitY, Vector3.UnitZ) } });
            var dData = BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitX, Vector3.UnitY) } });

            var arcBuilder = new ArcFile.Builder();
            arcBuilder.Add(EventCollisionFile.GetArchiveFullPath("sh0b", EventCollisionLayer.Event), bData);
            arcBuilder.Add(EventCollisionFile.GetArchiveFullPath("sh0b", EventCollisionLayer.Camera), cData);
            arcBuilder.Add(EventCollisionFile.GetArchiveFullPath("sh0b", EventCollisionLayer.Footstep), dData);
            var arc = arcBuilder.ToArcFile();

            var set = RoomEventCollisionSet.FromSceneArc(arc, "sh0b");
            Assert.NotNull(set.EventZones);
            Assert.NotNull(set.CameraZones);
            Assert.NotNull(set.FootstepZones);
            Assert.Null(set.NoDropZones);
            Assert.Single(set.EventZones!.Zones);
            Assert.Same(set.EventZones, set.GetLayer(EventCollisionLayer.Event));
            Assert.Same(set.CameraZones, set.GetLayer(EventCollisionLayer.Camera));
            Assert.Same(set.FootstepZones, set.GetLayer(EventCollisionLayer.Footstep));
            Assert.Null(set.GetLayer(EventCollisionLayer.NoDrop));
            Assert.Throws<ArgumentException>(() => EventCollisionFile.FromSceneArc(arc, "sh0b", EventCollisionLayer.NoDrop));

            var tempDir = Path.Combine(Path.GetTempPath(), $"evc2-dir-{Guid.NewGuid():N}");
            try
            {
                Directory.CreateDirectory(tempDir);
                File.WriteAllBytes(Path.Combine(tempDir, "sh0bb.evc2"), bData);
                File.WriteAllBytes(Path.Combine(tempDir, "SH0BC.evc2"), cData);
                var fromDir = RoomEventCollisionSet.FromDirectory(tempDir, "sh0b");
                Assert.NotNull(fromDir.EventZones);
                Assert.NotNull(fromDir.CameraZones);
                Assert.Null(fromDir.FootstepZones);
                Assert.Null(fromDir.NoDropZones);
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void Read_RejectsMalformedInputsWithInvalidDataException()
        {
            var valid = BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitX, Vector3.UnitZ) } });

            // Truncated & trailing
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(ReadOnlyMemory<byte>.Empty));
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(valid.AsMemory(0, valid.Length - 1)));
            var trailing = new byte[valid.Length + 1];
            Buffer.BlockCopy(valid, 0, trailing, 0, valid.Length);
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(trailing));

            // Bad magic & version
            var badMagic = (byte[])valid.Clone();
            badMagic[0] = (byte)'B';
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(badMagic));
            var badVer = (byte[])valid.Clone();
            badVer[4] = 14;
            Assert.Throws<NotSupportedException>(() => new EventCollisionFile(badVer));

            // Wrong root hash
            var badRoot = BuildXfs(DefaultEvc2Classes(rootHash: 0x12345678), bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(0u);
                EndObject(bw, ap);
                bw.Write(1u);
                bw.Write(2);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(badRoot));

            // Missing mQuality
            var missingQuality = BuildXfs(new[]
            {
                new ClassSpec(EventCollisionFile.RootTypeHash, new[]
                {
                    new PropSpec("mData", XfsPropertyType.Class, 4),
                }),
                DefaultEvc2Classes()[1],
                DefaultEvc2Classes()[2],
            }, bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(0u);
                EndObject(bw, ap);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(missingQuality));

            // Wrong mQuality count (2 instead of 1)
            var badQualityCount = BuildXfs(DefaultEvc2Classes(), bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(0u);
                EndObject(bw, ap);
                bw.Write(2u);
                bw.Write(2);
                bw.Write(3);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(badQualityCount));

            // Null element in mpArray
            var nullZone = BuildXfs(DefaultEvc2Classes(), bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(1u);
                bw.Write(0u); // null ClassRef
                EndObject(bw, ap);
                bw.Write(1u);
                bw.Write(2);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(nullZone));

            // Wrong zone element hash
            var wrongZoneHash = BuildXfs(DefaultEvc2Classes(meshHash: 0x0B2FACE7), bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(1u);
                var zp = BeginObject(bw, 2, 2);
                bw.Write(0u);
                EndObject(bw, zp);
                EndObject(bw, ap);
                bw.Write(1u);
                bw.Write(2);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(wrongZoneHash));

            // Zero elementSize with huge count on data (must fail inside XfsFile/EventCollisionFile with InvalidDataException, never OOM)
            var zeroElemSize = BuildXfs(DefaultEvc2Classes(triangleElemSize: 0), bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(1u);
                var zp = BeginObject(bw, 2, 2);
                bw.Write(0x7FFFFFFFu);
                EndObject(bw, zp);
                EndObject(bw, ap);
                bw.Write(1u);
                bw.Write(2);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(zeroElemSize));

            // Wrong property type on data
            var wrongDataType = BuildXfs(DefaultEvc2Classes(triangleElemSize: 12, triangleType: XfsPropertyType.Float3), bw =>
            {
                var rp = BeginObject(bw, 0, 0);
                bw.Write(1u);
                var ap = BeginObject(bw, 1, 1);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(1u);
                var zp = BeginObject(bw, 2, 2);
                bw.Write(0u);
                EndObject(bw, zp);
                EndObject(bw, ap);
                bw.Write(1u);
                bw.Write(2);
                EndObject(bw, rp);
            });
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(wrongDataType));
        }

        [Fact]
        public void Read_RejectsNonFiniteFloatsAndBoundsOverflow()
        {
            static byte[] SingleTriEvc2(
                float ax, float ay, float az, float aw,
                float bx, float by, float bz, float bwPad,
                float cx, float cy, float cz, float cw)
            {
                var classes = DefaultEvc2Classes();
                return BuildXfs(classes, bw =>
                {
                    var rp = BeginObject(bw, 0, 0);
                    bw.Write(1u);
                    var ap = BeginObject(bw, 1, 1);
                    bw.Write(1u);
                    bw.Write((byte)1);
                    bw.Write(1u);
                    var zp = BeginObject(bw, 2, 2);
                    bw.Write(1u);
                    WriteTriangle(bw, new Vector3(ax, ay, az), new Vector3(bx, by, bz), new Vector3(cx, cy, cz), aw, bwPad, cw);
                    EndObject(bw, zp);
                    EndObject(bw, ap);
                    bw.Write(1u);
                    bw.Write(2);
                    EndObject(bw, rp);
                }, objectCount: 3);
            }

            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(SingleTriEvc2(float.NaN, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0)));
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(SingleTriEvc2(0, float.PositiveInfinity, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0)));
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(SingleTriEvc2(0, 0, float.NegativeInfinity, 0, 1, 0, 0, 0, 0, 0, 1, 0)));
            // Non-finite padding float w must also be rejected
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(SingleTriEvc2(0, 0, 0, float.NaN, 1, 0, 0, 0, 0, 0, 1, 0)));
            // Bounds span overflow (-3.4e38 .. +3.4e38 -> +Inf span) must throw InvalidDataException
            Assert.Throws<InvalidDataException>(() => new EventCollisionFile(SingleTriEvc2(-3.4e38f, 0, 0, 0, 3.4e38f, 0, 0, 0, 0, 0, 1, 0)));

            Assert.Throws<ArgumentException>(() => new EventCollisionTriangle(new Vector3(float.NaN, 0, 0), Vector3.Zero, Vector3.One));
            Assert.Throws<ArgumentException>(() => new EventCollisionBounds(new Vector3(10, 0, 0), new Vector3(5, 1, 1)));
            Assert.Throws<ArgumentException>(() => new EventCollisionBounds(new Vector3(-3.4e38f, 0, 0), new Vector3(3.4e38f, 1, 1)));
        }

        [Fact]
        public void Fuzz_MutatedSyntheticEvc2_ThrowsOnlyInvalidDataOrNotSupported()
        {
            var baseline = BuildSyntheticEvc2(new[]
            {
                new[]
                {
                    (new Vector3(10, 0, 20), new Vector3(30, 0, 20), new Vector3(30, 10, 40)),
                    (new Vector3(10, 0, 20), new Vector3(30, 10, 40), new Vector3(10, 10, 40)),
                },
                Array.Empty<(Vector3, Vector3, Vector3)>(),
            });

            // Every strict prefix truncation must throw InvalidDataException
            for (var len = 0; len < baseline.Length; len++)
            {
                var truncated = baseline.AsMemory(0, len);
                Assert.Throws<InvalidDataException>(() => new EventCollisionFile(truncated));
            }

            // Deterministic byte mutations
            var rng = new Random(91001);
            for (var iter = 0; iter < 500; iter++)
            {
                var mutated = (byte[])baseline.Clone();
                var flips = 1 + (iter % 3);
                for (var f = 0; f < flips; f++)
                {
                    var idx = rng.Next(mutated.Length);
                    mutated[idx] ^= (byte)(1 << rng.Next(8));
                }

                try
                {
                    var parsed = new EventCollisionFile(mutated);
                    foreach (var zone in parsed.Zones)
                    {
                        Assert.True(EventCollisionTriangle.IsFinite(zone.Bounds.Size));
                        Assert.True(EventCollisionTriangle.IsFinite(zone.Center));
                    }
                }
                catch (InvalidDataException)
                {
                }
                catch (NotSupportedException)
                {
                }
            }
        }
    }
}
