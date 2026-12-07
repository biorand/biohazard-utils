using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventCollision;
using IntelOrca.Biohazard.Mt.EventScript;
using IntelOrca.Biohazard.Mt.Scene;
using IntelOrca.Biohazard.Mt.Xfs;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestRoomTriggerJoin
    {
        private static EventScriptBuilderInstruction Insn(EventScriptOpcode opcode, params object[] values)
        {
            var insn = new EventScriptBuilderInstruction(opcode);
            for (var i = 0; i < values.Length; i++)
            {
                switch (insn.Info.Operands[i])
                {
                    case EventScriptOperandType.U1:
                    case EventScriptOperandType.Rn:
                        insn.SetByte(i, Convert.ToByte(values[i]));
                        break;
                    case EventScriptOperandType.S1:
                        insn.SetSByte(i, Convert.ToSByte(values[i]));
                        break;
                    case EventScriptOperandType.U2:
                    case EventScriptOperandType.Fn:
                        insn.SetUInt16(i, Convert.ToUInt16(values[i]));
                        break;
                    case EventScriptOperandType.S2:
                        insn.SetInt16(i, Convert.ToInt16(values[i]));
                        break;
                    case EventScriptOperandType.U4:
                        insn.SetUInt32(i, Convert.ToUInt32(values[i]));
                        break;
                    case EventScriptOperandType.S4:
                        insn.SetInt32(i, Convert.ToInt32(values[i]));
                        break;
                    case EventScriptOperandType.F4:
                        insn.SetSingle(i, Convert.ToSingle(values[i]));
                        break;
                }
            }
            return insn;
        }

        private static EventScriptBuilderInstruction Branch(EventScriptOpcode opcode, EventScriptBuilderInstruction target, ushort extra = 0)
        {
            var insn = new EventScriptBuilderInstruction(opcode) { BranchTarget = target };
            if (insn.OperandCount > 1)
            {
                if (insn.Info.Operands[1] == EventScriptOperandType.U2)
                    insn.SetUInt16(1, extra);
                else if (insn.Info.Operands[1] == EventScriptOperandType.Rn)
                    insn.SetByte(1, (byte)extra);
            }
            return insn;
        }

        private static SceneFile BuildSyntheticScene(IReadOnlyList<(Vector3 Trans0, Vector3 Trans1, Vector3 Trans2)> entries)
        {
            var classes = new[]
            {
                (SceneFile.RootTypeHash, new (string Name, XfsPropertyType Type, ushort Size, byte Attr)[]
                {
                    ("mQuality", XfsPropertyType.S32, 4, 0x91),
                    ("mTrans", XfsPropertyType.Float3, 12, 0),
                    ("mCameraList", XfsPropertyType.Class, 4, 0),
                    ("mShadowList", XfsPropertyType.Class, 4, 0),
                    ("mEntry", XfsPropertyType.Class, 4, 0),
                    ("mEnemyPassPoint", XfsPropertyType.Class, 4, 0),
                    ("mSubPassPoint", XfsPropertyType.Class, 4, 0),
                    ("mNeckPoint", XfsPropertyType.Class, 4, 0),
                    ("mSeGroup", XfsPropertyType.S32, 4, 0),
                    ("mSeTable", XfsPropertyType.Class, 4, 0),
                    ("mSceneAnimSeq", XfsPropertyType.Class, 4, 0),
                    ("mUpcutCameraList", XfsPropertyType.Class, 4, 0),
                    ("mSceneChorus", XfsPropertyType.S32, 4, 0),
                    ("mOtherArea", XfsPropertyType.S32, 4, 0),
                    ("mEventAnim", XfsPropertyType.S32, 4, 0),
                }),
                (SceneFile.MtArrayTypeHash, new (string Name, XfsPropertyType Type, ushort Size, byte Attr)[]
                {
                    ("mAutoDelete", XfsPropertyType.Bool, 1, 0),
                    ("mpArray", XfsPropertyType.ClassRef, 4, 0xA0),
                }),
                (SceneEntry.TypeHash, new (string Name, XfsPropertyType Type, ushort Size, byte Attr)[]
                {
                    ("trans0", XfsPropertyType.Float3, 12, 0),
                    ("rot0", XfsPropertyType.Float3, 12, 0),
                    ("trans1", XfsPropertyType.Float3, 12, 0),
                    ("rot1", XfsPropertyType.Float3, 12, 0),
                    ("trans2", XfsPropertyType.Float3, 12, 0),
                    ("rot2", XfsPropertyType.Float3, 12, 0),
                }),
                (SceneFile.SeTableTypeHash, new (string Name, XfsPropertyType Type, ushort Size, byte Attr)[]
                {
                    ("se_table", XfsPropertyType.S32, 4, 0x20),
                }),
            };

            var namesMs = new MemoryStream();
            var classTableSize = classes.Length * 4;
            var defsSize = 0;
            foreach (var c in classes)
                defsSize += 8 + c.Item2.Length * 0x18;
            var namesStart = classTableSize + defsSize;
            var nameOffsets = new List<uint[]>(classes.Length);
            foreach (var c in classes)
            {
                var offs = new uint[c.Item2.Length];
                for (var i = 0; i < c.Item2.Length; i++)
                {
                    offs[i] = (uint)(namesStart + namesMs.Length);
                    var b = Encoding.ASCII.GetBytes(c.Item2[i].Name);
                    namesMs.Write(b, 0, b.Length);
                    namesMs.WriteByte(0);
                }
                nameOffsets.Add(offs);
            }

            var schemaSize = (uint)(namesStart + namesMs.Length);
            var nextObjId = (ushort)1;

            long BeginObj(BinaryWriter bw, int ci, ushort oid)
            {
                bw.Write((ushort)((ci << 1) | 1));
                bw.Write(oid);
                var p = bw.BaseStream.Position;
                bw.Write(0u);
                return p;
            }
            void EndObj(BinaryWriter bw, long p)
            {
                var end = bw.BaseStream.Position;
                bw.BaseStream.Position = p;
                bw.Write((uint)(end - p));
                bw.BaseStream.Position = end;
            }
            void WriteVec3(BinaryWriter bw, Vector3 v)
            {
                bw.Write(v.X);
                bw.Write(v.Y);
                bw.Write(v.Z);
            }
            void WriteEmptyArray(BinaryWriter bw)
            {
                bw.Write(1u);
                var ap = BeginObj(bw, 1, nextObjId++);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write(0u);
                EndObj(bw, ap);
            }

            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true))
            {
                bw.Write(Encoding.ASCII.GetBytes("XFS\0"));
                bw.Write((ushort)15);
                bw.Write((ushort)1);
                bw.Write((uint)(9 + entries.Count));
                bw.Write(0u);
                bw.Write((uint)classes.Length);
                bw.Write(schemaSize);

                var off = (uint)classTableSize;
                foreach (var c in classes)
                {
                    bw.Write(off);
                    off += (uint)(8 + c.Item2.Length * 0x18);
                }
                for (var ci = 0; ci < classes.Length; ci++)
                {
                    var (hash, props) = classes[ci];
                    bw.Write(hash);
                    bw.Write((uint)props.Length);
                    for (var pi = 0; pi < props.Length; pi++)
                    {
                        var p = props[pi];
                        bw.Write(nameOffsets[ci][pi]);
                        bw.Write((byte)p.Type);
                        bw.Write(p.Attr);
                        bw.Write(p.Size);
                        bw.Write(0u);
                        bw.Write(0u);
                        bw.Write(0u);
                        bw.Write(0u);
                    }
                }
                namesMs.Position = 0;
                namesMs.CopyTo(ms);

                var rootPos = BeginObj(bw, 0, 0);
                bw.Write(1u);
                bw.Write(2); // mQuality
                bw.Write(1u);
                WriteVec3(bw, Vector3.Zero); // mTrans
                WriteEmptyArray(bw); // mCameraList
                WriteEmptyArray(bw); // mShadowList

                // mEntry
                bw.Write(1u);
                var ep = BeginObj(bw, 1, nextObjId++);
                bw.Write(1u);
                bw.Write((byte)1);
                bw.Write((uint)entries.Count);
                foreach (var e in entries)
                {
                    var ip = BeginObj(bw, 2, nextObjId++);
                    bw.Write(1u);
                    WriteVec3(bw, e.Trans0);
                    bw.Write(1u);
                    WriteVec3(bw, Vector3.Zero);
                    bw.Write(1u);
                    WriteVec3(bw, e.Trans1);
                    bw.Write(1u);
                    WriteVec3(bw, Vector3.Zero);
                    bw.Write(1u);
                    WriteVec3(bw, e.Trans2);
                    bw.Write(1u);
                    WriteVec3(bw, Vector3.Zero);
                    EndObj(bw, ip);
                }
                EndObj(bw, ep);

                WriteEmptyArray(bw); // mEnemyPassPoint
                WriteEmptyArray(bw); // mSubPassPoint
                WriteEmptyArray(bw); // mNeckPoint
                bw.Write(1u);
                bw.Write(0); // mSeGroup

                bw.Write(1u);
                var sePos = BeginObj(bw, 3, nextObjId++);
                bw.Write(64u);
                for (var s = 0; s < 64; s++)
                    bw.Write(0);
                EndObj(bw, sePos);

                WriteEmptyArray(bw); // mSceneAnimSeq
                WriteEmptyArray(bw); // mUpcutCameraList
                bw.Write(1u);
                bw.Write(0); // mSceneChorus
                bw.Write(1u);
                bw.Write(-1); // mOtherArea
                bw.Write(1u);
                bw.Write(-1); // mEventAnim

                EndObj(bw, rootPos);
                bw.Flush();
                return new SceneFile(ms.ToArray());
            }
        }

        private static unsafe Vector3 NegZeroVec()
        {
            var bits = 0x80000000u;
            return new Vector3(0f, 0f, *(float*)&bits);
        }

        [Fact]
        public void CfgWalk_FollowsAllBranchTypesAndSkipsUnreachableDeadCode()
        {
            var builder = new EventScriptFile.Builder();

            // Trigger 0: gosub -> wait_movie skip -> loop -> EventExec fork -> door; plus gosub 0
            var subFlag = Insn(EventScriptOpcode.FlagSet, (ushort)200, (byte)1);
            var subRet = Insn(EventScriptOpcode.ret);

            var deadKey = Insn(EventScriptOpcode.key_check, (ushort)64);
            var deadGive = Insn(EventScriptOpcode.Sub_ReadyGet, (ushort)77, (short)1);
            var deadFlag = Insn(EventScriptOpcode.FlagSet, (ushort)250, (byte)1);
            var deadDoor = EventScriptBuilderInstruction.CreateDoor(99, 0, 10, 0);
            var deadExit = Insn(EventScriptOpcode.exit);

            var movieSkipped = Insn(EventScriptOpcode.FlagParamMB, (ushort)2, (ushort)300, (byte)2);
            var afterFork = Insn(EventScriptOpcode.ParamFlagMB, (ushort)3, (ushort)310, (byte)2);
            var forkExec = Branch(EventScriptOpcode.EventExec, afterFork);
            var loopHead = Insn(EventScriptOpcode.nop);
            var loopBack = Branch(EventScriptOpcode.loop, loopHead, 1);
            var callSub = Branch(EventScriptOpcode.gosub, subFlag);
            var callZero = Branch(EventScriptOpcode.gosub, null); // gosub 0 must be ignored safely
            var waitMovie = Branch(EventScriptOpcode.wait_movie, movieSkipped, 30);
            var mainDoor = EventScriptBuilderInstruction.CreateDoor(5, 1, 12, 0);
            var mainExit = Insn(EventScriptOpcode.exit);

            // Trigger 1: SubItemJp + wait_cancel
            var cancelTarget = Insn(EventScriptOpcode.item_sub, (ushort)99, (short)1);
            var waitCancel = Branch(EventScriptOpcode.wait_cancel, cancelTarget, 10);
            var itemFail = Insn(EventScriptOpcode.UseKey, 0xFFFFFFFFu); // large U4 must not overflow
            var itemProbe = Branch(EventScriptOpcode.SubItemJp, itemFail);
            var trig1Exit = Insn(EventScriptOpcode.exit);

            builder.Instructions.AddRange(new[]
            {
                callSub,
                callZero,
                waitMovie,
                loopHead,
                loopBack,
                forkExec,
                mainDoor,
                mainExit,
                deadKey,
                deadGive,
                deadFlag,
                deadDoor,
                deadExit,
                subFlag,
                subRet,
                movieSkipped,
                afterFork,
                Insn(EventScriptOpcode.exit),
                itemProbe,
                waitCancel,
                Insn(EventScriptOpcode.exit),
                cancelTarget,
                Insn(EventScriptOpcode.exit),
                itemFail,
                Insn(EventScriptOpcode.FlagSetMB, (ushort)0xFFFE, (byte)4, (ushort)1),
                trig1Exit,
            });

            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, callSub, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.UseItemInZone, itemProbe, 1, 99));

            var script = builder.ToEventScriptFile();
            var analyses = script.AnalyzeTriggers();
            Assert.Equal(2, analyses.Count);

            var t0 = analyses[0];
            Assert.Equal(EventScriptTriggerKind.Door, t0.Kind);
            Assert.Single(t0.Doors);
            Assert.Equal(new EventScriptDoorTarget(5, 1), t0.Doors[0].Target);
            Assert.Equal(new ushort[] { 300, 301 }, t0.FlagsRead);
            Assert.Equal(new ushort[] { 200, 310, 311 }, t0.FlagsSet);
            Assert.Empty(t0.KeyChecks);
            Assert.Empty(t0.ItemGives);

            var t1 = analyses[1];
            Assert.Equal(EventScriptTriggerKind.UseItem, t1.Kind);
            Assert.Equal(new ushort[] { 99 }, t1.ItemChecks);
            Assert.Single(t1.ItemRemoves);
            Assert.Equal((ushort)99, t1.ItemRemoves[0].ItemId);
            Assert.Equal(new ushort[] { 0xFFFE, 0xFFFF }, t1.FlagsSet);

            // Dead code door must appear only in UnreachableDoors, not in any trigger
            var evc = new RoomEventCollisionSet(
                new EventCollisionFile(TestEventCollisionFile.BuildSyntheticEvc2(new[]
                {
                    new[] { (Vector3.Zero, Vector3.UnitX, Vector3.UnitZ) },
                    new[] { (Vector3.One, new Vector3(2, 1, 1), new Vector3(1, 1, 2)) },
                })));
            var joined = RoomTriggerJoin.Join(script, evc);
            Assert.Single(joined.UnreachableDoors);
            Assert.Equal(new EventScriptDoorTarget(99, 0), joined.UnreachableDoors[0].Target);
        }

        [Fact]
        public void TriggerKinds_Items_And_CharacterRequirements_AreDerivedAccurately()
        {
            var builder = new EventScriptFile.Builder();

            // T0: Rebecca-only via PlayerCheck (char 0 -> FlagSet, char 1 -> mes+exit)
            var t0Start = Insn(EventScriptOpcode.PlayerCheck);
            var t0Reb = Insn(EventScriptOpcode.FlagSet, (ushort)10, (byte)1);
            var t0Billy = Insn(EventScriptOpcode.mes, (byte)1, (byte)0);
            var t0Reg = Insn(EventScriptOpcode.RegRes, (byte)1);
            var t0Cmp0 = Insn(EventScriptOpcode.CmpRegImm, (byte)1, 0);
            var t0Je0 = Branch(EventScriptOpcode.je, t0Reb);
            var t0Cmp1 = Insn(EventScriptOpcode.CmpRegImm, (byte)1, 1);
            var t0Je1 = Branch(EventScriptOpcode.je, t0Billy);

            // T1: Billy-only via PlayerCheck + InRoomCheck (matches dm02 T05 semantics: Billy/Rebecca single check takes precedence over InRoomCheck)
            var t1Start = Insn(EventScriptOpcode.PlayerCheck);
            var t1RebExit = Insn(EventScriptOpcode.exit);
            var t1Billy = Insn(EventScriptOpcode.InRoomCheck, 0x30000u, 8u);
            var t1Set = Insn(EventScriptOpcode.FlagSet, (ushort)11, (byte)1);
            var t1Reg = Insn(EventScriptOpcode.RegRes, (byte)1);
            var t1Cmp0 = Insn(EventScriptOpcode.CmpRegImm, (byte)1, 0);
            var t1Je0 = Branch(EventScriptOpcode.je, t1RebExit);
            var t1Cmp1 = Insn(EventScriptOpcode.CmpRegImm, (byte)1, 1);
            var t1Je1 = Branch(EventScriptOpcode.je, t1Billy);

            // T2: Both via SubAreaCheck even with PlayerCheck
            var t2Start = Insn(EventScriptOpcode.SubAreaCheck);
            var t2Pc = Insn(EventScriptOpcode.PlayerCheck);
            var t2Exit = Insn(EventScriptOpcode.exit);

            // T3: Conditional via InRoomCheck alone
            var t3Start = Insn(EventScriptOpcode.InRoomCheck, 0x30000u, 54u);
            var t3Door = EventScriptBuilderInstruction.CreateDoor(54, 2, 10, 0);
            var t3Exit = Insn(EventScriptOpcode.exit);

            // T4: Save point (ExamineZone + save_point + Sub_ReadyGetParam must NOT be counted as ItemGive)
            var t4Save = Insn(EventScriptOpcode.save_point, (byte)7);
            var t4ParamItem = Insn(EventScriptOpcode.Sub_ReadyGetParam, (ushort)2, (short)3);
            var t4Exit = Insn(EventScriptOpcode.exit);

            // T5: Pickup (ExamineZone + Sub_ReadyGet without save_point)
            var t5Pickup = Insn(EventScriptOpcode.Sub_ReadyGet, (ushort)103, (short)1);
            var t5Exit = Insn(EventScriptOpcode.exit);

            // T6: Hookshot door (cond=30) -> *c.evc2
            var t6Door = EventScriptBuilderInstruction.CreateDoor(104, 2, 0, 0);
            var t6Exit = Insn(EventScriptOpcode.exit);

            // T7: Enter zone
            var t7Exit = Insn(EventScriptOpcode.exit);
            // T8: EitherEnter zone
            var t8Exit = Insn(EventScriptOpcode.exit);
            // T9: RoomEntry
            var t9Exit = Insn(EventScriptOpcode.exit);
            // T10: CameraCut
            var t10Exit = Insn(EventScriptOpcode.exit);
            // T11: Other (RoomInit)
            var t11Exit = Insn(EventScriptOpcode.exit);
            // T12: Disabled
            builder.Instructions.AddRange(new[]
            {
                t0Start, Branch(EventScriptOpcode.jmp, t0Reg), t0Reb, Insn(EventScriptOpcode.exit), t0Billy, Insn(EventScriptOpcode.exit), t0Reg, t0Cmp0, t0Je0, t0Cmp1, t0Je1, Insn(EventScriptOpcode.exit),
                t1Start, Branch(EventScriptOpcode.jmp, t1Reg), t1RebExit, t1Billy, t1Set, Insn(EventScriptOpcode.exit), t1Reg, t1Cmp0, t1Je0, t1Cmp1, t1Je1, Insn(EventScriptOpcode.exit),
                t2Start, t2Pc, t2Exit,
                t3Start, t3Door, t3Exit,
                t4Save, t4ParamItem, t4Exit,
                t5Pickup, t5Exit,
                t6Door, t6Exit,
                t7Exit,
                t8Exit,
                t9Exit,
                t10Exit,
                t11Exit,
            });

            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.ExamineZone, t0Start, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.ExamineZone, t1Start, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, t2Start, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, t3Start, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.ExamineZone, t4Save, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.ExamineZone, t5Pickup, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DirectUseItem, t6Door, 0, 104));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.EnterZone, t7Exit, 0xFFFFFFFFu, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.EitherInZone, t8Exit, 99, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.RoomEntry, t9Exit, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.CameraCut, t10Exit, 0x0Fu, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.RoomInit, t11Exit, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.ExamineZone, null, 0, 0));

            var script = builder.ToEventScriptFile();
            var analyses = script.AnalyzeTriggers();

            Assert.Equal(EventScriptCharacterRequirement.Rebecca, analyses[0].CharacterRequirement);
            Assert.Equal(EventScriptTriggerKind.Examine, analyses[0].Kind);
            Assert.Equal(EventScriptCharacterRequirement.Billy, analyses[1].CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Both, analyses[2].CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Conditional, analyses[3].CharacterRequirement);
            Assert.Equal(EventScriptTriggerKind.Door, analyses[3].Kind);

            Assert.True(analyses[4].IsSavePoint);
            Assert.Equal((byte)7, analyses[4].SavePointId);
            Assert.Equal(EventScriptTriggerKind.Examine, analyses[4].Kind);
            Assert.Empty(analyses[4].ItemGives);

            Assert.Equal(EventScriptTriggerKind.Pickup, analyses[5].Kind);
            Assert.Single(analyses[5].ItemGives);
            Assert.Equal((ushort)103, analyses[5].ItemGives[0].ItemId);

            Assert.Equal(EventScriptTriggerKind.Hookshot, analyses[6].Kind);
            Assert.True(analyses[6].IsDoorTrigger);
            Assert.Equal(EventCollisionLayer.Camera, analyses[6].ZoneLayer);
            Assert.Equal(0, analyses[6].ZoneIndex);
            Assert.Equal((ushort)104, analyses[6].TriggerItemId);

            Assert.Equal(EventScriptTriggerKind.Enter, analyses[7].Kind);
            Assert.True(analyses[7].IsWildcardZone);
            Assert.Equal(EventScriptTriggerKind.EitherEnter, analyses[8].Kind);
            Assert.Equal(EventScriptTriggerKind.Entry, analyses[9].Kind);
            Assert.Equal(0, analyses[9].EntryIndex);
            Assert.Equal(EventScriptTriggerKind.Camera, analyses[10].Kind);
            Assert.Equal(0x0Fu, analyses[10].CameraMask);
            Assert.Equal(EventScriptTriggerKind.Other, analyses[11].Kind);
            Assert.True(analyses[12].IsDisabled);

            // Join with synthetic b+c collision and scenes
            var evcB = new EventCollisionFile(TestEventCollisionFile.BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitX, Vector3.UnitZ) } }));
            var evcC = new EventCollisionFile(TestEventCollisionFile.BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitY, Vector3.UnitZ) } }));
            var roomScene = BuildSyntheticScene(new[] { (new Vector3(10, 0, 20), new Vector3(11, 0, 20), new Vector3(12, 0, 20)) });
            var target54 = BuildSyntheticScene(new[]
            {
                (Vector3.Zero, Vector3.Zero, Vector3.Zero),
                (Vector3.Zero, Vector3.Zero, Vector3.Zero),
                (NegZeroVec(), Vector3.Zero, Vector3.Zero), // entry 2 demo-only
            });

            var joined = RoomTriggerJoin.Join(
                script,
                new RoomEventCollisionSet(evcB, evcC),
                roomScene,
                roomId => roomId == 54 ? target54 : null);

            Assert.Single(joined.EventZones);
            Assert.Equal(7, joined.EventZones[0].Triggers.Count); // T0..T5, T12
            Assert.Single(joined.CameraZones);
            Assert.Single(joined.CameraZones[0].Triggers); // T6
            Assert.Single(joined.OutOfRangeZoneTriggers); // T8 (zone 99)
            Assert.Equal(8, joined.OutOfRangeZoneTriggers[0].Analysis.TriggerIndex);
            Assert.Equal(5, joined.UnboundTriggers.Count); // T7 wildcard, T8 oob, T9 entry, T10 cam, T11 init
            Assert.Equal(
                joined.Triggers.Count,
                joined.EventZones.Sum(z => z.Triggers.Count) + joined.CameraZones.Sum(z => z.Triggers.Count) + joined.UnboundTriggers.Count);

            Assert.NotNull(joined.Triggers[9].RoomEntry);
            Assert.Equal(new Vector3(10, 0, 20), joined.Triggers[9].RoomEntry!.Position);

            // Door targets: T3 -> room 54:2 (demo-only), T6 -> room 104:2 (unresolved)
            Assert.Equal(2, joined.Doors.Count);
            Assert.True(joined.Doors[0].IsTargetEntryResolved);
            Assert.False(joined.Doors[0].IsTargetEntryOutOfRange);
            Assert.True(joined.Doors[0].IsTargetEntryDemoOnly);
            Assert.False(joined.Doors[1].IsTargetEntryResolved);
            Assert.Null(joined.Doors[1].TargetEntry);

            Assert.Single(joined.SavePoints);
            Assert.Single(joined.ScriptPickups);
        }

        [Fact]
        public void FromSceneArc_ResolvesBgChangeVariantCanonicalScript()
        {
            var builder = new EventScriptFile.Builder();
            var insn = Insn(EventScriptOpcode.exit);
            builder.Instructions.Add(insn);
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.RoomInit, insn));
            var script = builder.ToEventScriptFile();

            var evcB = TestEventCollisionFile.BuildSyntheticEvc2(new[] { new[] { (Vector3.Zero, Vector3.UnitX, Vector3.UnitZ) } });

            var arcBuilder = new ArcFile.Builder();
            arcBuilder.Add(@"event\tr07.bes2", script.Data); // canonical base script packed inside tr1f.arc
            arcBuilder.Add(EventCollisionFile.GetArchiveFullPath("tr1f", EventCollisionLayer.Event), evcB);
            var arc = arcBuilder.ToArcFile();

            var joined = RoomTriggerJoin.FromSceneArc(arc, "tr1f");
            Assert.Single(joined.EventZones);
            Assert.Single(joined.Triggers);
        }
    }
}
