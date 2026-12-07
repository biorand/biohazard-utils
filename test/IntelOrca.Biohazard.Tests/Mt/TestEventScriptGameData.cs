using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventScript;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestEventScriptGameData
    {
        private readonly ITestOutputHelper _output;

        public TestEventScriptGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string EventDirectory => Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "event");
        private static string SceneArcDirectory => Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "scene");

        private static bool IsLeechHunterScript(string stem)
        {
            return stem.Length == 5 && (stem[4] == 'b' || stem[4] == 'B');
        }

        /// <summary>
        /// Parses, round-trips (both directly and by rebuilding every instruction from typed operands),
        /// and disassembles all 152 loose .bes2 scripts under nativePC/event.
        /// </summary>
        [Re0Fact]
        public void RoundTrip_AllLooseScripts()
        {
            var files = Directory.GetFiles(EventDirectory, "*.bes2").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.Equal(152, files.Length);

            var totalTriggers = 0;
            var totalInstructions = 0;
            var mainScripts = 0;
            var lhScripts = 0;
            var mainDoors = 0;
            var mainDoorCamera = 0;
            var mainDoorNoFadeOut = 0;
            var lhDoors = 0;
            var savePoints = 0;
            var setDeltaTimers = 0;
            var checkDeltaTimers = 0;

            foreach (var path in files)
            {
                var stem = Path.GetFileNameWithoutExtension(path);
                var isLh = IsLeechHunterScript(stem);
                if (isLh)
                    lhScripts++;
                else
                    mainScripts++;

                var raw = File.ReadAllBytes(path);
                var file = new EventScriptFile(raw);

                // 1. Unchanged round-trip is byte-identical
                var unchanged = file.ToBuilder().ToEventScriptFile();
                Assert.True(raw.AsSpan().SequenceEqual(unchanged.Data.Span), $"{stem}.bes2 differs after unchanged rebuild.");

                // 2. Rebuild from typed operands + symbolic targets only
                var fromFields = RebuildFromTypedFields(file);
                Assert.True(raw.AsSpan().SequenceEqual(fromFields.Data.Span), $"{stem}.bes2 differs after rebuild from typed fields.");

                // 3. Disassembly succeeds cleanly and includes every instruction offset
                var disasm = file.Disassemble();
                Assert.False(string.IsNullOrWhiteSpace(disasm));

                totalTriggers += file.Triggers.Count;
                totalInstructions += file.Instructions.Count;

                foreach (var insn in file.Instructions)
                {
                    Assert.Contains($"0x{insn.Offset:X4}:", disasm);

                    if (insn.HasBranchTarget)
                    {
                        var target = insn.BranchTargetOffset!.Value;
                        if (string.Equals(stem, "sh0e", StringComparison.OrdinalIgnoreCase) && insn.Offset == 0x0899)
                        {
                            Assert.Equal(EventScriptOpcode.gosub, insn.Opcode);
                            Assert.Equal(0u, target);
                        }
                        else
                        {
                            Assert.NotEqual(-1, file.IndexOfInstructionAtOffset((int)target));
                        }
                    }

                    if (insn.IsDoor)
                    {
                        if (isLh)
                        {
                            Assert.Equal(EventScriptOpcode.door, insn.Opcode);
                            lhDoors++;
                        }
                        else
                        {
                            if (insn.Opcode == EventScriptOpcode.door)
                                mainDoors++;
                            else if (insn.Opcode == EventScriptOpcode.door_camera)
                                mainDoorCamera++;
                            else if (insn.Opcode == EventScriptOpcode.door_no_fade_out)
                                mainDoorNoFadeOut++;
                            else
                                Assert.Fail($"Unexpected door opcode {insn.Opcode} in {stem}.bes2.");
                        }
                    }

                    if (insn.Opcode == EventScriptOpcode.save_point)
                        savePoints++;
                    else if (insn.Opcode == EventScriptOpcode.SetDeltaTimer)
                        setDeltaTimers++;
                    else if (insn.Opcode == EventScriptOpcode.CheckDeltaTimer)
                        checkDeltaTimers++;
                }

                if (string.Equals(stem, "pl0b", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.True(file.Triggers[7].IsDisabled);
                }
            }

            Assert.Equal(109, mainScripts);
            Assert.Equal(43, lhScripts);
            Assert.Equal(1484, totalTriggers);
            Assert.Equal(24461, totalInstructions);
            Assert.Equal(245, mainDoors);
            Assert.Equal(3, mainDoorCamera);
            Assert.Equal(1, mainDoorNoFadeOut);
            Assert.Equal(93, lhDoors);
            Assert.Equal(12, savePoints);
            Assert.Equal(1, setDeltaTimers);
            Assert.Equal(15, checkDeltaTimers);

            _output.WriteLine($"{files.Length} loose .bes2 ({mainScripts} main, {lhScripts} LH), {totalTriggers} triggers, {totalInstructions} instructions, {mainDoors + mainDoorCamera + mainDoorNoFadeOut} main doors, {lhDoors} LH doors");
        }

        private static EventScriptFile RebuildFromTypedFields(EventScriptFile file)
        {
            var builder = new EventScriptFile.Builder();
            file.HeaderPadding.Span.CopyTo(builder.HeaderPadding);

            var byOffset = new Dictionary<int, EventScriptBuilderInstruction>(file.Instructions.Count);
            foreach (var insn in file.Instructions)
            {
                var b = new EventScriptBuilderInstruction(insn.Opcode);
                for (var i = 0; i < insn.OperandCount; i++)
                {
                    var type = insn.Info.Operands[i];
                    switch (type)
                    {
                        case EventScriptOperandType.U1:
                        case EventScriptOperandType.Rn:
                            b.SetByte(i, insn.GetByte(i));
                            break;
                        case EventScriptOperandType.S1:
                            b.SetSByte(i, insn.GetSByte(i));
                            break;
                        case EventScriptOperandType.U2:
                        case EventScriptOperandType.Fn:
                            b.SetUInt16(i, insn.GetUInt16(i));
                            break;
                        case EventScriptOperandType.S2:
                            b.SetInt16(i, insn.GetInt16(i));
                            break;
                        case EventScriptOperandType.U4:
                            b.SetUInt32(i, insn.GetUInt32(i));
                            break;
                        case EventScriptOperandType.S4:
                            b.SetInt32(i, insn.GetInt32(i));
                            break;
                        case EventScriptOperandType.F4:
                            b.SetSingleBits(i, insn.GetSingleBits(i));
                            break;
                    }
                }
                builder.Instructions.Add(b);
                byOffset.Add(insn.Offset, b);
            }

            foreach (var tr in file.Triggers)
            {
                EventScriptBuilderInstruction target = null;
                if (!tr.IsDisabled)
                    target = byOffset[(int)tr.CodeOffset];
                builder.Triggers.Add(new EventScriptBuilderTrigger(tr.ConditionType, target, tr.Param1, tr.Param2));
            }

            for (var i = 0; i < file.Instructions.Count; i++)
            {
                var insn = file.Instructions[i];
                if (insn.HasBranchTarget)
                {
                    var targetOffset = insn.BranchTargetOffset!.Value;
                    if (targetOffset != 0)
                        builder.Instructions[i].BranchTarget = byOffset[(int)targetOffset];
                }
            }

            return builder.ToEventScriptFile();
        }

        /// <summary>
        /// Reads all 218 rEventScript (.bes2) entries packed inside nativePC/arc/scene/*.arc,
        /// confirms byte-identity with loose nativePC/event/*.bes2, and verifies round-trip and disassembly.
        /// </summary>
        [Re0Fact]
        public void RoundTrip_AllSceneArcScripts()
        {
            Assert.True(ArcResourceTypes.TryGetHash("bes2", out var bes2Hash));
            var arcFiles = Directory.GetFiles(SceneArcDirectory, "*.arc").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.NotEmpty(arcFiles);

            var looseByStem = Directory.GetFiles(EventDirectory, "*.bes2")
                .ToDictionary(Path.GetFileNameWithoutExtension, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);

            var entryCount = 0;
            foreach (var arcPath in arcFiles)
            {
                var arc = new ArcFile(arcPath);
                for (var i = 0; i < arc.Count; i++)
                {
                    if (arc[i].TypeHash != bes2Hash)
                        continue;

                    entryCount++;
                    var data = arc.GetFileData(i);
                    var stem = Path.GetFileName(arc[i].Path.Replace('\\', '/'));
                    Assert.True(looseByStem.TryGetValue(stem, out var loose), $"No loose script matching {arc[i].FullPath}.");
                    Assert.True(data.Span.SequenceEqual(loose), $"{arc[i].FullPath} in {Path.GetFileName(arcPath)} differs from loose {stem}.bes2.");

                    var script = new EventScriptFile(data);
                    var rebuilt = script.ToBuilder().ToEventScriptFile();
                    Assert.True(data.Span.SequenceEqual(rebuilt.Data.Span), $"{arc[i].FullPath} differs after rebuild.");
                    Assert.False(string.IsNullOrWhiteSpace(script.Disassemble()));
                }
            }

            Assert.Equal(218, entryCount);
            _output.WriteLine($"{entryCount} .bes2 entries across {arcFiles.Length} scene archives");
        }

        /// <summary>
        /// Patches the door target in tr0d.arc and writes a new .arc without recompressing other entries,
        /// then inserts an instruction into tr00.bes2 to verify trigger and branch relocation on real game data.
        /// </summary>
        [Re0Fact]
        public void Example_PatchDoorAndWriteArc()
        {
            var arcPath = Path.Combine(SceneArcDirectory, "tr0d.arc");
            var arc = new ArcFile(arcPath);
            const string scriptPath = @"event\tr0d.bes2";

            var script = new EventScriptFile(arc.GetFileData(scriptPath));
            var builder = script.ToBuilder();
            var door = builder.Instructions.First(x => x.IsDoor);
            Assert.Equal(12, door.TargetRoomId);
            Assert.Equal(2, door.TargetEntry);

            door.TargetRoomId = 36;
            door.TargetEntry = 1;
            door.DoorModelId = 7;
            door.DoorDirection = 0;

            var arcBuilder = arc.ToBuilder();
            arcBuilder.Replace(scriptPath, builder.ToEventScriptFile().Data);
            var tempPath = Path.Combine(Path.GetTempPath(), $"tr0d-{Guid.NewGuid():N}.arc");
            try
            {
                File.WriteAllBytes(tempPath, arcBuilder.ToArcFile().Data.ToArray());

                var patchedArc = new ArcFile(tempPath);
                Assert.Equal(arc.Count, patchedArc.Count);
                for (var i = 0; i < arc.Count; i++)
                {
                    Assert.Equal(arc[i].FullPath, patchedArc[i].FullPath);
                    if (!string.Equals(arc[i].FullPath, scriptPath, StringComparison.OrdinalIgnoreCase))
                        Assert.True(arc.GetCompressedData(i).Span.SequenceEqual(patchedArc.GetCompressedData(i).Span));
                }

                var patchedScript = new EventScriptFile(patchedArc.GetFileData(scriptPath));
                var patchedDoor = patchedScript.Instructions.First(x => x.IsDoor);
                Assert.Equal(36, patchedDoor.TargetRoomId);
                Assert.Equal(1, patchedDoor.TargetEntry);
                Assert.Equal(7, patchedDoor.DoorModelId);
                Assert.Equal(0, patchedDoor.DoorDirection);
            }
            finally
            {
                File.Delete(tempPath);
            }

            // Relocation check on tr00.bes2: insert a FlagSet at the start of bytecode
            var tr00 = new EventScriptFile(Path.Combine(EventDirectory, "tr00.bes2"));
            var tr00Builder = tr00.ToBuilder();
            var injected = EventScriptBuilderInstruction.CreateFlagSet(123, 1);
            tr00Builder.Instructions.Insert(0, injected);
            var tr00Patched = tr00Builder.ToEventScriptFile();

            Assert.Equal(tr00.Data.Length + injected.Length, tr00Patched.Data.Length);
            for (var i = 0; i < tr00.Triggers.Count; i++)
            {
                Assert.Equal(tr00.Triggers[i].CodeOffset + (uint)injected.Length, tr00Patched.Triggers[i].CodeOffset);
            }
            for (var i = 0; i < tr00.Instructions.Count; i++)
            {
                var origInsn = tr00.Instructions[i];
                var newInsn = tr00Patched.Instructions[i + 1];
                Assert.Equal(origInsn.Offset + injected.Length, newInsn.Offset);
                if (origInsn.HasBranchTarget)
                {
                    Assert.Equal(origInsn.BranchTargetOffset!.Value + (uint)injected.Length, newInsn.BranchTargetOffset!.Value);
                }
            }
        }
    }
}
