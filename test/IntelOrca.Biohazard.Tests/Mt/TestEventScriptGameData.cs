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
                else if (string.Equals(stem, "dm0a", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Contains("cond=25 (EnemyDeathTypeAll)", disasm);
                    Assert.Contains("p1=47 (0x2F)", disasm);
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

        /// <summary>
        /// Audits all 249 main-game door opcodes (245 logical doors) and 93 Leech Hunter door opcodes
        /// across all 152 loose .bes2 scripts, verifying CFG reachability, model/direction invariants,
        /// and presence of every referenced d*.arc door archive.
        /// </summary>
        [Re0Fact]
        public void InspectAllDoors_MainGameAndLeechHunter()
        {
            var doorArcDir = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "game", "d");
            var files = Directory.GetFiles(EventDirectory, "*.bes2").OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
            Assert.Equal(152, files.Length);

            var mainOpcodeCount = 0;
            var mainPlainCount = 0;
            var mainCameraCount = 0;
            var mainNoFadeCount = 0;
            var mainModelZeroCount = 0;
            var mainLogicalDoors = new Dictionary<(string Stem, EventScriptDoorTarget Target), List<EventScriptDoorInfo>>();

            var lhOpcodeCount = 0;
            var lhLogicalDoors = new HashSet<(string Stem, EventScriptDoorTarget Target)>();
            var unreachableLhDoors = new List<(string Stem, int Offset, EventScriptDoorTarget Target)>();

            foreach (var path in files)
            {
                var stem = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                var isLh = IsLeechHunterScript(stem);
                var script = new EventScriptFile(path);
                var doors = script.GetDoors();

                foreach (var door in doors)
                {
                    Assert.True(door.DoorDirection == 0 || door.DoorDirection == 1, $"{stem}.bes2 door at 0x{door.Offset:X4} has unexpected dir {door.DoorDirection}.");
                    if (door.DoorModelId == 0)
                        Assert.Equal((ushort)0, door.DoorDirection);

                    var doorArcPath = Path.Combine(doorArcDir, $"d{door.DoorModelId:x2}.arc");
                    Assert.True(File.Exists(doorArcPath), $"Missing door archive {doorArcPath} for {stem}.bes2 0x{door.Offset:X4}.");

                    if (isLh)
                    {
                        lhOpcodeCount++;
                        Assert.Equal(EventScriptOpcode.door, door.Opcode);
                        Assert.True(lhLogicalDoors.Add((stem, door.Target)), $"Duplicate LH door {stem} -> {door.Target}.");
                        if (door.TriggerIndices.Count == 0)
                            unreachableLhDoors.Add((stem, door.Offset, door.Target));
                    }
                    else
                    {
                        Assert.True(door.TriggerIndices.Count > 0, $"{stem}.bes2 door at 0x{door.Offset:X4} is unreachable from all triggers.");
                        mainOpcodeCount++;
                        if (door.DoorModelId == 0)
                            mainModelZeroCount++;

                        if (door.Opcode == EventScriptOpcode.door)
                            mainPlainCount++;
                        else if (door.Opcode == EventScriptOpcode.door_camera)
                            mainCameraCount++;
                        else if (door.Opcode == EventScriptOpcode.door_no_fade_out)
                            mainNoFadeCount++;
                        else
                            Assert.Fail($"Unexpected door opcode {door.Opcode} in {stem}.bes2.");

                        var key = (stem, door.Target);
                        if (!mainLogicalDoors.TryGetValue(key, out var list))
                        {
                            list = new List<EventScriptDoorInfo>();
                            mainLogicalDoors.Add(key, list);
                        }
                        list.Add(door);
                    }
                }
            }

            Assert.Equal(249, mainOpcodeCount);
            Assert.Equal(245, mainPlainCount);
            Assert.Equal(3, mainCameraCount);
            Assert.Equal(1, mainNoFadeCount);
            Assert.Equal(5, mainModelZeroCount);
            Assert.Equal(245, mainLogicalDoors.Count);
            Assert.Equal(93, lhOpcodeCount);
            Assert.Equal(93, lhLogicalDoors.Count);
            Assert.Equal(
                new[]
                {
                    ("sh07b", 0x018E, new EventScriptDoorTarget(99, 0)),
                    ("sh11b", 0x0160, new EventScriptDoorTarget(54, 0)),
                    ("sh1db", 0x01DC, new EventScriptDoorTarget(45, 1)),
                    ("sh1eb", 0x0134, new EventScriptDoorTarget(166, 0)),
                },
                unreachableLhDoors.ToArray());

            var multiOpcodeKeys = mainLogicalDoors
                .Where(kvp => kvp.Value.Count > 1)
                .Select(kvp => kvp.Key)
                .OrderBy(k => k.Stem, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(
                new[]
                {
                    ("ch00", new EventScriptDoorTarget(131, 0)),
                    ("ch04", new EventScriptDoorTarget(131, 0)),
                    ("pl0b", new EventScriptDoorTarget(158, 0)),
                    ("tr0f", new EventScriptDoorTarget(17, 0)),
                },
                multiOpcodeKeys);
        }

        [Re0Fact]
        public void SceneArcVariants_MatchDuplicatedScripts()
        {
            Assert.Equal(
                new[] { "tr02.arc", "tr10.arc", "tr1b.arc" },
                EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "tr02").Select(Path.GetFileName).ToArray());

            Assert.Equal(
                new[] { "tr07.arc", "tr1f.arc" },
                EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "tr07").Select(Path.GetFileName).ToArray());

            Assert.Equal(
                new[] { "tr08.arc", "tr15.arc", "tr22.arc" },
                EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "tr08").Select(Path.GetFileName).ToArray());

            Assert.Equal(
                new[] { "sh00.arc", "sh0a.arc", "sh29.arc" },
                EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "sh00").Select(Path.GetFileName).ToArray());

            Assert.Equal(
                new[] { "bt02.arc", "bt06.arc", "bt07.arc", "bt08.arc" },
                EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "bt02").Select(Path.GetFileName).ToArray());
        }

        /// <summary>
        /// End-to-end game-data tests for patching train doors across every scene .arc sharing each script:
        /// 1) tr02 -> tr05:0 rewired to tr04:0 (tr02.arc, tr10.arc, tr1b.arc)
        /// 2) tr07 -> tr06:1 rewired to tr05:0 (tr07.arc, tr1f.arc)
        /// 3) tr0f -> tr11:0 multi-opcode door_camera converted to door (tr0f.arc, tr21.arc)
        /// </summary>
        [Re0Fact]
        public void EndToEnd_PatchTrainDoorsInSceneArcs()
        {
            // Case 1: tr02 -> tr05:0 rewired to tr04:0 across tr02.arc, tr10.arc, tr1b.arc
            var tr02ArcPaths = EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "tr02");
            Assert.Equal(3, tr02ArcPaths.Count);
            foreach (var arcPath in tr02ArcPaths)
            {
                var originalArc = new ArcFile(arcPath);
                var originalScript = EventScriptSceneArc.ReadScript(originalArc, "tr02");
                var patchedArc = EventScriptSceneArc.PatchDoorsInSceneArc(originalArc, "tr02", builder =>
                {
                    var count = builder.PatchDoorsByTarget(new EventScriptDoorTarget(5, 0), new EventScriptDoorTarget(4, 0));
                    Assert.Equal(1, count);
                });

                var reloadedArc = RoundTripArcThroughDisk(patchedArc, Path.GetFileName(arcPath));
                AssertOtherArcEntriesUnchanged(originalArc, reloadedArc, EventScriptSceneArc.GetArchiveEntryPath("tr02"), EventScriptSceneArc.EventScriptTypeHash);

                var patchedScript = EventScriptSceneArc.ReadScript(reloadedArc, "tr02");
                Assert.Equal(originalScript.Data.Length, patchedScript.Data.Length);
                var changed = DiffOffsets(originalScript.Data.Span, patchedScript.Data.Span);
                Assert.Equal(new[] { 0x03CF + 3 }, changed); // tr02 0x03CF: room 5 -> 4 (entry stays 0)

                var doors = patchedScript.GetDoors();
                Assert.Equal(5, doors.Count);
                Assert.Equal(new EventScriptDoorTarget(4, 0), doors[4].Target);
                Assert.Equal((ushort)12, doors[4].DoorModelId);
                Assert.Equal((ushort)0, doors[4].DoorDirection);
            }

            // Case 2: tr07 -> tr06:1 rewired to tr05:0 across tr07.arc and tr1f.arc
            var tr07ArcPaths = EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "tr07");
            Assert.Equal(2, tr07ArcPaths.Count);
            foreach (var arcPath in tr07ArcPaths)
            {
                var originalArc = new ArcFile(arcPath);
                var originalScript = EventScriptSceneArc.ReadScript(originalArc, "tr07");
                var patchedArc = EventScriptSceneArc.PatchDoorsInSceneArc(originalArc, "tr07", builder =>
                {
                    var count = builder.PatchDoorsByTarget(new EventScriptDoorTarget(6, 1), new EventScriptDoorTarget(5, 0));
                    Assert.Equal(1, count);
                });

                var reloadedArc = RoundTripArcThroughDisk(patchedArc, Path.GetFileName(arcPath));
                AssertOtherArcEntriesUnchanged(originalArc, reloadedArc, EventScriptSceneArc.GetArchiveEntryPath("tr07"), EventScriptSceneArc.EventScriptTypeHash);

                var patchedScript = EventScriptSceneArc.ReadScript(reloadedArc, "tr07");
                Assert.Equal(originalScript.Data.Length, patchedScript.Data.Length);
                var changed = DiffOffsets(originalScript.Data.Span, patchedScript.Data.Span);
                Assert.Equal(new[] { 0x0120 + 3, 0x0120 + 4 }, changed); // tr07 0x0120: room 6->5, entry 1->0

                var doors = patchedScript.GetDoors();
                Assert.Equal(2, doors.Count);
                Assert.Equal(new EventScriptDoorTarget(5, 0), doors[0].Target);
                Assert.Equal((ushort)117, doors[0].DoorModelId);
                Assert.Equal((ushort)1, doors[0].DoorDirection);
                Assert.Equal(new EventScriptDoorTarget(8, 0), doors[1].Target);
            }

            // Case 3: Multi-opcode door_camera -> door conversion on tr0f.arc and tr21.arc
            var tr0fArcPaths = EventScriptSceneArc.FindSceneArcsContainingScript(SceneArcDirectory, "tr0f");
            Assert.Equal(2, tr0fArcPaths.Count);
            foreach (var arcPath in tr0fArcPaths)
            {
                var originalArc = new ArcFile(arcPath);
                var originalScript = EventScriptSceneArc.ReadScript(originalArc, "tr0f");
                var patchedArc = EventScriptSceneArc.PatchDoorsInSceneArc(originalArc, "tr0f", builder =>
                {
                    var count = builder.PatchDoorsByTarget(
                        new EventScriptDoorTarget(17, 0),
                        new EventScriptDoorTarget(5, 0),
                        clearCameraCut: true);
                    Assert.Equal(2, count);
                });

                var reloadedArc = RoundTripArcThroughDisk(patchedArc, Path.GetFileName(arcPath));
                AssertOtherArcEntriesUnchanged(originalArc, reloadedArc, EventScriptSceneArc.GetArchiveEntryPath("tr0f"), EventScriptSceneArc.EventScriptTypeHash);

                var patchedScript = EventScriptSceneArc.ReadScript(reloadedArc, "tr0f");
                Assert.Equal(originalScript.Data.Length - 4, patchedScript.Data.Length);
                Assert.False(string.IsNullOrWhiteSpace(patchedScript.Disassemble()));
                foreach (var insn in patchedScript.Instructions)
                {
                    if (insn.HasBranchTarget && insn.BranchTargetOffset!.Value != 0)
                        Assert.NotEqual(-1, patchedScript.IndexOfInstructionAtOffset((int)insn.BranchTargetOffset.Value));
                }

                var doors = patchedScript.GetDoors();
                Assert.Equal(1, doors.Count(d => d.Opcode == EventScriptOpcode.door_camera));
                var rewired = doors.Where(d => d.Target == new EventScriptDoorTarget(5, 0)).ToArray();
                Assert.Equal(2, rewired.Length);
                foreach (var d in rewired)
                {
                    Assert.Equal(EventScriptOpcode.door, d.Opcode);
                    Assert.Null(d.CameraCut);
                    Assert.Equal((ushort)88, d.DoorModelId);
                    Assert.Equal((ushort)0, d.DoorDirection);
                }
            }
        }

        /// <summary>
        /// Verifies multi-door original-offset patching across a door &lt;-&gt; door_camera size change
        /// and per-target camera-cut control on tr0f.bes2 (whose 0x011C door uses cut=4 while 0x0193/0x01FF use cut=0).
        /// </summary>
        [Re0Fact]
        public void EndToEnd_Tr0f_OriginalOffsetBatchAndPerTargetCameraCut()
        {
            var tr0f = new EventScriptFile(Path.Combine(EventDirectory, "tr0f.bes2"));

            // A. Batch rewrite by original unpatched file offsets despite +/-2 byte opcode conversions
            var offsetPatched = tr0f.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [0x0109] = new EventScriptDoorPatch(12, 0, cameraCut: 1, expectedTarget: new EventScriptDoorTarget(8, 3)),
                [0x011C] = new EventScriptDoorPatch(5, 0, clearCameraCut: true, expectedTarget: new EventScriptDoorTarget(17, 1)),
                [0x0193] = new EventScriptDoorPatch(4, 0, cameraCut: 2, expectedTarget: new EventScriptDoorTarget(17, 0)),
                [0x01FF] = new EventScriptDoorPatch(4, 0, clearCameraCut: true, expectedTarget: new EventScriptDoorTarget(17, 0)),
            });

            Assert.Equal(tr0f.Data.Length - 2, offsetPatched.Data.Length);
            Assert.False(string.IsNullOrWhiteSpace(offsetPatched.Disassemble()));
            foreach (var insn in offsetPatched.Instructions)
            {
                if (insn.HasBranchTarget && insn.BranchTargetOffset!.Value != 0)
                    Assert.NotEqual(-1, offsetPatched.IndexOfInstructionAtOffset((int)insn.BranchTargetOffset.Value));
            }

            var offsetDoors = offsetPatched.GetDoors();
            Assert.Equal(4, offsetDoors.Count);
            Assert.Equal(EventScriptOpcode.door_camera, offsetDoors[0].Opcode);
            Assert.Equal(new EventScriptDoorTarget(12, 0), offsetDoors[0].Target);
            Assert.Equal((ushort)1, offsetDoors[0].CameraCut);

            Assert.Equal(EventScriptOpcode.door, offsetDoors[1].Opcode);
            Assert.Equal(new EventScriptDoorTarget(5, 0), offsetDoors[1].Target);
            Assert.Null(offsetDoors[1].CameraCut);

            Assert.Equal(EventScriptOpcode.door_camera, offsetDoors[2].Opcode);
            Assert.Equal(new EventScriptDoorTarget(4, 0), offsetDoors[2].Target);
            Assert.Equal((ushort)2, offsetDoors[2].CameraCut);

            Assert.Equal(EventScriptOpcode.door, offsetDoors[3].Opcode);
            Assert.Equal(new EventScriptDoorTarget(4, 0), offsetDoors[3].Target);
            Assert.Null(offsetDoors[3].CameraCut);

            // B. Per-target PatchDoors: clear cut=4 on tr11:1 (0x011C) while setting cut=1 on tr11:0 (0x0193 & 0x01FF)
            var targetPatched = tr0f.PatchDoors(new Dictionary<EventScriptDoorTarget, EventScriptDoorPatch>
            {
                [new EventScriptDoorTarget(17, 1)] = new EventScriptDoorPatch(5, 0, clearCameraCut: true),
                [new EventScriptDoorTarget(17, 0)] = new EventScriptDoorPatch(4, 0, cameraCut: 1),
            });

            Assert.Equal(tr0f.Data.Length - 2, targetPatched.Data.Length);
            foreach (var insn in targetPatched.Instructions)
            {
                if (insn.HasBranchTarget && insn.BranchTargetOffset!.Value != 0)
                    Assert.NotEqual(-1, targetPatched.IndexOfInstructionAtOffset((int)insn.BranchTargetOffset.Value));
            }

            var targetDoors = targetPatched.GetDoors();
            Assert.Equal(4, targetDoors.Count);
            Assert.Equal(EventScriptOpcode.door, targetDoors[0].Opcode);
            Assert.Equal(new EventScriptDoorTarget(8, 3), targetDoors[0].Target);

            Assert.Equal(EventScriptOpcode.door, targetDoors[1].Opcode);
            Assert.Equal(new EventScriptDoorTarget(5, 0), targetDoors[1].Target);
            Assert.Null(targetDoors[1].CameraCut);

            Assert.Equal(EventScriptOpcode.door_camera, targetDoors[2].Opcode);
            Assert.Equal(new EventScriptDoorTarget(4, 0), targetDoors[2].Target);
            Assert.Equal((ushort)1, targetDoors[2].CameraCut);

            Assert.Equal(EventScriptOpcode.door_camera, targetDoors[3].Opcode);
            Assert.Equal(new EventScriptDoorTarget(4, 0), targetDoors[3].Target);
            Assert.Equal((ushort)1, targetDoors[3].CameraCut);

            // C. Wrong ExpectedTarget on tr0f throws with offset + both targets and leaves the builder unchanged
            var tr0fBuilder = tr0f.ToBuilder();
            var mismatchEx = Assert.Throws<InvalidOperationException>(() => tr0fBuilder.PatchDoorsAtOffsets(new Dictionary<int, EventScriptDoorPatch>
            {
                [0x0109] = new EventScriptDoorPatch(12, 0, expectedTarget: new EventScriptDoorTarget(8, 3)),
                [0x011C] = new EventScriptDoorPatch(5, 0, clearCameraCut: true, expectedTarget: new EventScriptDoorTarget(17, 0)),
            }));
            Assert.Contains("0x11C", mismatchEx.Message);
            Assert.Contains(new EventScriptDoorTarget(17, 1).ToString(), mismatchEx.Message);
            Assert.Contains(new EventScriptDoorTarget(17, 0).ToString(), mismatchEx.Message);
            Assert.Equal(tr0f.Data.ToArray(), tr0fBuilder.ToEventScriptFile().Data.ToArray());
        }

        /// <summary>
        /// Verifies single-call patching across all sharing scene archives for tr02 ({tr02,tr10,tr1b}.arc)
        /// and tr0f ({tr0f,tr21}.arc), plus mismatch detection when one variant diverges.
        /// </summary>
        [Re0Fact]
        public void EndToEnd_PatchScriptInAllSceneArcs_VariantsAndDivergence()
        {
            var tempRoot = Path.Combine(Path.GetTempPath(), $"re0-scene-batch-{Guid.NewGuid():N}");
            var outDir = Path.Combine(tempRoot, "out");
            var divergedInDir = Path.Combine(tempRoot, "diverged-in");

            try
            {
                // A. Write patched tr02 across tr02.arc, tr10.arc, tr1b.arc in one call
                var calls = 0;
                var written = EventScriptSceneArc.PatchScriptInAllSceneArcs(SceneArcDirectory, "tr02", outDir, builder =>
                {
                    calls++;
                    Assert.Equal(1, builder.PatchDoorsByTarget(new EventScriptDoorTarget(5, 0), new EventScriptDoorTarget(4, 0)));
                });

                Assert.Equal(1, calls);
                Assert.Equal(new[] { "tr02.arc", "tr10.arc", "tr1b.arc" }, written.Select(Path.GetFileName).ToArray());

                var tr02EntryPath = EventScriptSceneArc.GetArchiveEntryPath("tr02");
                foreach (var outPath in written)
                {
                    var fileName = Path.GetFileName(outPath);
                    var originalArc = new ArcFile(Path.Combine(SceneArcDirectory, fileName));
                    var reloadedArc = new ArcFile(outPath);
                    AssertOtherArcEntriesUnchanged(originalArc, reloadedArc, tr02EntryPath, EventScriptSceneArc.EventScriptTypeHash);

                    var origScript = EventScriptSceneArc.ReadScript(originalArc, "tr02");
                    var patchedScript = EventScriptSceneArc.ReadScript(reloadedArc, "tr02");
                    Assert.Equal(new[] { 0x03CF + 3 }, DiffOffsets(origScript.Data.Span, patchedScript.Data.Span));
                }

                // B. In-memory patch on tr0f across tr0f.arc and tr21.arc with per-target camera cut handling
                calls = 0;
                var tr0fResults = EventScriptSceneArc.PatchScriptInAllSceneArcs(SceneArcDirectory, "tr0f", builder =>
                {
                    calls++;
                    var patchedCount = builder.PatchDoors(new Dictionary<EventScriptDoorTarget, EventScriptDoorPatch>
                    {
                        [new EventScriptDoorTarget(17, 1)] = new EventScriptDoorPatch(5, 0, clearCameraCut: true),
                        [new EventScriptDoorTarget(17, 0)] = new EventScriptDoorPatch(4, 0, cameraCut: 0),
                    });
                    Assert.Equal(3, patchedCount);
                });

                Assert.Equal(1, calls);
                Assert.Equal(new[] { "tr0f.arc", "tr21.arc" }, tr0fResults.Select(r => r.FileName).ToArray());

                var tr0fEntryPath = EventScriptSceneArc.GetArchiveEntryPath("tr0f");
                byte[] expectedTr0fBytes = null;
                foreach (var item in tr0fResults)
                {
                    var originalArc = new ArcFile(item.SourcePath);
                    var reloadedArc = RoundTripArcThroughDisk(item.Archive, item.FileName);
                    AssertOtherArcEntriesUnchanged(originalArc, reloadedArc, tr0fEntryPath, EventScriptSceneArc.EventScriptTypeHash);

                    var patchedScript = EventScriptSceneArc.ReadScript(reloadedArc, "tr0f");
                    if (expectedTr0fBytes == null)
                        expectedTr0fBytes = patchedScript.Data.ToArray();
                    else
                        Assert.Equal(expectedTr0fBytes, patchedScript.Data.ToArray());
                }

                // C. Copying vanilla tr02.arc + patched tr10.arc into one dir fails loudly before running patchAction
                Directory.CreateDirectory(divergedInDir);
                File.Copy(Path.Combine(SceneArcDirectory, "tr02.arc"), Path.Combine(divergedInDir, "tr02.arc"));
                File.Copy(Path.Combine(outDir, "tr10.arc"), Path.Combine(divergedInDir, "tr10.arc"));

                calls = 0;
                var ex = Assert.Throws<InvalidDataException>(() =>
                    EventScriptSceneArc.PatchScriptInAllSceneArcs(divergedInDir, "tr02", _ => calls++));
                Assert.Equal(0, calls);
                Assert.Contains("tr02.arc", ex.Message);
                Assert.Contains("tr10.arc", ex.Message);

                // D. Same-directory output on copies of tr0f.arc and tr21.arc is rejected without modifying files
                var sameDirIn = Path.Combine(tempRoot, "same-dir-in");
                Directory.CreateDirectory(sameDirIn);
                var tr0fCopyPath = Path.Combine(sameDirIn, "tr0f.arc");
                var tr21CopyPath = Path.Combine(sameDirIn, "tr21.arc");
                File.Copy(Path.Combine(SceneArcDirectory, "tr0f.arc"), tr0fCopyPath);
                File.Copy(Path.Combine(SceneArcDirectory, "tr21.arc"), tr21CopyPath);
                var tr0fBefore = File.ReadAllBytes(tr0fCopyPath);
                var tr21Before = File.ReadAllBytes(tr21CopyPath);

                calls = 0;
                var sameEx = Assert.Throws<ArgumentException>(() =>
                    EventScriptSceneArc.PatchScriptInAllSceneArcs(sameDirIn, "tr0f", sameDirIn + "/", _ => calls++));
                Assert.Equal("outputDirectory", sameEx.ParamName);
                Assert.Equal(0, calls);
                Assert.Equal(tr0fBefore, File.ReadAllBytes(tr0fCopyPath));
                Assert.Equal(tr21Before, File.ReadAllBytes(tr21CopyPath));
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, true);
            }
        }

        private static ArcFile RoundTripArcThroughDisk(ArcFile arc, string label)
        {
            var tempPath = Path.Combine(Path.GetTempPath(), $"{label}-{Guid.NewGuid():N}.arc");
            try
            {
                File.WriteAllBytes(tempPath, arc.Data.ToArray());
                return new ArcFile(tempPath);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        private static void AssertOtherArcEntriesUnchanged(ArcFile originalArc, ArcFile patchedArc, string replacedEntryPath, uint replacedTypeHash)
        {
            Assert.Equal(originalArc.Count, patchedArc.Count);
            var replacedIndex = originalArc.IndexOf(replacedEntryPath, replacedTypeHash);
            Assert.NotEqual(-1, replacedIndex);

            for (var i = 0; i < originalArc.Count; i++)
            {
                Assert.Equal(originalArc[i].FullPath, patchedArc[i].FullPath);
                Assert.Equal(originalArc[i].TypeHash, patchedArc[i].TypeHash);
                if (i != replacedIndex)
                    Assert.True(originalArc.GetCompressedData(i).Span.SequenceEqual(patchedArc.GetCompressedData(i).Span));
            }
        }

        private static int[] DiffOffsets(ReadOnlySpan<byte> before, ReadOnlySpan<byte> after)
        {
            Assert.Equal(before.Length, after.Length);
            var changed = new List<int>();
            for (var i = 0; i < before.Length; i++)
            {
                if (before[i] != after[i])
                    changed.Add(i);
            }
            return changed.ToArray();
        }
    }
}
