using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventScript;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestEventScriptFile
    {
        private static void WriteU16(List<byte> buf, ushort value)
        {
            Span<byte> tmp = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(tmp, value);
            buf.Add(tmp[0]);
            buf.Add(tmp[1]);
        }

        private static void WriteI16(List<byte> buf, short value)
        {
            Span<byte> tmp = stackalloc byte[2];
            BinaryPrimitives.WriteInt16BigEndian(tmp, value);
            buf.Add(tmp[0]);
            buf.Add(tmp[1]);
        }

        private static void WriteU32(List<byte> buf, uint value)
        {
            Span<byte> tmp = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(tmp, value);
            for (var i = 0; i < 4; i++)
                buf.Add(tmp[i]);
        }

        private static void WriteI32(List<byte> buf, int value)
        {
            Span<byte> tmp = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(tmp, value);
            for (var i = 0; i < 4; i++)
                buf.Add(tmp[i]);
        }

        private static void WriteTrigger(byte[] data, int index, uint cond, uint offset, uint p1, uint p2)
        {
            var span = data.AsSpan(16 + index * 16, 16);
            BinaryPrimitives.WriteUInt32BigEndian(span.Slice(0), cond);
            BinaryPrimitives.WriteUInt32BigEndian(span.Slice(4), offset);
            BinaryPrimitives.WriteUInt32BigEndian(span.Slice(8), p1);
            BinaryPrimitives.WriteUInt32BigEndian(span.Slice(12), p2);
        }

        private static void PatchU16(byte[] data, int offset, ushort value)
        {
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(offset), value);
        }

        private static void PatchU32(byte[] data, int offset, uint value)
        {
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(offset), value);
        }

        /// <summary>
        /// Hand-assembles a synthetic big-endian .bes2 script independent of EventScriptFile.Builder:
        /// 3 triggers (including one disabled) and instructions covering all major operand encodings,
        /// branches, doors, items, flags, and float bit patterns.
        /// </summary>
        private static byte[] CreateSyntheticBes2()
        {
            const int triggerCount = 3;
            var bytecodeStart = 16 + triggerCount * 16; // 0x40
            var buf = new List<byte>(new byte[bytecodeStart]);

            // Instruction offsets
            var offResFlag = buf.Count; // 0x40: ResFlag(Fn=113) -> 4 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.ResFlag);
            WriteU16(buf, 113);

            var offJe = buf.Count; // 0x44: je(U2 -> exit) -> 4 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.je);
            WriteU16(buf, 0);

            var offCmpReg = buf.Count; // 0x48: CmpRegImm(Rn=1, S4=-5) -> 7 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.CmpRegImm);
            buf.Add(1);
            WriteI32(buf, -5);

            var offSetTimer = buf.Count; // 0x4F: SetDeltaTimer(F4=2.5f) -> 6 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.SetDeltaTimer);
            WriteI32(buf, 0x40200000); // 2.5f

            var offCheckTimer = buf.Count; // 0x55: CheckDeltaTimer(F4=-0.0f) -> 6 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.CheckDeltaTimer);
            WriteU32(buf, 0x80000000); // -0.0f

            var offDoor = buf.Count; // 0x5B: door(12, 2, 4, 1) -> 9 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.door);
            WriteU16(buf, 12);
            buf.Add(2);
            WriteU16(buf, 4);
            WriteU16(buf, 1);

            var offDoorCam = buf.Count; // 0x64: door_camera(17, 1, 5, 0, 4) -> 11 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.door_camera);
            WriteU16(buf, 17);
            buf.Add(1);
            WriteU16(buf, 5);
            WriteU16(buf, 0);
            WriteU16(buf, 4);

            var offItemGet = buf.Count; // 0x6F: item_get(66, -1) -> 6 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.item_get);
            WriteU16(buf, 66);
            WriteI16(buf, -1);

            var offFlagSet = buf.Count; // 0x75: FlagSet(55, 1) -> 5 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.FlagSet);
            WriteU16(buf, 55);
            buf.Add(1);

            var offLocalFlag = buf.Count; // 0x7A: SetLocalFlag(2, 1) -> 4 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.SetLocalFlag);
            buf.Add(2);
            buf.Add(1);

            var offWaitMovie = buf.Count; // 0x7E: wait_movie(-> exit, 30) -> 6 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.wait_movie);
            WriteU16(buf, 0);
            WriteU16(buf, 30);

            var offGosub = buf.Count; // 0x84: gosub(-> ret) -> 4 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.gosub);
            WriteU16(buf, 0);

            var offGosubZero = buf.Count; // 0x88: gosub(0) -> 4 bytes (like sh0e.bes2)
            WriteU16(buf, (ushort)EventScriptOpcode.gosub);
            WriteU16(buf, 0);

            var offEventExec = buf.Count; // 0x8C: EventExec(U4 -> ret) -> 6 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.EventExec);
            WriteU32(buf, 0);

            var offExit = buf.Count; // 0x92: exit -> 2 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.exit);

            var offSub = buf.Count; // 0x94: nop -> 2 bytes (unreferenced block spacer)
            WriteU16(buf, (ushort)EventScriptOpcode.nop);

            var offRet = buf.Count; // 0x96: ret -> 2 bytes
            WriteU16(buf, (ushort)EventScriptOpcode.ret);

            var bytes = buf.ToArray();
            PatchU32(bytes, 0, triggerCount);
            WriteTrigger(bytes, 0, EventScriptConditionType.RoomInit, (uint)offResFlag, 0, 0);
            WriteTrigger(bytes, 1, EventScriptConditionType.DoorInteract, (uint)offDoor, 3, 0x20000);
            WriteTrigger(bytes, 2, EventScriptConditionType.ExamineZone, 0, 5, 0);

            PatchU16(bytes, offJe + 2, (ushort)offExit);
            PatchU16(bytes, offWaitMovie + 2, (ushort)offExit);
            PatchU16(bytes, offGosub + 2, (ushort)offRet);
            PatchU32(bytes, offEventExec + 2, (uint)offRet);

            return bytes;
        }

        [Fact]
        public void Read_Synthetic()
        {
            var raw = CreateSyntheticBes2();
            var file = new EventScriptFile(raw);

            Assert.Equal(64, file.BytecodeOffset);
            Assert.Equal(3, file.Triggers.Count);
            Assert.Equal(17, file.Instructions.Count);
            Assert.All(file.HeaderPadding.ToArray(), b => Assert.Equal(0, b));

            // Triggers
            Assert.Equal(EventScriptConditionType.RoomInit, file.Triggers[0].ConditionType);
            Assert.Equal(0x40u, file.Triggers[0].CodeOffset);
            Assert.False(file.Triggers[0].IsDisabled);

            Assert.Equal(EventScriptConditionType.DoorInteract, file.Triggers[1].ConditionType);
            Assert.Equal(3u, file.Triggers[1].Param1);
            Assert.Equal(0x20000u, file.Triggers[1].Param2);

            Assert.True(file.Triggers[2].IsDisabled);
            Assert.Equal(5u, file.Triggers[2].Param1);

            // Instructions & typed operand reads
            var resFlag = file.Instructions[0];
            Assert.Equal(EventScriptOpcode.ResFlag, resFlag.Opcode);
            Assert.Equal(0x40, resFlag.Offset);
            Assert.Equal(113, resFlag.FlagId);
            Assert.Equal((ushort)113, resFlag.GetUInt16(0));

            var je = file.Instructions[1];
            Assert.True(je.HasBranchTarget);
            Assert.Equal((uint)file.Instructions[14].Offset, je.BranchTargetOffset);

            var cmp = file.Instructions[2];
            Assert.Equal((byte)1, cmp.GetByte(0));
            Assert.Equal(-5, cmp.GetInt32(1));
            Assert.Equal(4, cmp.GetOperandBytes(1).Length);

            var setTimer = file.Instructions[3];
            Assert.Equal(EventScriptOpcode.SetDeltaTimer, setTimer.Opcode);
            Assert.Equal(2.5f, setTimer.GetSingle(0));
            Assert.Equal(2.5f, setTimer.GetOperandValue(0));

            var checkTimer = file.Instructions[4];
            Assert.Equal(EventScriptOpcode.CheckDeltaTimer, checkTimer.Opcode);
            Assert.Equal(unchecked((int)0x80000000), checkTimer.GetSingleBits(0));

            var door = file.Instructions[5];
            Assert.True(door.IsDoor);
            Assert.Equal(12, door.TargetRoomId);
            Assert.Equal(2, door.TargetEntry);
            Assert.Equal(4, door.DoorModelId);
            Assert.Equal(1, door.DoorDirection);

            var doorCam = file.Instructions[6];
            Assert.True(doorCam.IsDoor);
            Assert.Equal(17, doorCam.TargetRoomId);
            Assert.Equal(4, doorCam.CameraCut);

            var itemGet = file.Instructions[7];
            Assert.True(itemGet.HasItemId);
            Assert.True(itemGet.HasItemCount);
            Assert.Equal(66, itemGet.ItemId);
            Assert.Equal((short)-1, itemGet.ItemCount);

            var flagSet = file.Instructions[8];
            Assert.True(flagSet.HasFlagId);
            Assert.True(flagSet.HasFlagValue);
            Assert.Equal(55, flagSet.FlagId);
            Assert.Equal(1, flagSet.FlagValue);

            var localFlag = file.Instructions[9];
            Assert.True(localFlag.HasFlagId);
            Assert.True(localFlag.HasFlagValue);
            Assert.Equal(2, localFlag.FlagId);
            Assert.Equal(1, localFlag.FlagValue);

            var gosubZero = file.Instructions[12];
            Assert.Equal(0u, gosubZero.BranchTargetOffset);

            var eventExec = file.Instructions[13];
            Assert.Equal((uint)file.Instructions[16].Offset, eventExec.BranchTargetOffset);

            // Offset lookups
            Assert.Equal(5, file.IndexOfInstructionAtOffset(door.Offset));
            Assert.Equal(-1, file.IndexOfInstructionAtOffset(door.Offset + 1));
            Assert.True(file.TryGetInstructionAtOffset(door.Offset, out var foundDoor));
            Assert.Equal(EventScriptOpcode.door, foundDoor.Opcode);
            Assert.False(file.TryGetInstructionAtOffset(0x1234, out _));
        }

        [Fact]
        public void RoundTrip_Synthetic_ByteIdentical()
        {
            var original = CreateSyntheticBes2();
            var rebuilt = new EventScriptFile(original).ToBuilder().ToEventScriptFile();
            Assert.Equal(original, rebuilt.Data.ToArray());
        }

        [Fact]
        public void RoundTrip_KeepsNegativeZeroAndNaNPayloads()
        {
            var original = CreateSyntheticBes2();
            var file = new EventScriptFile(original);

            // Replace SetDeltaTimer float (offset 0x4F + 2) with unusual NaN payload 0x7FC12345
            var timerOffset = file.Instructions[3].Offset + 2;
            BinaryPrimitives.WriteInt32BigEndian(original.AsSpan(timerOffset), 0x7FC12345);

            // CheckDeltaTimer already holds -0.0f (0x80000000); edit an unrelated instruction
            var builder = new EventScriptFile(original).ToBuilder();
            builder.Instructions[8].FlagValue = 1; // already 1
            var rebuilt = builder.ToEventScriptFile();

            Assert.Equal(original, rebuilt.Data.ToArray());
            Assert.Equal(0x7FC12345, rebuilt.Instructions[3].GetSingleBits(0));
            Assert.Equal(unchecked((int)0x80000000), rebuilt.Instructions[4].GetSingleBits(0));
        }

        [Fact]
        public void Edit_DoorItemAndFlag_InPlace()
        {
            var before = CreateSyntheticBes2();
            var builder = new EventScriptFile(before).ToBuilder();

            var door = builder.Instructions[5];
            door.TargetRoomId = 36;
            door.TargetEntry = 7;

            var item = builder.Instructions[7];
            item.ItemId = 104;
            item.ItemCount = 2;

            var flag = builder.Instructions[8];
            flag.FlagId = 200;
            flag.FlagValue = 0;

            var rebuilt = builder.ToEventScriptFile();
            var after = rebuilt.Data.ToArray();
            Assert.Equal(before.Length, after.Length);

            Assert.Equal(36, rebuilt.Instructions[5].TargetRoomId);
            Assert.Equal(7, rebuilt.Instructions[5].TargetEntry);
            Assert.Equal(104, rebuilt.Instructions[7].ItemId);
            Assert.Equal(2, rebuilt.Instructions[7].ItemCount);
            Assert.Equal(200, rebuilt.Instructions[8].FlagId);
            Assert.Equal(0, rebuilt.Instructions[8].FlagValue);

            var changed = Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).ToArray();
            var doorOff = rebuilt.Instructions[5].Offset;
            var itemOff = rebuilt.Instructions[7].Offset;
            var flagOff = rebuilt.Instructions[8].Offset;
            Assert.Equal(
                new[]
                {
                    doorOff + 3, // room id low byte (12 -> 36)
                    doorOff + 4, // entry (2 -> 7)
                    itemOff + 3, // item id low byte (66 -> 104)
                    itemOff + 4, itemOff + 5, // count (-1 -> 2)
                    flagOff + 3, // flag id low byte (55 -> 200)
                    flagOff + 4, // flag value (1 -> 0)
                },
                changed);
        }

        [Fact]
        public void InsertRemoveInstructionsAndTriggers_RelocatesAllOffsets()
        {
            var original = CreateSyntheticBes2();
            var file = new EventScriptFile(original);
            var builder = file.ToBuilder();

            var resFlag = builder.Instructions[0];
            var door = builder.Instructions[5];
            var exit = builder.Instructions[14];
            var nop = builder.Instructions[15];
            var ret = builder.Instructions[16];

            // Insert a trigger at index 0 (+16 bytes to all code offsets)
            var insertedFlag = EventScriptBuilderInstruction.CreateFlagSet(99, 1);
            builder.Triggers.Insert(0, new EventScriptBuilderTrigger(EventScriptConditionType.ContinuousCheck, insertedFlag, 1, 2));

            // Insert instruction at start of bytecode (+5 bytes) and remove unreferenced nop (-2 bytes before ret)
            builder.Instructions.Insert(0, insertedFlag);
            Assert.True(builder.Instructions.Remove(nop));

            var rebuilt = builder.ToEventScriptFile();
            Assert.Equal(4, rebuilt.Triggers.Count);
            Assert.Equal(original.Length + 16 + 5 - 2, rebuilt.Data.Length);

            var offsets = builder.ComputeInstructionOffsets();
            Assert.Equal((uint)offsets[insertedFlag], rebuilt.Triggers[0].CodeOffset);
            Assert.Equal((uint)offsets[resFlag], rebuilt.Triggers[1].CodeOffset);
            Assert.Equal((uint)offsets[door], rebuilt.Triggers[2].CodeOffset);
            Assert.True(rebuilt.Triggers[3].IsDisabled);

            // Relocated branches
            var rebuiltExitOff = (uint)offsets[exit];
            var rebuiltRetOff = (uint)offsets[ret];
            Assert.Equal(rebuiltExitOff, rebuilt.Instructions[2].BranchTargetOffset); // je
            Assert.Equal(rebuiltExitOff, rebuilt.Instructions[11].BranchTargetOffset); // wait_movie
            Assert.Equal(rebuiltRetOff, rebuilt.Instructions[12].BranchTargetOffset); // gosub
            Assert.Equal(0u, rebuilt.Instructions[13].BranchTargetOffset); // gosub 0 stays 0
            Assert.Equal(rebuiltRetOff, rebuilt.Instructions[14].BranchTargetOffset); // EventExec

            // Builder state is isolated from previously parsed and built files
            insertedFlag.FlagId = 1;
            builder.Instructions.Clear();
            builder.Triggers.Clear();
            Assert.Equal(original, file.Data.ToArray());
            Assert.Equal(99, rebuilt.Instructions[0].FlagId);
        }

        [Fact]
        public void Build_FromScratch()
        {
            var builder = new EventScriptFile.Builder();
            var start = EventScriptBuilderInstruction.CreateResFlag(10);
            var end = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            var branch = EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.je, end);
            var door = EventScriptBuilderInstruction.CreateDoor(5, 1, 3, 0);
            var doorCam = EventScriptBuilderInstruction.CreateDoorCamera(6, 2, 4, 1, 7);
            var doorNoFade = EventScriptBuilderInstruction.CreateDoorNoFadeOut(14, 1, 0, 0);
            var itemGet = EventScriptBuilderInstruction.CreateItemGet(43, 1);
            var itemCheck = EventScriptBuilderInstruction.CreateItemCheck(104);
            var itemSub = EventScriptBuilderInstruction.CreateItemSub(43, 1);
            var keyCheck = EventScriptBuilderInstruction.CreateKeyCheck(65);
            var flagSet = EventScriptBuilderInstruction.CreateFlagSet(11, 1);
            var createGeneric = EventScriptBuilderInstruction.Create(EventScriptOpcode.UseKey, 108);

            builder.Instructions.AddRange(new[]
            {
                start, branch, door, doorCam, doorNoFade, itemGet, itemCheck, itemSub, keyCheck, flagSet, createGeneric, end,
            });
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.RoomInit, start));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, door, 2, 0));

            var file = builder.ToEventScriptFile();
            Assert.Equal(2, file.Triggers.Count);
            Assert.Equal(12, file.Instructions.Count);
            Assert.Equal((uint)file.BytecodeOffset, file.Triggers[0].CodeOffset);
            Assert.Equal((uint)file.Instructions[2].Offset, file.Triggers[1].CodeOffset);
            Assert.Equal((uint)file.Instructions[11].Offset, file.Instructions[1].BranchTargetOffset);
            Assert.Equal(108, file.Instructions[10].ItemId);
            Assert.Equal(7, file.Instructions[3].CameraCut);
            Assert.Equal(EventScriptOpcode.door_no_fade_out, file.Instructions[4].Opcode);
        }

        [Fact]
        public void Disassemble_Synthetic()
        {
            var file = new EventScriptFile(CreateSyntheticBes2());
            var text = file.Disassemble();

            Assert.Contains("; Triggers (3)", text);
            Assert.Contains("T00: cond=18 (RoomInit) offset=L_0040 (0x0040) p1=0 p2=0", text);
            Assert.Contains("T01: cond=31 (DoorInteract) offset=L_005B (0x005B) p1=3 p2=131072 (0x00020000)", text);
            Assert.Contains("T02: cond=2 (ExamineZone) offset=<disabled> p1=5 p2=0", text);
            Assert.Contains("L_0040: ; T00: RoomInit (cond=18, p1=0, p2=0)", text);
            Assert.Contains("0x0040: ResFlag flag[113]", text);
            Assert.Contains("0x0044: je L_0092", text);
            Assert.Contains("0x0048: CmpRegImm r1, -5", text);
            Assert.Contains("0x004F: SetDeltaTimer 2.5", text);
            Assert.Contains("0x0055: CheckDeltaTimer -0", text);
            Assert.Contains("0x005B: door room=12, entry=2, model=4, dir=1", text);
            Assert.Contains("0x0064: door_camera room=17, entry=1, model=5, dir=0, cut=4", text);
            Assert.Contains("0x0088: gosub 0x0000", text);
            Assert.Contains("0x008C: EventExec L_0096", text);

            var noOffsets = file.Disassemble(new EventScriptDisassembleOptions
            {
                IncludeOffsets = false,
                IncludeRawBytes = true,
                IncludeTriggers = false,
            });
            Assert.DoesNotContain("; Triggers", noOffsets);
            Assert.DoesNotContain("0x0040:", noOffsets);
            Assert.Contains("[00 14 00 71] ResFlag flag[113]", noOffsets);
        }

        [Fact]
        public void Disassemble_EnemyDeathTypeAllTrigger_FormatsNameAndHexEntityType()
        {
            var builder = new EventScriptFile.Builder();
            var exit = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            builder.Instructions.Add(exit);
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.EnemyDeathTypeAll, exit, 0x2F, 0));

            var file = new EventScriptFile(builder.ToEventScriptFile().Data.ToArray());
            Assert.Contains("EnemyDeathTypeAll (25)", file.Triggers[0].ToString());

            var text = file.Disassemble();
            Assert.Contains("T00: cond=25 (EnemyDeathTypeAll) offset=L_0020 (0x0020) p1=47 (0x2F) p2=0", text);
            Assert.Contains("L_0020: ; T00: EnemyDeathTypeAll (cond=25, p1=47, p2=0)", text);
        }

        [Fact]
        public void OpcodeTable_Integrity()
        {
            Assert.Equal(314, EventScriptOpcodes.Count);
            Assert.Equal(314, EventScriptOpcodes.All.Count);
            for (var i = 0; i < EventScriptOpcodes.All.Count; i++)
            {
                var info = EventScriptOpcodes.All[i];
                Assert.Equal((ushort)i, info.Id);
                Assert.Same(info, EventScriptOpcodes.FromName(info.Name));
            }

            Assert.Null(EventScriptOpcodes.TryGetInfo(314));
            Assert.Null(EventScriptOpcodes.FromName("does_not_exist"));

            // Case-sensitive pair in re0hd.exe 0xCD57D8
            var upper = EventScriptOpcodes.FromName("NotOnSomeBody");
            var lower = EventScriptOpcodes.FromName("NotOnSomebody");
            Assert.NotNull(upper);
            Assert.NotNull(lower);
            Assert.Equal(0x0B6, upper!.Id);
            Assert.Equal(0x0BA, lower!.Id);

            // Tail opcodes added beyond 312
            Assert.Equal(0x138, EventScriptOpcodes.FromName("SetDeltaTimer")!.Id);
            Assert.Equal(0x139, EventScriptOpcodes.FromName("CheckDeltaTimer")!.Id);

            Assert.Equal("DoorInteract", EventScriptConditionType.GetName(EventScriptConditionType.DoorInteract));
            Assert.Equal(25u, EventScriptConditionType.EnemyDeathTypeAll);
            Assert.Equal("EnemyDeathTypeAll", EventScriptConditionType.GetName(EventScriptConditionType.EnemyDeathTypeAll));
            Assert.Null(EventScriptConditionType.GetName(99));
        }

        [Fact]
        public void Builder_Validation_Throws()
        {
            var builder = new EventScriptFile.Builder();
            var orphan = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            var jmp = EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.jmp, orphan);
            builder.Instructions.Add(jmp);
            Assert.Throws<InvalidOperationException>(() => builder.ToEventScriptFile());

            // Fix jmp, break trigger
            builder.Instructions.Add(orphan);
            var removed = new EventScriptBuilderInstruction(EventScriptOpcode.nop);
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.RoomInit, removed));
            Assert.Throws<InvalidOperationException>(() => builder.ToEventScriptFile());
            builder.Triggers.Clear();

            // Duplicate instruction instance
            builder.Instructions.Add(orphan);
            Assert.Throws<InvalidOperationException>(() => builder.ToEventScriptFile());

            // BranchTarget on non-branch opcode
            var nop = new EventScriptBuilderInstruction(EventScriptOpcode.nop);
            Assert.Throws<InvalidOperationException>(() => nop.BranchTarget = orphan);

            // Mismatched convenience properties
            Assert.Throws<InvalidOperationException>(() => _ = nop.TargetRoomId);
            Assert.Throws<InvalidOperationException>(() => _ = nop.ItemId);
            Assert.Throws<InvalidOperationException>(() => _ = nop.FlagId);

            var door = EventScriptBuilderInstruction.CreateDoor(1, 0, 1, 0);
            Assert.Throws<InvalidOperationException>(() => _ = door.CameraCut);

            var localFlag = new EventScriptBuilderInstruction(EventScriptOpcode.SetLocalFlag);
            Assert.Throws<ArgumentOutOfRangeException>(() => localFlag.FlagId = 256);

            // U2 branch target > 65535
            var hugeBuilder = new EventScriptFile.Builder();
            var hugeEnd = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            hugeBuilder.Instructions.Add(EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.jmp, hugeEnd));
            for (var i = 0; i < 40000; i++)
                hugeBuilder.Instructions.Add(new EventScriptBuilderInstruction(EventScriptOpcode.nop));
            hugeBuilder.Instructions.Add(hugeEnd);
            Assert.Throws<InvalidOperationException>(() => hugeBuilder.ToEventScriptFile());
        }

        [Fact]
        public void Read_Invalid_Throws()
        {
            var valid = CreateSyntheticBes2();

            // Too short (< 16 bytes)
            Assert.Throws<InvalidDataException>(() => new EventScriptFile(valid.AsMemory(0, 15)));

            // Huge trigger count
            var hugeTriggers = (byte[])valid.Clone();
            PatchU32(hugeTriggers, 0, uint.MaxValue);
            Assert.Throws<InvalidDataException>(() => new EventScriptFile(hugeTriggers));

            // Trigger offset out of bounds
            var badTriggerOff = (byte[])valid.Clone();
            PatchU32(badTriggerOff, 16 + 4, (uint)valid.Length + 4);
            Assert.Throws<InvalidDataException>(() => new EventScriptFile(badTriggerOff));

            // Trigger offset points mid-instruction
            var midTriggerOff = (byte[])valid.Clone();
            PatchU32(midTriggerOff, 16 + 4, 0x41);
            Assert.Throws<InvalidDataException>(() => new EventScriptFile(midTriggerOff));

            // Unknown opcode
            var unknownOp = (byte[])valid.Clone();
            PatchU16(unknownOp, 0x40, 0x013A);
            Assert.Throws<InvalidDataException>(() => new EventScriptFile(unknownOp));

            // Trailing truncated byte
            var trailingByte = valid.Concat(new byte[] { 0x00 }).ToArray();
            Assert.Throws<InvalidDataException>(() => new EventScriptFile(trailingByte));
        }

        [Fact]
        public void DoorPatching_InPlace_PreservesLengthAndUntouchedBytes()
        {
            var raw = CreateSyntheticBes2();
            var file = new EventScriptFile(raw);

            var doors = file.GetDoors();
            Assert.Equal(2, doors.Count);

            Assert.Equal(0x5B, doors[0].Offset);
            Assert.Equal(EventScriptOpcode.door, doors[0].Opcode);
            Assert.Equal(new EventScriptDoorTarget(12, 2), doors[0].Target);
            Assert.Equal((ushort)4, doors[0].DoorModelId);
            Assert.Equal((ushort)1, doors[0].DoorDirection);
            Assert.Null(doors[0].CameraCut);
            Assert.Equal(new[] { 0, 1 }, doors[0].TriggerIndices);

            Assert.Equal(0x64, doors[1].Offset);
            Assert.Equal(EventScriptOpcode.door_camera, doors[1].Opcode);
            Assert.Equal(new EventScriptDoorTarget(17, 1), doors[1].Target);
            Assert.Equal((ushort)4, doors[1].CameraCut);
            Assert.Equal(new[] { 0, 1 }, doors[1].TriggerIndices);

            var patched = file.PatchDoorAtOffset(0x5B, new EventScriptDoorTarget(5, 0));
            var after = patched.Data.ToArray();
            Assert.Equal(raw.Length, after.Length);

            var changed = Enumerable.Range(0, raw.Length).Where(i => raw[i] != after[i]).ToArray();
            Assert.Equal(new[] { 0x5B + 3, 0x5B + 4 }, changed);

            var patchedDoors = patched.GetDoors();
            Assert.Equal(new EventScriptDoorTarget(5, 0), patchedDoors[0].Target);
            Assert.Equal((ushort)4, patchedDoors[0].DoorModelId);
            Assert.Equal((ushort)1, patchedDoors[0].DoorDirection);
            Assert.Equal(new EventScriptDoorTarget(17, 1), patchedDoors[1].Target);
            Assert.Equal((ushort)4, patchedDoors[1].CameraCut);
        }

        [Fact]
        public void DoorPatching_CameraCutConversion_RelocatesTriggersAndBranches()
        {
            var raw = CreateSyntheticBes2();
            var builder = new EventScriptFile(raw).ToBuilder();

            // Point a branch directly at the door_camera instruction so retargeting is exercised
            var origDoorCam = builder.Instructions[6];
            var extraJump = EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.je, origDoorCam);
            builder.Instructions.Insert(0, extraJump);
            var baseline = builder.ToEventScriptFile();
            var doorCamOff = baseline.Instructions[7].Offset;
            var doorOff = baseline.Instructions[6].Offset;

            // 1. Convert door_camera -> door (-2 bytes)
            var cleared = baseline.PatchDoorAtOffset(doorCamOff, new EventScriptDoorTarget(5, 0), clearCameraCut: true);
            Assert.Equal(baseline.Data.Length - 2, cleared.Data.Length);
            Assert.Equal(EventScriptOpcode.door, cleared.Instructions[7].Opcode);
            Assert.False(cleared.Instructions[7].HasCameraCut);
            Assert.Equal(new EventScriptDoorTarget(5, 0), cleared.Instructions[7].DoorTarget);
            Assert.Equal((ushort)5, cleared.Instructions[7].DoorModelId);
            Assert.Equal((ushort)0, cleared.Instructions[7].DoorDirection);
            Assert.Equal((uint)cleared.Instructions[7].Offset, cleared.Instructions[0].BranchTargetOffset);
            Assert.Equal((uint)cleared.Instructions[15].Offset, cleared.Instructions[2].BranchTargetOffset); // je -> exit
            Assert.Equal((uint)cleared.Instructions[17].Offset, cleared.Instructions[14].BranchTargetOffset); // EventExec -> ret

            // 2. Convert door -> door_camera (+2 bytes), preserving Trigger 1 targeting doorOff
            var addedCut = baseline.PatchDoorAtOffset(doorOff, new EventScriptDoorTarget(36, 3), cameraCut: 9);
            Assert.Equal(baseline.Data.Length + 2, addedCut.Data.Length);
            Assert.Equal(EventScriptOpcode.door_camera, addedCut.Instructions[6].Opcode);
            Assert.True(addedCut.Instructions[6].HasCameraCut);
            Assert.Equal((ushort)9, addedCut.Instructions[6].CameraCut);
            Assert.Equal(new EventScriptDoorTarget(36, 3), addedCut.Instructions[6].DoorTarget);
            Assert.Equal((uint)addedCut.Instructions[6].Offset, addedCut.Triggers[1].CodeOffset);
            Assert.Equal((uint)addedCut.Instructions[15].Offset, addedCut.Instructions[2].BranchTargetOffset);

            // 3. UpCutDoor <-> UpCutDoor_Camera preserves operands 4 and 5
            var upBuilder = new EventScriptFile.Builder();
            var upDoor = new EventScriptBuilderInstruction(EventScriptOpcode.UpCutDoor)
            {
                TargetRoomId = 10,
                TargetEntry = 1,
                DoorModelId = 20,
                DoorDirection = 1,
            };
            upDoor.SetByte(4, 3);
            upDoor.SetInt16(5, -12);
            var end = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            upBuilder.Instructions.Add(upDoor);
            upBuilder.Instructions.Add(end);
            upBuilder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, upDoor, 0, 0));

            var convertedUpCam = upBuilder.PatchDoor(upDoor, new EventScriptDoorTarget(11, 2), cameraCut: 6);
            var upCamFile = upBuilder.ToEventScriptFile();
            Assert.Equal(EventScriptOpcode.UpCutDoor_Camera, upCamFile.Instructions[0].Opcode);
            Assert.Equal((byte)3, upCamFile.Instructions[0].GetByte(4));
            Assert.Equal((short)-12, upCamFile.Instructions[0].GetInt16(5));
            Assert.Equal((ushort)6, upCamFile.Instructions[0].CameraCut);
            Assert.Equal((uint)upCamFile.Instructions[0].Offset, upCamFile.Triggers[0].CodeOffset);

            upBuilder.PatchDoor(convertedUpCam, new EventScriptDoorTarget(12, 0), clearCameraCut: true);
            var upPlainFile = upBuilder.ToEventScriptFile();
            Assert.Equal(EventScriptOpcode.UpCutDoor, upPlainFile.Instructions[0].Opcode);
            Assert.Equal((byte)3, upPlainFile.Instructions[0].GetByte(4));
            Assert.Equal((short)-12, upPlainFile.Instructions[0].GetInt16(5));
            Assert.Equal(new EventScriptDoorTarget(12, 0), upPlainFile.Instructions[0].DoorTarget);

            // 4. door_no_fade_out rejects cameraCut, preserves opcode when clearCameraCut=true
            var noFadeBuilder = new EventScriptFile.Builder();
            var noFade = EventScriptBuilderInstruction.CreateDoorNoFadeOut(14, 1, 111, 0);
            noFadeBuilder.Instructions.Add(noFade);
            noFadeBuilder.Instructions.Add(new EventScriptBuilderInstruction(EventScriptOpcode.exit));
            Assert.Throws<InvalidOperationException>(() => noFadeBuilder.PatchDoor(noFade, new EventScriptDoorTarget(15, 0), cameraCut: 1));
            noFadeBuilder.PatchDoor(noFade, new EventScriptDoorTarget(15, 0), clearCameraCut: true);
            Assert.Equal(EventScriptOpcode.door_no_fade_out, noFadeBuilder.ToEventScriptFile().Instructions[0].Opcode);
        }

        [Fact]
        public void DoorPatching_BatchSwap_NoCascade_And_SceneArcHelper()
        {
            var builder = new EventScriptFile.Builder();
            var d1 = EventScriptBuilderInstruction.CreateDoor(1, 0, 10, 0);
            var d2 = EventScriptBuilderInstruction.CreateDoor(2, 1, 20, 1);
            var end = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            builder.Instructions.AddRange(new[] { d1, d2, end });
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, d1, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, d2, 1, 0));

            var reachable = builder.FindDoorsReachableFromTrigger(1);
            Assert.Same(d2, Assert.Single(reachable));

            var swapMap = new Dictionary<EventScriptDoorTarget, EventScriptDoorTarget>
            {
                [new EventScriptDoorTarget(1, 0)] = new EventScriptDoorTarget(2, 1),
                [new EventScriptDoorTarget(2, 1)] = new EventScriptDoorTarget(1, 0),
            };
            Assert.Equal(2, builder.PatchDoors(swapMap));

            var script = builder.ToEventScriptFile();
            Assert.Equal(new EventScriptDoorTarget(2, 1), script.Instructions[0].DoorTarget);
            Assert.Equal(new EventScriptDoorTarget(1, 0), script.Instructions[1].DoorTarget);

            // Scene ARC round-trip helper
            var arcBuilder = new ArcFile.Builder();
            arcBuilder.Add(@"event\tr02.bes2", script.Data);
            var arc = arcBuilder.ToArcFile();
            Assert.True(EventScriptSceneArc.ContainsScript(arc, "tr02"));
            Assert.True(EventScriptSceneArc.ContainsScript(arc, @"event\tr02.bes2"));
            Assert.False(EventScriptSceneArc.ContainsScript(arc, "tr99"));

            var patchedArc = EventScriptSceneArc.PatchDoorsInSceneArc(arc, "tr02", b =>
            {
                Assert.Equal(1, b.PatchDoorsByTarget(new EventScriptDoorTarget(2, 1), new EventScriptDoorTarget(4, 0)));
            });
            var patchedScript = EventScriptSceneArc.ReadScript(patchedArc, "tr02");
            Assert.Equal(new EventScriptDoorTarget(4, 0), patchedScript.Instructions[0].DoorTarget);
            Assert.Equal(new EventScriptDoorTarget(1, 0), patchedScript.Instructions[1].DoorTarget);
        }

        [Fact]
        public void DoorPatching_Validation_Throws()
        {
            var builder = new EventScriptFile.Builder();
            var nop = new EventScriptBuilderInstruction(EventScriptOpcode.nop);
            var door = EventScriptBuilderInstruction.CreateDoor(5, 0, 12, 0);
            var orphanDoor = EventScriptBuilderInstruction.CreateDoor(6, 0, 13, 0);
            var end = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            builder.Instructions.AddRange(new[] { nop, door, end });

            Assert.Throws<ArgumentException>(() => builder.PatchDoor(nop, new EventScriptDoorTarget(1, 0)));
            Assert.Throws<ArgumentException>(() => builder.PatchDoor(door, new EventScriptDoorTarget(1, 0), cameraCut: 0, clearCameraCut: true));
            Assert.Throws<ArgumentException>(() => builder.PatchDoor(orphanDoor, new EventScriptDoorTarget(1, 0)));
            Assert.Throws<ArgumentException>(() => builder.PatchDoorAtOffset(EventScriptFile.HeaderSize, new EventScriptDoorTarget(1, 0)));
            Assert.Throws<ArgumentException>(() => builder.PatchDoorAtOffset(0x9999, new EventScriptDoorTarget(1, 0)));
            Assert.Throws<ArgumentException>(() => builder.ReplaceInstruction(orphanDoor, end));
            Assert.Throws<InvalidOperationException>(() => builder.ReplaceInstruction(nop, end));
        }

        [Fact]
        public void DoorPatching_PatchDoorsAtOffsets_HandlesSizeChanges_And_ValidatesAtomically()
        {
            var builder = new EventScriptFile.Builder();
            var d0 = EventScriptBuilderInstruction.CreateDoor(12, 2, 4, 1);
            var d1 = EventScriptBuilderInstruction.CreateDoorCamera(17, 1, 5, 0, 4);
            var d2 = EventScriptBuilderInstruction.CreateDoor(17, 0, 88, 0);
            var end = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            var jmpToD2 = EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.je, d2);
            var jmpToEnd = EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.jmp, end);

            builder.Instructions.AddRange(new[] { jmpToD2, d0, d1, d2, jmpToEnd, end });
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, d0, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, d1, 1, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, d2, 2, 0));

            var baseline = builder.ToEventScriptFile();
            var off0 = baseline.Instructions[1].Offset;
            var off1 = baseline.Instructions[2].Offset;
            var off2 = baseline.Instructions[3].Offset;

            // Patch earlier size-changing doors + later door using original offsets in one call (with ExpectedTarget verified)
            var patchedBuilder = baseline.ToBuilder();
            var updatedMap = patchedBuilder.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [off0] = new EventScriptDoorPatch(36, 3, cameraCut: 7, expectedTarget: new EventScriptDoorTarget(12, 2)),
                [off1] = new EventScriptDoorPatch(5, 0, clearCameraCut: true, expectedTarget: new EventScriptDoorTarget(17, 1)),
                [off2] = new EventScriptDoorPatch(4, 1, doorModelId: 90, doorDirection: 1, cameraCut: 2, expectedTarget: new EventScriptDoorTarget(17, 0)),
            });

            Assert.Equal(3, updatedMap.Count);
            Assert.Same(patchedBuilder.Instructions[1], updatedMap[off0]);
            Assert.Same(patchedBuilder.Instructions[2], updatedMap[off1]);
            Assert.Same(patchedBuilder.Instructions[3], updatedMap[off2]);

            var patched = patchedBuilder.ToEventScriptFile();
            Assert.Equal(baseline.Data.Length + 2 - 2 + 2, patched.Data.Length);

            Assert.Equal(EventScriptOpcode.door_camera, patched.Instructions[1].Opcode);
            Assert.Equal(new EventScriptDoorTarget(36, 3), patched.Instructions[1].DoorTarget);
            Assert.Equal((ushort)7, patched.Instructions[1].CameraCut);

            Assert.Equal(EventScriptOpcode.door, patched.Instructions[2].Opcode);
            Assert.False(patched.Instructions[2].HasCameraCut);
            Assert.Equal(new EventScriptDoorTarget(5, 0), patched.Instructions[2].DoorTarget);

            Assert.Equal(EventScriptOpcode.door_camera, patched.Instructions[3].Opcode);
            Assert.Equal(new EventScriptDoorTarget(4, 1), patched.Instructions[3].DoorTarget);
            Assert.Equal((ushort)90, patched.Instructions[3].DoorModelId);
            Assert.Equal((ushort)1, patched.Instructions[3].DoorDirection);
            Assert.Equal((ushort)2, patched.Instructions[3].CameraCut);

            Assert.Equal((uint)patched.Instructions[1].Offset, patched.Triggers[0].CodeOffset);
            Assert.Equal((uint)patched.Instructions[2].Offset, patched.Triggers[1].CodeOffset);
            Assert.Equal((uint)patched.Instructions[3].Offset, patched.Triggers[2].CodeOffset);
            Assert.Equal((uint)patched.Instructions[3].Offset, patched.Instructions[0].BranchTargetOffset);
            Assert.Equal((uint)patched.Instructions[5].Offset, patched.Instructions[4].BranchTargetOffset);

            // Second size-shift case: only off0 grows (+2), off2 still resolves by original offset via immutable API
            var twoDoorPatched = baseline.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [off0] = new EventScriptDoorPatch(10, 0, cameraCut: 1),
                [off2] = new EventScriptDoorPatch(11, 2),
            });
            Assert.Equal(baseline.Data.Length + 2, twoDoorPatched.Data.Length);
            Assert.Equal(new EventScriptDoorTarget(10, 0), twoDoorPatched.Instructions[1].DoorTarget);
            Assert.Equal((ushort)1, twoDoorPatched.Instructions[1].CameraCut);
            Assert.Equal(new EventScriptDoorTarget(11, 2), twoDoorPatched.Instructions[3].DoorTarget);
            Assert.Equal(off2 + 2, twoDoorPatched.Instructions[3].Offset);

            // Immutable EventScriptDoorTarget batch overload with clearCameraCut: true
            var targetBatchPatched = baseline.PatchDoorsAtOffsets(
                new Dictionary<int, EventScriptDoorTarget>
                {
                    [off1] = new EventScriptDoorTarget(6, 0),
                    [off2] = new EventScriptDoorTarget(7, 1),
                },
                clearCameraCut: true);
            Assert.Equal(baseline.Data.Length - 2, targetBatchPatched.Data.Length);
            Assert.Equal(EventScriptOpcode.door, targetBatchPatched.Instructions[2].Opcode);
            Assert.Equal(new EventScriptDoorTarget(6, 0), targetBatchPatched.Instructions[2].DoorTarget);
            Assert.Equal(new EventScriptDoorTarget(7, 1), targetBatchPatched.Instructions[3].DoorTarget);

            // Empty batch is a no-op
            var emptyBuilder = baseline.ToBuilder();
            Assert.Empty(emptyBuilder.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>()));
            Assert.Equal(baseline.Data.ToArray(), emptyBuilder.ToEventScriptFile().Data.ToArray());

            // Atomic validation: valid off0 + invalid/incompatible second entry mutates nothing
            var beforeBytes = baseline.Data.ToArray();
            var atomicMissing = baseline.ToBuilder();
            Assert.Throws<ArgumentException>(() => atomicMissing.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [off0] = new EventScriptDoorPatch(99, 0, cameraCut: 3),
                [0x9999] = new EventScriptDoorPatch(1, 0),
            }));
            Assert.Equal(beforeBytes, atomicMissing.ToEventScriptFile().Data.ToArray());

            var atomicNonDoor = baseline.ToBuilder();
            Assert.Throws<ArgumentException>(() => atomicNonDoor.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [off0] = new EventScriptDoorPatch(99, 0, cameraCut: 3),
                [baseline.Instructions[0].Offset] = new EventScriptDoorPatch(1, 0),
            }));
            Assert.Equal(beforeBytes, atomicNonDoor.ToEventScriptFile().Data.ToArray());

            // door_no_fade_out incompatibility later in batch must also roll back cleanly
            var noFadeBuilder = new EventScriptFile.Builder();
            var nfDoor0 = EventScriptBuilderInstruction.CreateDoor(12, 2, 4, 1);
            var nfDoor1 = EventScriptBuilderInstruction.CreateDoorNoFadeOut(14, 1, 111, 0);
            noFadeBuilder.Instructions.AddRange(new[] { nfDoor0, nfDoor1, new EventScriptBuilderInstruction(EventScriptOpcode.exit) });
            var nfBaseline = noFadeBuilder.ToEventScriptFile();
            var nfBefore = nfBaseline.Data.ToArray();
            var nfAtomic = nfBaseline.ToBuilder();
            Assert.Throws<InvalidOperationException>(() => nfAtomic.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [nfBaseline.Instructions[0].Offset] = new EventScriptDoorPatch(5, 0, cameraCut: 1),
                [nfBaseline.Instructions[1].Offset] = new EventScriptDoorPatch(6, 0, cameraCut: 2),
            }));
            Assert.Equal(nfBefore, nfAtomic.ToEventScriptFile().Data.ToArray());

            // Mismatched ExpectedTarget alongside a valid patch in the same batch mutates nothing
            var atomicWrongExpected = baseline.ToBuilder();
            var mismatchEx = Assert.Throws<InvalidOperationException>(() => atomicWrongExpected.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [off0] = new EventScriptDoorPatch(99, 0, cameraCut: 3, expectedTarget: new EventScriptDoorTarget(12, 2)),
                [off1] = new EventScriptDoorPatch(5, 0, clearCameraCut: true, expectedTarget: new EventScriptDoorTarget(17, 0)),
            }));
            Assert.Contains($"0x{off1:X}", mismatchEx.Message);
            Assert.Contains(new EventScriptDoorTarget(17, 1).ToString(), mismatchEx.Message);
            Assert.Contains(new EventScriptDoorTarget(17, 0).ToString(), mismatchEx.Message);
            Assert.Equal(beforeBytes, atomicWrongExpected.ToEventScriptFile().Data.ToArray());

            // Single-instruction PatchDoor / PatchDoorAtOffset enforce ValidatePatchForInstruction
            var singleBuilder = baseline.ToBuilder();
            var singleMismatchEx = Assert.Throws<InvalidOperationException>(() =>
                singleBuilder.PatchDoorAtOffset(off1, new EventScriptDoorPatch(5, 0, expectedTarget: new EventScriptDoorTarget(17, 0))));
            Assert.Contains($"0x{off1:X}", singleMismatchEx.Message);
            Assert.Contains(new EventScriptDoorTarget(17, 1).ToString(), singleMismatchEx.Message);
            Assert.Contains(new EventScriptDoorTarget(17, 0).ToString(), singleMismatchEx.Message);
            Assert.Throws<InvalidOperationException>(() =>
                singleBuilder.PatchDoor(singleBuilder.Instructions[2], new EventScriptDoorPatch(5, 0, expectedTarget: new EventScriptDoorTarget(17, 0))));
            var nonDoorArgEx = Assert.Throws<ArgumentException>(() =>
                singleBuilder.PatchDoor(singleBuilder.Instructions[0], new EventScriptDoorPatch(5, 0)));
            Assert.Equal("patch", nonDoorArgEx.ParamName);
            var nonDoorOffEx = Assert.Throws<ArgumentException>(() =>
                singleBuilder.PatchDoorAtOffset(baseline.Instructions[0].Offset, new EventScriptDoorPatch(5, 0)));
            Assert.Equal("patch", nonDoorOffEx.ParamName);
            Assert.Equal(beforeBytes, singleBuilder.ToEventScriptFile().Data.ToArray());

            // EventScriptDoorPatch ctor validation and value equality
            Assert.Throws<ArgumentException>(() => new EventScriptDoorPatch(1, 0, cameraCut: 1, clearCameraCut: true));
            var expectedOrig = new EventScriptDoorTarget(5, 0);
            var p1 = new EventScriptDoorPatch(5, 0, doorModelId: 12, doorDirection: 1, clearCameraCut: true);
            var p2 = new EventScriptDoorPatch(new EventScriptDoorTarget(5, 0), 12, 1, null, true);
            var p3 = new EventScriptDoorPatch(5, 0, cameraCut: 2);
            var pWithExp1 = new EventScriptDoorPatch(6, 0, expectedTarget: expectedOrig);
            var pWithExp2 = new EventScriptDoorPatch(new EventScriptDoorTarget(6, 0), expectedTarget: expectedOrig);
            Assert.True(p1 == p2);
            Assert.True(p1 != p3);
            Assert.True(p1 != pWithExp1);
            Assert.True(pWithExp1 == pWithExp2);
            Assert.Equal(pWithExp1.GetHashCode(), pWithExp2.GetHashCode());
            Assert.True(p1.Equals((object)p2));
            Assert.Equal(p1.GetHashCode(), p2.GetHashCode());
            Assert.Contains("clearCameraCut=true", p1.ToString());
            Assert.Contains("cut=2", p3.ToString());
            Assert.Contains($"expected=({expectedOrig})", pWithExp1.ToString());
        }

        [Fact]
        public void DoorPatching_PatchDoors_PerTargetCameraCut_And_NoCascade()
        {
            var builder = new EventScriptFile.Builder();
            var dPlain = EventScriptBuilderInstruction.CreateDoor(1, 0, 10, 0);
            var dCamCut4 = EventScriptBuilderInstruction.CreateDoorCamera(17, 1, 5, 0, 4);
            var dCamCut0A = EventScriptBuilderInstruction.CreateDoorCamera(17, 0, 88, 0, 0);
            var dCamCut0B = EventScriptBuilderInstruction.CreateDoorCamera(17, 0, 88, 0, 0);
            var end = new EventScriptBuilderInstruction(EventScriptOpcode.exit);
            var jumpToB = EventScriptBuilderInstruction.CreateBranch(EventScriptOpcode.je, dCamCut0B);

            builder.Instructions.AddRange(new[] { dPlain, dCamCut4, jumpToB, dCamCut0A, dCamCut0B, end });
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, dPlain, 0, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, dCamCut4, 1, 0));
            builder.Triggers.Add(new EventScriptBuilderTrigger(EventScriptConditionType.DoorInteract, dCamCut0A, 2, 0));

            var baseline = builder.ToEventScriptFile();

            var patchMap = new Dictionary<EventScriptDoorTarget, EventScriptDoorPatch>
            {
                [new EventScriptDoorTarget(1, 0)] = new EventScriptDoorPatch(17, 1, cameraCut: 4),
                [new EventScriptDoorTarget(17, 1)] = new EventScriptDoorPatch(5, 0, clearCameraCut: true),
                [new EventScriptDoorTarget(17, 0)] = new EventScriptDoorPatch(1, 0, doorModelId: 99, doorDirection: 1, cameraCut: 2),
            };

            var patched = baseline.PatchDoors(patchMap);
            Assert.Equal(baseline.Data.Length + 2 - 2, patched.Data.Length);

            // (1,0) -> (17,1) cut=4 (no cascade into (17,1) -> (5,0))
            Assert.Equal(EventScriptOpcode.door_camera, patched.Instructions[0].Opcode);
            Assert.Equal(new EventScriptDoorTarget(17, 1), patched.Instructions[0].DoorTarget);
            Assert.Equal((ushort)4, patched.Instructions[0].CameraCut);

            // (17,1) -> (5,0) cleared to plain door
            Assert.Equal(EventScriptOpcode.door, patched.Instructions[1].Opcode);
            Assert.False(patched.Instructions[1].HasCameraCut);
            Assert.Equal(new EventScriptDoorTarget(5, 0), patched.Instructions[1].DoorTarget);

            // Both (17,0) opcodes -> (1,0) with cut=2 and overridden model/dir
            Assert.Equal(EventScriptOpcode.door_camera, patched.Instructions[3].Opcode);
            Assert.Equal(new EventScriptDoorTarget(1, 0), patched.Instructions[3].DoorTarget);
            Assert.Equal((ushort)99, patched.Instructions[3].DoorModelId);
            Assert.Equal((ushort)1, patched.Instructions[3].DoorDirection);
            Assert.Equal((ushort)2, patched.Instructions[3].CameraCut);

            Assert.Equal(EventScriptOpcode.door_camera, patched.Instructions[4].Opcode);
            Assert.Equal(new EventScriptDoorTarget(1, 0), patched.Instructions[4].DoorTarget);
            Assert.Equal((ushort)2, patched.Instructions[4].CameraCut);

            Assert.Equal((uint)patched.Instructions[4].Offset, patched.Instructions[2].BranchTargetOffset);
            Assert.Equal((uint)patched.Instructions[3].Offset, patched.Triggers[2].CodeOffset);

            // Atomic validation when a later door in the script is door_no_fade_out and patch requests cameraCut
            var noFadeBuilder = new EventScriptFile.Builder();
            var nf0 = EventScriptBuilderInstruction.CreateDoor(5, 0, 10, 0);
            var nf1 = EventScriptBuilderInstruction.CreateDoorNoFadeOut(6, 0, 20, 0);
            noFadeBuilder.Instructions.AddRange(new[] { nf0, nf1, new EventScriptBuilderInstruction(EventScriptOpcode.exit) });
            var nfFile = noFadeBuilder.ToEventScriptFile();
            var nfBytesBefore = nfFile.Data.ToArray();
            var nfFailBuilder = nfFile.ToBuilder();
            Assert.Throws<InvalidOperationException>(() => nfFailBuilder.PatchDoors(new Dictionary<EventScriptDoorTarget, EventScriptDoorPatch>
            {
                [new EventScriptDoorTarget(5, 0)] = new EventScriptDoorPatch(1, 0, cameraCut: 1),
                [new EventScriptDoorTarget(6, 0)] = new EventScriptDoorPatch(2, 0, cameraCut: 2),
            }));
            Assert.Equal(nfBytesBefore, nfFailBuilder.ToEventScriptFile().Data.ToArray());
        }

        [Fact]
        public void SceneArc_PatchScriptInAllSceneArcs_PatchesOnce_WritesAll_And_RejectsDivergence()
        {
            var rootDir = Path.Combine(Path.GetTempPath(), $"biohazard-utils-scene-{Guid.NewGuid():N}");
            var inputDir = Path.Combine(rootDir, "in");
            var outputDir = Path.Combine(rootDir, "out");
            var divergeOutDir = Path.Combine(rootDir, "diverge-out");

            try
            {
                Directory.CreateDirectory(inputDir);

                var script = new EventScriptFile(CreateSyntheticBes2());
                var extraA = new byte[] { 1, 2, 3, 4, 5 };
                var extraB = new byte[] { 9, 8, 7, 6 };

                var tr02Builder = new ArcFile.Builder();
                tr02Builder.Add(@"event\tr02.bes2", script.Data);
                tr02Builder.Add(@"scene\extra_a", 0x12345678u, extraA);
                var tr02Orig = tr02Builder.ToArcFile();
                File.WriteAllBytes(Path.Combine(inputDir, "tr02.arc"), tr02Orig.Data.ToArray());

                var tr10Builder = new ArcFile.Builder();
                tr10Builder.Add(@"scene\extra_b", 0x87654321u, extraB);
                tr10Builder.Add(@"event\tr02.bes2", script.Data);
                var tr10Orig = tr10Builder.ToArcFile();
                File.WriteAllBytes(Path.Combine(inputDir, "tr10.arc"), tr10Orig.Data.ToArray());

                var unrelatedBuilder = new ArcFile.Builder();
                unrelatedBuilder.Add(@"event\tr05.bes2", script.Data);
                File.WriteAllBytes(Path.Combine(inputDir, "tr05.arc"), unrelatedBuilder.ToArcFile().Data.ToArray());

                // 1. In-memory helper runs patchAction once and patches both sharing ARCs while keeping untouched streams
                var calls = 0;
                var inMemoryResults = EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", b =>
                {
                    calls++;
                    Assert.Equal(1, b.PatchDoorsByTarget(new EventScriptDoorTarget(12, 2), new EventScriptDoorTarget(4, 0)));
                });

                Assert.Equal(1, calls);
                Assert.Equal(new[] { "tr02.arc", "tr10.arc" }, inMemoryResults.Select(r => r.FileName).ToArray());

                var patchedTr02 = inMemoryResults[0].Archive;
                Assert.True(tr02Orig.GetCompressedData(1).Span.SequenceEqual(patchedTr02.GetCompressedData(1).Span));
                Assert.Equal(new EventScriptDoorTarget(4, 0), EventScriptSceneArc.ReadScript(patchedTr02, "tr02").Instructions[5].DoorTarget);

                var patchedTr10 = inMemoryResults[1].Archive;
                Assert.True(tr10Orig.GetCompressedData(0).Span.SequenceEqual(patchedTr10.GetCompressedData(0).Span));
                Assert.Equal(new EventScriptDoorTarget(4, 0), EventScriptSceneArc.ReadScript(patchedTr10, "tr02").Instructions[5].DoorTarget);

                // 2. Disk-writing overload runs patchAction once and emits only matching ARCs
                calls = 0;
                var writtenPaths = EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", outputDir, b =>
                {
                    calls++;
                    Assert.Equal(1, b.PatchDoorsByTarget(new EventScriptDoorTarget(17, 1), new EventScriptDoorTarget(5, 0), clearCameraCut: true));
                });

                Assert.Equal(1, calls);
                Assert.Equal(new[] { "tr02.arc", "tr10.arc" }, writtenPaths.Select(Path.GetFileName).ToArray());
                Assert.True(File.Exists(Path.Combine(outputDir, "tr02.arc")));
                Assert.True(File.Exists(Path.Combine(outputDir, "tr10.arc")));
                Assert.False(File.Exists(Path.Combine(outputDir, "tr05.arc")));

                var reloadedTr10 = new ArcFile(Path.Combine(outputDir, "tr10.arc"));
                var reloadedScript = EventScriptSceneArc.ReadScript(reloadedTr10, "tr02");
                Assert.Equal(EventScriptOpcode.door, reloadedScript.Instructions[6].Opcode);
                Assert.Equal(new EventScriptDoorTarget(5, 0), reloadedScript.Instructions[6].DoorTarget);

                // 2b. Re-writing into an already-populated separate outputDir replaces existing files without leftover temps
                calls = 0;
                var rewrittenPaths = EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", outputDir, b =>
                {
                    calls++;
                    Assert.Equal(1, b.PatchDoorsByTarget(new EventScriptDoorTarget(17, 1), new EventScriptDoorTarget(6, 2), clearCameraCut: true));
                });
                Assert.Equal(1, calls);
                Assert.Equal(new[] { "tr02.arc", "tr10.arc" }, rewrittenPaths.Select(Path.GetFileName).ToArray());
                Assert.Empty(Directory.GetFiles(outputDir, "*.tmp"));
                Assert.Equal(new EventScriptDoorTarget(6, 2), EventScriptSceneArc.ReadScript(new ArcFile(Path.Combine(outputDir, "tr02.arc")), "tr02").Instructions[6].DoorTarget);

                // 2c. Same directory (including trailing separators and '.' segments) is rejected without modifying inputs
                var tr02DiskBytes = File.ReadAllBytes(Path.Combine(inputDir, "tr02.arc"));
                var tr10DiskBytes = File.ReadAllBytes(Path.Combine(inputDir, "tr10.arc"));
                var sameDirForms = new[]
                {
                    inputDir,
                    inputDir + Path.DirectorySeparatorChar,
                    inputDir + "/",
                    Path.Combine(inputDir, "."),
                };
                foreach (var sameDir in sameDirForms)
                {
                    calls = 0;
                    var sameEx = Assert.Throws<ArgumentException>(() =>
                        EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", sameDir, _ => calls++));
                    Assert.Equal("outputDirectory", sameEx.ParamName);
                    Assert.Equal(0, calls);
                }
                Assert.Equal(tr02DiskBytes, File.ReadAllBytes(Path.Combine(inputDir, "tr02.arc")));
                Assert.Equal(tr10DiskBytes, File.ReadAllBytes(Path.Combine(inputDir, "tr10.arc")));

                // 3. Diverging copy across sharing ARCs throws InvalidDataException before calling patchAction or creating outputDir
                var divergedScript = script.PatchDoorAtOffset(script.Instructions[5].Offset, new EventScriptDoorTarget(99, 0));
                File.WriteAllBytes(Path.Combine(inputDir, "tr10.arc"), EventScriptSceneArc.ReplaceScript(tr10Orig, "tr02", divergedScript).Data.ToArray());

                calls = 0;
                var ex = Assert.Throws<InvalidDataException>(() =>
                    EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", divergeOutDir, _ => calls++));
                Assert.Equal(0, calls);
                Assert.Contains("tr02.arc", ex.Message);
                Assert.Contains("tr10.arc", ex.Message);
                Assert.False(Directory.Exists(divergeOutDir));

                // 4. Validation errors
                Assert.Throws<FileNotFoundException>(() => EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr99", _ => { }));
                Assert.Throws<ArgumentNullException>(() => EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", null!, _ => { }));
                Assert.Throws<ArgumentException>(() => EventScriptSceneArc.PatchScriptInAllSceneArcs(inputDir, "tr02", "   ", _ => { }));
            }
            finally
            {
                if (Directory.Exists(rootDir))
                    Directory.Delete(rootDir, true);
            }
        }
    }
}
