using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using IntelOrca.Biohazard.Mt.Scene;
using IntelOrca.Biohazard.Mt.Xfs;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestSceneFile
    {
        private static readonly Vector3 UnsetVector = CreateNegativeZeroVector();

        private static unsafe Vector3 CreateNegativeZeroVector()
        {
            var negZeroBits = 0x80000000u;
            var negZero = *(float*)&negZeroBits;
            return new Vector3(0.0f, 0.0f, negZero);
        }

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
            var pos = bw.BaseStream.Position;
            bw.Write(0u);
            return pos;
        }

        private static void EndObject(BinaryWriter bw, long sizePos)
        {
            var end = bw.BaseStream.Position;
            bw.BaseStream.Position = sizePos;
            bw.Write((uint)(end - sizePos));
            bw.BaseStream.Position = end;
        }

        private static void WriteVec3(BinaryWriter bw, Vector3 v)
        {
            bw.Write(1);
            bw.Write(v.X);
            bw.Write(v.Y);
            bw.Write(v.Z);
        }

        private static void WriteMtArray(BinaryWriter bw, int arrayClassIdx, ushort id, int count, Action<int> writeElement)
        {
            var pos = BeginObject(bw, arrayClassIdx, id);
            bw.Write(1);
            bw.Write((byte)1);
            bw.Write(count);
            for (var i = 0; i < count; i++)
                writeElement(i);
            EndObject(bw, pos);
        }

        private static ClassSpec[] CreateSceneClasses()
        {
            var camProps = new List<PropSpec>
            {
                new PropSpec("trans", XfsPropertyType.Float3, 12),
                new PropSpec("rot", XfsPropertyType.Float3, 12),
                new PropSpec("fov_flag", XfsPropertyType.Bool, 1),
                new PropSpec("dist", XfsPropertyType.F32, 4),
                new PropSpec("near", XfsPropertyType.F32, 4),
                new PropSpec("far", XfsPropertyType.F32, 4),
                new PropSpec("dnear", XfsPropertyType.F32, 4),
                new PropSpec("dfar", XfsPropertyType.F32, 4),
                new PropSpec("dsize", XfsPropertyType.U32, 4),
                new PropSpec("mapNo", XfsPropertyType.S32, 4),
                new PropSpec("roomNo", XfsPropertyType.S32, 4),
                new PropSpec("fog.type", XfsPropertyType.U32, 4),
                new PropSpec("fog.color", XfsPropertyType.Float3, 12),
                new PropSpec("fog.near", XfsPropertyType.F32, 4),
                new PropSpec("fog.far", XfsPropertyType.F32, 4),
                new PropSpec("fog.range", XfsPropertyType.S32, 4),
                new PropSpec("bg.color", XfsPropertyType.Float3, 12),
                new PropSpec("bg[0].offset", XfsPropertyType.Point, 8),
                new PropSpec("bg[1].offset", XfsPropertyType.Point, 8),
            };
            for (var i = 0; i < 8; i++)
            {
                camProps.Add(new PropSpec($"sceneAnim[{i}].lno", XfsPropertyType.U16, 2));
                camProps.Add(new PropSpec($"sceneAnim[{i}].no", XfsPropertyType.U16, 2));
            }
            camProps.Add(new PropSpec("mirror.pos", XfsPropertyType.Float3, 12));
            camProps.Add(new PropSpec("mirror.dir", XfsPropertyType.Float3, 12));
            camProps.Add(new PropSpec("scroll.flag", XfsPropertyType.U32, 4));
            camProps.Add(new PropSpec("scroll.speed", XfsPropertyType.F32, 4));
            camProps.Add(new PropSpec("scroll.max_speed", XfsPropertyType.F32, 4));
            camProps.Add(new PropSpec("se", XfsPropertyType.S32, 4));
            camProps.Add(new PropSpec("ObjectNear", XfsPropertyType.F32, 4));

            return new[]
            {
                new ClassSpec(
                    SceneFile.RootTypeHash,
                    new[]
                    {
                        new PropSpec("mQuality", XfsPropertyType.S32, 4, 0x91),
                        new PropSpec("mTrans", XfsPropertyType.Float3, 12),
                        new PropSpec("mCameraList", XfsPropertyType.Class, 4),
                        new PropSpec("mShadowList", XfsPropertyType.Class, 4),
                        new PropSpec("mEntry", XfsPropertyType.Class, 4),
                        new PropSpec("mEnemyPassPoint", XfsPropertyType.Class, 4),
                        new PropSpec("mSubPassPoint", XfsPropertyType.Class, 4),
                        new PropSpec("mNeckPoint", XfsPropertyType.Class, 4),
                        new PropSpec("mSeGroup", XfsPropertyType.S32, 4),
                        new PropSpec("mSeTable", XfsPropertyType.Class, 4),
                        new PropSpec("mSceneAnimSeq", XfsPropertyType.Class, 4),
                        new PropSpec("mUpcutCameraList", XfsPropertyType.Class, 4),
                        new PropSpec("mSceneChorus", XfsPropertyType.S32, 4),
                        new PropSpec("mOtherArea", XfsPropertyType.S32, 4),
                        new PropSpec("mEventAnim", XfsPropertyType.S32, 4),
                    }),
                new ClassSpec(
                    SceneFile.MtArrayTypeHash,
                    new[]
                    {
                        new PropSpec("mAutoDelete", XfsPropertyType.Bool, 1),
                        new PropSpec("mpArray", XfsPropertyType.ClassRef, 4, 0xA0),
                    }),
                new ClassSpec(SceneCamera.TypeHash, camProps),
                new ClassSpec(
                    SceneShadow.TypeHash,
                    new[]
                    {
                        new PropSpec("at", XfsPropertyType.Float3, 12),
                        new PropSpec("rot", XfsPropertyType.Float3, 12),
                        new PropSpec("length", XfsPropertyType.F32, 4),
                        new PropSpec("zoom", XfsPropertyType.F32, 4),
                    }),
                new ClassSpec(
                    SceneEntry.TypeHash,
                    new[]
                    {
                        new PropSpec("trans0", XfsPropertyType.Float3, 12),
                        new PropSpec("rot0", XfsPropertyType.Float3, 12),
                        new PropSpec("trans1", XfsPropertyType.Float3, 12),
                        new PropSpec("rot1", XfsPropertyType.Float3, 12),
                        new PropSpec("trans2", XfsPropertyType.Float3, 12),
                        new PropSpec("rot2", XfsPropertyType.Float3, 12),
                    }),
                new ClassSpec(SceneFile.PassPointTypeHash, new[] { new PropSpec("point", XfsPropertyType.Float3, 12) }),
                new ClassSpec(
                    SceneNeckPoint.TypeHash,
                    new[]
                    {
                        new PropSpec("trans", XfsPropertyType.Float3, 12),
                        new PropSpec("no", XfsPropertyType.U32, 4),
                        new PropSpec("flag", XfsPropertyType.S32, 4),
                    }),
                new ClassSpec(
                    SceneFile.SeTableTypeHash,
                    new[] { new PropSpec("se_table", XfsPropertyType.S32, 4, 0x20) }),
                new ClassSpec(
                    SceneAnimSequence.TypeHash,
                    new[]
                    {
                        new PropSpec("seq_no", XfsPropertyType.U32, 4),
                        new PropSpec("data", XfsPropertyType.U16, 2, 0xA0),
                    }),
            };
        }

        private static void WriteCamera(
            BinaryWriter bw,
            int camClassIdx,
            ushort id,
            Vector3 trans,
            Vector3 rot,
            bool fovFlag,
            int mapNo,
            uint scrollFlag,
            XfsPoint bg0,
            XfsPoint bg1)
        {
            var pos = BeginObject(bw, camClassIdx, id);
            WriteVec3(bw, trans);
            WriteVec3(bw, rot);
            bw.Write(1); bw.Write((byte)(fovFlag ? 1 : 0));
            bw.Write(1); bw.Write(2.41f);
            bw.Write(1); bw.Write(0.01f);
            bw.Write(1); bw.Write(500.0f);
            bw.Write(1); bw.Write(12.5f);
            bw.Write(1); bw.Write(120.0f);
            bw.Write(1); bw.Write(3u);
            bw.Write(1); bw.Write(mapNo);
            bw.Write(1); bw.Write(0);
            bw.Write(1); bw.Write(2u); // fog.type
            WriteVec3(bw, new Vector3(0.1f, 0.2f, 0.3f));
            bw.Write(1); bw.Write(-100.0f);
            bw.Write(1); bw.Write(1500.0f);
            bw.Write(1); bw.Write(0);
            WriteVec3(bw, new Vector3(0.4f, 0.5f, 0.6f));
            bw.Write(1); bw.Write(bg0.X); bw.Write(bg0.Y);
            bw.Write(1); bw.Write(bg1.X); bw.Write(bg1.Y);
            for (var i = 0; i < 8; i++)
            {
                bw.Write(1); bw.Write((ushort)(i == 0 ? 2 : 0));
                bw.Write(1); bw.Write((ushort)(i == 0 ? 15 : 0));
            }
            WriteVec3(bw, new Vector3(0.0f, -2.5f, 0.0f));
            WriteVec3(bw, new Vector3(1.0f, -1.0f, 1.0f));
            bw.Write(1); bw.Write(scrollFlag);
            bw.Write(1); bw.Write(0.1f);
            bw.Write(1); bw.Write(20.0f);
            bw.Write(1); bw.Write(538);
            bw.Write(1); bw.Write(4.5f);
            EndObject(bw, pos);
        }

        private static void WriteEntry(BinaryWriter bw, int entryClassIdx, ushort id, Vector3 t0, Vector3 r0, Vector3 t1, Vector3 r1, Vector3 t2, Vector3 r2)
        {
            var pos = BeginObject(bw, entryClassIdx, id);
            WriteVec3(bw, t0);
            WriteVec3(bw, r0);
            WriteVec3(bw, t1);
            WriteVec3(bw, r1);
            WriteVec3(bw, t2);
            WriteVec3(bw, r2);
            EndObject(bw, pos);
        }

        private static byte[] CreateValidFullScene(Action<ClassSpec[]> mutateClasses = null, Action<byte[]> mutateBytes = null)
        {
            var classes = CreateSceneClasses();
            mutateClasses?.Invoke(classes);

            ushort nextId = 0;
            var data = BuildXfs(classes, bw =>
            {
                var root = BeginObject(bw, 0, nextId++);
                bw.Write(1); bw.Write(2); // mQuality
                WriteVec3(bw, new Vector3(2690.0f, 0.0f, 0.0f)); // mTrans

                bw.Write(1); // mCameraList
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                    WriteCamera(bw, 2, nextId++, new Vector3(260.5f, 285.9f, 61.1f), new Vector3(-1.1f, 2.5f, 3.14f), true, 9, 1, new XfsPoint(-3, 0), new XfsPoint(2, -1)));

                bw.Write(1); // mShadowList
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                {
                    var s = BeginObject(bw, 3, nextId++);
                    WriteVec3(bw, new Vector3(-10.0f, 2.0f, -15.0f));
                    WriteVec3(bw, new Vector3(417.0f, 265.0f, 0.0f));
                    bw.Write(1); bw.Write(48.7f);
                    bw.Write(1); bw.Write(1.2f);
                    EndObject(bw, s);
                });

                bw.Write(1); // mEntry: normal, tr02:5-style, sh00:9-style, and positive-zero (0, 0, +0.0)
                WriteMtArray(bw, 1, nextId++, 4, idx =>
                {
                    if (idx == 0)
                    {
                        WriteEntry(bw, 4, nextId++,
                            new Vector3(54.0f, 0.0f, 189.0f), new Vector3(0.0f, -1.5f, 0.0f),
                            new Vector3(124.0f, 0.0f, 189.0f), new Vector3(0.0f, -1.5f, 0.0f),
                            new Vector3(54.0f, 0.0f, 189.0f), new Vector3(0.0f, -1.5f, 0.0f));
                    }
                    else if (idx == 1)
                    {
                        WriteEntry(bw, 4, nextId++,
                            UnsetVector, Vector3.Zero,
                            UnsetVector, Vector3.Zero,
                            new Vector3(526.8f, 0.0f, 49.7f), new Vector3(0.0f, -0.5f, 0.0f));
                    }
                    else if (idx == 2)
                    {
                        WriteEntry(bw, 4, nextId++,
                            new Vector3(890.0f, 150.0f, 493.5f), new Vector3(0.0f, -0.05f, 0.0f),
                            new Vector3(743.9f, 150.0f, 481.0f), new Vector3(0.0f, -1.47f, 0.0f),
                            UnsetVector, Vector3.Zero);
                    }
                    else
                    {
                        WriteEntry(bw, 4, nextId++,
                            Vector3.Zero, Vector3.Zero,
                            Vector3.Zero, Vector3.Zero,
                            Vector3.Zero, Vector3.Zero);
                    }
                });

                bw.Write(1); // mEnemyPassPoint
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                {
                    var p = BeginObject(bw, 5, nextId++);
                    WriteVec3(bw, new Vector3(100.0f, 0.0f, 200.0f));
                    EndObject(bw, p);
                });

                bw.Write(1); // mSubPassPoint
                WriteMtArray(bw, 1, nextId++, 2, i =>
                {
                    var p = BeginObject(bw, 5, nextId++);
                    WriteVec3(bw, new Vector3(300.0f + i, 0.0f, 400.0f));
                    EndObject(bw, p);
                });

                bw.Write(1); // mNeckPoint
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                {
                    var n = BeginObject(bw, 6, nextId++);
                    WriteVec3(bw, new Vector3(102.2f, 0.2f, -453.5f));
                    bw.Write(1); bw.Write(0xFFFFFFFFu);
                    bw.Write(1); bw.Write(0);
                    EndObject(bw, n);
                });

                bw.Write(1); bw.Write(165); // mSeGroup
                bw.Write(1); // mSeTable
                var seTable = BeginObject(bw, 7, nextId++);
                bw.Write(64);
                for (var i = 0; i < 64; i++)
                    bw.Write(i == 0 ? 42 : -1);
                EndObject(bw, seTable);

                bw.Write(1); // mSceneAnimSeq
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                {
                    var seq = BeginObject(bw, 8, nextId++);
                    bw.Write(1); bw.Write(7u);
                    bw.Write(3); bw.Write((ushort)4); bw.Write((ushort)0xFFFF); bw.Write((ushort)2);
                    EndObject(bw, seq);
                });

                bw.Write(1); // mUpcutCameraList
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                    WriteCamera(bw, 2, nextId++, new Vector3(10.0f, 20.0f, 30.0f), Vector3.Zero, false, -1, 0, default, default));

                bw.Write(1); bw.Write(0); // mSceneChorus
                bw.Write(1); bw.Write(38); // mOtherArea
                bw.Write(1); bw.Write(2); // mEventAnim
                EndObject(bw, root);
            }, objectCount: nextId);

            mutateBytes?.Invoke(data);
            return data;
        }

        [Fact]
        public void Read_Synthetic_FullScene()
        {
            var data = CreateValidFullScene();

            var scene = new SceneFile(data);
            Assert.Equal(2, scene.Quality);
            Assert.Equal(new Vector3(2690.0f, 0.0f, 0.0f), scene.Translation);
            Assert.Equal(165, scene.SeGroup);
            Assert.Equal(64, scene.SeTable.Count);
            Assert.Equal(42, scene.SeTable[0]);
            Assert.Equal(-1, scene.SeTable[63]);
            Assert.Equal(0, scene.SceneChorus);
            Assert.Equal(38, scene.OtherArea);
            Assert.Equal(2, scene.EventAnim);

            Assert.Single(scene.EnemyPassPoints);
            Assert.Equal(new Vector3(100.0f, 0.0f, 200.0f), scene.EnemyPassPoints[0]);
            Assert.Equal(2, scene.SubPassPoints.Count);
            Assert.Equal(new Vector3(301.0f, 0.0f, 400.0f), scene.SubPassPoints[1]);

            Assert.Single(scene.NeckPoints);
            Assert.Equal(0xFFFFFFFFu, scene.NeckPoints[0].No);
            Assert.Equal(0, scene.NeckPoints[0].Flag);

            Assert.Single(scene.SceneAnimSequences);
            Assert.Equal(7u, scene.SceneAnimSequences[0].SequenceNo);
            Assert.Equal(new ushort[] { 4, 0xFFFF, 2 }, scene.SceneAnimSequences[0].Data);

            Assert.Single(scene.Shadows);
            Assert.Equal(48.7f, scene.Shadows[0].Length);
            Assert.Equal(1.2f, scene.Shadows[0].Zoom);

            Assert.Single(scene.Cameras);
            var cam = scene.Cameras[0];
            Assert.False(cam.IsUpcut);
            Assert.True(cam.FovFlag);
            Assert.Equal(9, cam.MapNo);
            Assert.Equal(new XfsPoint(-3, 0), cam.BackgroundOffset0);
            Assert.Equal(new XfsPoint(2, -1), cam.BackgroundOffset1);
            Assert.Equal(2, cam.SceneAnims[0].ListNo);
            Assert.Equal(15, cam.SceneAnims[0].No);
            Assert.True(cam.Scroll.IsScrolling);
            Assert.Equal(0.1f, cam.Scroll.Speed);
            Assert.Equal(20.0f, cam.Scroll.MaxSpeed);
            Assert.Equal(538, cam.Se);
            Assert.Equal(4.5f, cam.ObjectNear);
            Assert.Equal(2u, cam.Fog.Type);
            Assert.Equal(1500.0f, cam.Fog.Far);
            Assert.Equal(new Vector3(0.0f, -2.5f, 0.0f), cam.MirrorPosition);

            Assert.Single(scene.UpcutCameras);
            Assert.True(scene.UpcutCameras[0].IsUpcut);
            Assert.Equal(-1, scene.UpcutCameras[0].MapNo);

            Assert.Equal(4, scene.Entries.Count);

            var e0 = scene.Entries[0];
            Assert.Equal(0, e0.Index);
            Assert.False(e0.IsDemoOnly);
            Assert.True(e0.HasPrimaryPosition);
            Assert.True(e0.HasAlternatePosition);
            Assert.True(e0.HasPartnerPosition);
            Assert.Equal(1.5f, e0.HeadingRadians);
            Assert.InRange(e0.HeadingDegrees, 85.9f, 86.0f);

            var e1 = scene.Entries[1];
            Assert.True(e1.IsDemoOnly);
            Assert.False(e1.HasPrimaryPosition);
            Assert.False(e1.HasAlternatePosition);
            Assert.True(e1.HasPartnerPosition);
            Assert.Equal(new Vector3(526.8f, 0.0f, 49.7f), e1.PartnerPosition);

            var e2 = scene.Entries[2];
            Assert.True(e2.IsDemoOnly);
            Assert.True(e2.HasPrimaryPosition);
            Assert.True(e2.HasAlternatePosition);
            Assert.False(e2.HasPartnerPosition);

            // Positive zero (0, 0, +0.0) is distinct from the (0, 0, -0.0) sentinel
            var e3 = scene.Entries[3];
            Assert.False(e3.IsDemoOnly);
            Assert.True(e3.HasPrimaryPosition);
        }

        [Fact]
        public void Read_InvalidSceneRootOrElements_ThrowsInvalidData()
        {
            // Wrong root class hash
            var wrongRoot = BuildXfs(
                new[] { new ClassSpec(0x12345678, Array.Empty<PropSpec>()) },
                bw =>
                {
                    var p = BeginObject(bw, 0, 0);
                    EndObject(bw, p);
                });
            Assert.Throws<InvalidDataException>(() => new SceneFile(wrongRoot));

            // Full 15-property root with null element or wrong element class hash inside mEntry
            var classes = CreateSceneClasses();
            byte[] BuildWithEntry(Action<BinaryWriter> writeEntryBody)
            {
                ushort nextId = 0;
                return BuildXfs(classes, bw =>
                {
                    var root = BeginObject(bw, 0, nextId++);
                    bw.Write(1); bw.Write(2); // mQuality
                    WriteVec3(bw, Vector3.Zero); // mTrans
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mCameraList
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mShadowList
                    bw.Write(1); writeEntryBody(bw); // mEntry
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mEnemyPassPoint
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mSubPassPoint
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mNeckPoint
                    bw.Write(1); bw.Write(0); // mSeGroup
                    bw.Write(1);
                    var seTable = BeginObject(bw, 7, nextId++);
                    bw.Write(0);
                    EndObject(bw, seTable);
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mSceneAnimSeq
                    bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { }); // mUpcutCameraList
                    bw.Write(1); bw.Write(0); // mSceneChorus
                    bw.Write(1); bw.Write(-1); // mOtherArea
                    bw.Write(1); bw.Write(-1); // mEventAnim
                    EndObject(bw, root);
                });
            }

            var nullEntry = BuildWithEntry(bw =>
            {
                var arr = BeginObject(bw, 1, 90);
                bw.Write(1); bw.Write((byte)1);
                bw.Write(1);
                bw.Write((ushort)0); bw.Write((ushort)0);
                EndObject(bw, arr);
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(nullEntry));

            var wrongElement = BuildWithEntry(bw =>
            {
                WriteMtArray(bw, 1, 90, 1, _ =>
                {
                    var el = BeginObject(bw, 5, 91);
                    WriteVec3(bw, Vector3.Zero);
                    EndObject(bw, el);
                });
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(wrongElement));
        }

        [Fact]
        public void Read_MissingRequiredRootProperty_ThrowsInvalidData()
        {
            var classes = CreateSceneClasses();
            var rootProps = new List<PropSpec>(classes[0].Properties);
            rootProps.RemoveAt(rootProps.Count - 1); // drop mEventAnim
            classes[0] = new ClassSpec(SceneFile.RootTypeHash, rootProps);

            ushort nextId = 0;
            var missingEventAnim = BuildXfs(classes, bw =>
            {
                var root = BeginObject(bw, 0, nextId++);
                bw.Write(1); bw.Write(2); // mQuality
                WriteVec3(bw, Vector3.Zero); // mTrans
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1);
                var seTable = BeginObject(bw, 7, nextId++);
                bw.Write(0);
                EndObject(bw, seTable);
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1); bw.Write(-1);
                EndObject(bw, root);
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(missingEventAnim));
        }

        [Fact]
        public void Read_MalformedScalarCountsAndTypes_ThrowsInvalidData()
        {
            // 1. Scalar count == 0 on mQuality
            var classes = CreateSceneClasses();
            var zeroQuality = BuildXfs(classes, bw =>
            {
                ushort nextId = 0;
                var root = BeginObject(bw, 0, nextId++);
                bw.Write(0); // mQuality count = 0
                WriteVec3(bw, Vector3.Zero);
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1);
                var seTable = BeginObject(bw, 7, nextId++);
                bw.Write(0);
                EndObject(bw, seTable);
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1); bw.Write(-1);
                bw.Write(1); bw.Write(-1);
                EndObject(bw, root);
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(zeroQuality));

            // 2. Scalar count == 0 on SceneCameraXml.sceneAnim[0].lno
            var zeroCamProp = BuildXfs(classes, bw =>
            {
                ushort nextId = 0;
                var root = BeginObject(bw, 0, nextId++);
                bw.Write(1); bw.Write(2);
                WriteVec3(bw, Vector3.Zero);
                bw.Write(1);
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                {
                    var pos = BeginObject(bw, 2, nextId++);
                    WriteVec3(bw, Vector3.Zero);
                    WriteVec3(bw, Vector3.Zero);
                    bw.Write(1); bw.Write((byte)0);
                    bw.Write(1); bw.Write(2.0f);
                    bw.Write(1); bw.Write(0.01f);
                    bw.Write(1); bw.Write(500.0f);
                    bw.Write(1); bw.Write(0.0f);
                    bw.Write(1); bw.Write(0.0f);
                    bw.Write(1); bw.Write(0u);
                    bw.Write(1); bw.Write(0);
                    bw.Write(1); bw.Write(0);
                    bw.Write(1); bw.Write(0u);
                    WriteVec3(bw, Vector3.Zero);
                    bw.Write(1); bw.Write(0.0f);
                    bw.Write(1); bw.Write(0.0f);
                    bw.Write(1); bw.Write(0);
                    WriteVec3(bw, Vector3.Zero);
                    bw.Write(1); bw.Write(0); bw.Write(0);
                    bw.Write(1); bw.Write(0); bw.Write(0);
                    bw.Write(0); // sceneAnim[0].lno count = 0
                    bw.Write(1); bw.Write((ushort)0);
                    for (var i = 1; i < 8; i++)
                    {
                        bw.Write(1); bw.Write((ushort)0);
                        bw.Write(1); bw.Write((ushort)0);
                    }
                    WriteVec3(bw, Vector3.Zero);
                    WriteVec3(bw, Vector3.Zero);
                    bw.Write(1); bw.Write(0u);
                    bw.Write(1); bw.Write(0.0f);
                    bw.Write(1); bw.Write(0.0f);
                    bw.Write(1); bw.Write(0);
                    bw.Write(1); bw.Write(0.0f);
                    EndObject(bw, pos);
                });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1);
                var seTable = BeginObject(bw, 7, nextId++);
                bw.Write(0);
                EndObject(bw, seTable);
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1); bw.Write(-1);
                bw.Write(1); bw.Write(-1);
                EndObject(bw, root);
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(zeroCamProp));

            // 3. Scalar count > 1 on EntryPointXml.trans0
            var extraTrans0 = BuildXfs(classes, bw =>
            {
                ushort nextId = 0;
                var root = BeginObject(bw, 0, nextId++);
                bw.Write(1); bw.Write(2);
                WriteVec3(bw, Vector3.Zero);
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1);
                WriteMtArray(bw, 1, nextId++, 1, _ =>
                {
                    var ep = BeginObject(bw, 4, nextId++);
                    bw.Write(2); // trans0 count = 2
                    bw.Write(0f); bw.Write(0f); bw.Write(0f);
                    bw.Write(1f); bw.Write(1f); bw.Write(1f);
                    WriteVec3(bw, Vector3.Zero);
                    WriteVec3(bw, Vector3.Zero);
                    WriteVec3(bw, Vector3.Zero);
                    WriteVec3(bw, Vector3.Zero);
                    WriteVec3(bw, Vector3.Zero);
                    EndObject(bw, ep);
                });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1);
                var seTable = BeginObject(bw, 7, nextId++);
                bw.Write(0);
                EndObject(bw, seTable);
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); WriteMtArray(bw, 1, nextId++, 0, _ => { });
                bw.Write(1); bw.Write(0);
                bw.Write(1); bw.Write(-1);
                bw.Write(1); bw.Write(-1);
                EndObject(bw, root);
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(extraTrans0));

            // 4. Wrong XfsPropertyType: mapNo declared F32 instead of S32
            var wrongMapNoType = CreateValidFullScene(mutateClasses: spec =>
            {
                var camProps = new List<PropSpec>(spec[2].Properties);
                var mapNoIndex = camProps.FindIndex(p => p.Name == "mapNo");
                camProps[mapNoIndex] = new PropSpec("mapNo", XfsPropertyType.F32, 4);
                spec[2] = new ClassSpec(SceneCamera.TypeHash, camProps);
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(wrongMapNoType));

            // 5. Wrong XfsPropertyType: se_table declared F32 instead of S32
            var wrongSeTableType = CreateValidFullScene(mutateClasses: spec =>
            {
                spec[7] = new ClassSpec(SceneFile.SeTableTypeHash, new[] { new PropSpec("se_table", XfsPropertyType.F32, 4, 0x20) });
            });
            Assert.Throws<InvalidDataException>(() => new SceneFile(wrongSeTableType));
        }
    }
}
