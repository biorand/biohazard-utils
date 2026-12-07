using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventCollision;
using IntelOrca.Biohazard.Mt.EventScript;
using IntelOrca.Biohazard.Mt.Scene;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestRoomTriggerJoinGameData
    {
        private static readonly (string Prefix, int Base)[] Stages =
        {
            ("tr", 0),
            ("sh", 36),
            ("dm", 86),
            ("ch", 99),
            ("bt", 132),
            ("pl", 141),
        };

        private readonly ITestOutputHelper _output;

        public TestRoomTriggerJoinGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string EventDirectory =>
            Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "event");

        private static string SceneArcDirectory =>
            Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "scene");

        private static string GetRoomCode(ushort roomId)
        {
            for (var i = Stages.Length - 1; i >= 0; i--)
            {
                if (roomId >= Stages[i].Base)
                    return $"{Stages[i].Prefix}{roomId - Stages[i].Base:x2}";
            }
            throw new ArgumentOutOfRangeException(nameof(roomId));
        }

        private static Dictionary<ushort, SceneFile> LoadGameplayScenesByRoomId()
        {
            var result = new Dictionary<ushort, SceneFile>();
            var bscnHash = RoomTriggerJoin.SceneResourceTypeHash;

            foreach (var arcPath in Directory.GetFiles(SceneArcDirectory, "*.arc", SearchOption.TopDirectoryOnly).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var room = Path.GetFileNameWithoutExtension(arcPath).ToLowerInvariant();
                if (!TryGetRoomId(room, out var roomId))
                    continue;

                var arc = new ArcFile(arcPath);
                var idx = arc.IndexOf($"scene\\{room}", bscnHash);
                if (idx != -1)
                    result[roomId] = new SceneFile(arc.GetFileData(idx));
            }

            return result;
        }

        private static bool TryGetRoomId(string roomCode, out ushort roomId)
        {
            roomId = 0;
            if (roomCode.Length != 4)
                return false;

            var prefix = roomCode.Substring(0, 2);
            foreach (var stage in Stages)
            {
                if (string.Equals(stage.Prefix, prefix, StringComparison.Ordinal))
                {
                    if (!int.TryParse(roomCode.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var local))
                        return false;
                    roomId = (ushort)(stage.Base + local);
                    return true;
                }
            }
            return false;
        }

        [Re0Fact]
        public void Join_AllMainGameRooms_CrossChecksDoorsEntriesKeysSavesPickups()
        {
            var scenesById = LoadGameplayScenesByRoomId();
            Assert.Equal(159, scenesById.Count);

            SceneFile ResolveTargetScene(ushort roomId) =>
                scenesById.TryGetValue(roomId, out var scene) ? scene : null;

            var mainStems = Directory.GetFiles(EventDirectory, "*.bes2", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(s => s != null && !(s.Length == 5 && (s[4] == 'b' || s[4] == 'B')))
                .Select(s => s!.ToLowerInvariant())
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(109, mainStems.Length);

            var joinedByRoom = new Dictionary<string, RoomTriggerJoinResult>(StringComparer.Ordinal);
            var distinctDoorOffsets = new HashSet<(string Room, int Offset)>();
            var logicalDoors = new HashSet<(string Room, EventScriptDoorTarget Target)>();
            var doorTriggersByLayer = new Dictionary<string, int>(StringComparer.Ordinal);
            var saveRooms = new List<string>();
            var keyCheckDoors = new List<(string Room, int TriggerIndex, ushort[] Keys)>();
            var outOfRangeZoneTriggers = new List<(string Room, int TriggerIndex, uint Cond, int? ZoneIndex)>();
            var wildcardTriggers = new List<(string Room, int TriggerIndex, uint Cond, ushort? ItemId)>();
            var multiDestTriggers = new List<(string Room, int TriggerIndex)>();
            var multiTriggerDoors = new List<(string Room, int Offset, int[] Triggers)>();
            var multiOpcodeDoors = new List<(string Room, EventScriptDoorTarget Target)>();

            foreach (var room in mainStems)
            {
                var arc = new ArcFile(Path.Combine(SceneArcDirectory, room + ".arc"));
                var joined = RoomTriggerJoin.FromSceneArc(arc, room, targetSceneResolver: ResolveTargetScene);
                joinedByRoom[room] = joined;

                Assert.Empty(joined.UnreachableDoors);
                Assert.Equal(
                    joined.Triggers.Count,
                    joined.EventZones.Sum(z => z.Triggers.Count) + joined.CameraZones.Sum(z => z.Triggers.Count) + joined.UnboundTriggers.Count);

                var offsetsByTarget = new Dictionary<EventScriptDoorTarget, HashSet<int>>();
                var triggersByDoorOffset = new Dictionary<int, List<int>>();

                foreach (var trig in joined.Triggers)
                {
                    var a = trig.Analysis;
                    if (!a.IsDisabled && trig.IsZoneOutOfRange)
                        outOfRangeZoneTriggers.Add((room, a.TriggerIndex, a.ConditionType, a.ZoneIndex));
                    if (a.IsWildcardZone)
                        wildcardTriggers.Add((room, a.TriggerIndex, a.ConditionType, a.TriggerItemId));

                    if (a.IsDoorTrigger)
                    {
                        var key = a.ZoneLayer.HasValue
                            ? EventCollisionLayers.GetSuffix(a.ZoneLayer.Value).ToString()
                            : $"cond{a.ConditionType}";
                        doorTriggersByLayer[key] = doorTriggersByLayer.TryGetValue(key, out var existing) ? existing + 1 : 1;

                        if (a.KeyChecks.Count > 0)
                            keyCheckDoors.Add((room, a.TriggerIndex, a.KeyChecks.ToArray()));
                    }

                    var distinctTargets = new HashSet<EventScriptDoorTarget>();
                    foreach (var door in trig.Doors)
                    {
                        Assert.True(door.IsTargetEntryResolved, $"{room} T{a.TriggerIndex:D2} -> {door.Door.Target} did not resolve target scene.");
                        Assert.False(door.IsTargetEntryOutOfRange, $"{room} T{a.TriggerIndex:D2} -> {door.Door.Target} entry is out of range.");
                        Assert.False(door.IsTargetEntryDemoOnly, $"{room} T{a.TriggerIndex:D2} -> {door.Door.Target} points to a demo-only entry.");

                        distinctDoorOffsets.Add((room, door.Door.Offset));
                        logicalDoors.Add((room, door.Door.Target));
                        distinctTargets.Add(door.Door.Target);

                        if (!offsetsByTarget.TryGetValue(door.Door.Target, out var offs))
                        {
                            offs = new HashSet<int>();
                            offsetsByTarget[door.Door.Target] = offs;
                        }
                        offs.Add(door.Door.Offset);

                        if (!triggersByDoorOffset.TryGetValue(door.Door.Offset, out var trigList))
                        {
                            trigList = new List<int>();
                            triggersByDoorOffset[door.Door.Offset] = trigList;
                        }
                        trigList.Add(a.TriggerIndex);
                    }

                    if (distinctTargets.Count > 1)
                        multiDestTriggers.Add((room, a.TriggerIndex));
                }

                foreach (var kvp in triggersByDoorOffset)
                {
                    if (kvp.Value.Count > 1)
                        multiTriggerDoors.Add((room, kvp.Key, kvp.Value.OrderBy(x => x).ToArray()));
                }
                foreach (var kvp in offsetsByTarget)
                {
                    if (kvp.Value.Count > 1)
                        multiOpcodeDoors.Add((room, kvp.Key));
                }

                if (joined.SavePoints.Count > 0)
                    saveRooms.Add(room);
            }

            Assert.Equal(249, distinctDoorOffsets.Count);
            Assert.Equal(245, logicalDoors.Count);
            Assert.Equal(241, doorTriggersByLayer["b"]);
            Assert.Equal(3, doorTriggersByLayer["c"]);
            Assert.Equal(1, doorTriggersByLayer["cond6"]);

            // 12 save point rooms
            Assert.Equal(
                new[] { "bt04", "ch05", "ch0d", "ch0f", "dm03", "dm05", "pl01", "pl07", "pl20", "sh00", "sh0b", "tr04" },
                saveRooms.OrderBy(x => x, StringComparer.Ordinal).ToArray());

            // 6 reachable key_check door triggers (tr0c unreachable 0x0144 key_check 64 and ch06 unreachable 0x0196 Sub_ReadyGet 66 excluded)
            Assert.Equal(
                new[] { "ch04", "sh01", "sh0c", "sh15", "tr02", "tr07" },
                keyCheckDoors.Select(x => x.Room).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            Assert.DoesNotContain(joinedByRoom["tr0c"].Triggers, t => t.Analysis.KeyChecks.Contains((ushort)64));
            Assert.DoesNotContain(joinedByRoom["ch06"].ScriptPickups, t => t.Analysis.ItemGives.Any(g => g.ItemId == 66));

            // 3 Hookshot cond=30 triggers bound to *c.evc2
            Assert.Equal(EventCollisionLayer.Camera, joinedByRoom["ch01"].Triggers[2].ZoneLayer);
            Assert.Equal(0, joinedByRoom["ch01"].Triggers[2].ZoneIndex);
            Assert.Equal(EventScriptTriggerKind.Hookshot, joinedByRoom["ch01"].Triggers[2].Analysis.Kind);
            Assert.Equal(EventCollisionLayer.Camera, joinedByRoom["ch03"].Triggers[3].ZoneLayer);
            Assert.Equal(2, joinedByRoom["ch03"].Triggers[3].ZoneIndex);
            Assert.Equal(EventCollisionLayer.Camera, joinedByRoom["ch0d"].Triggers[2].ZoneLayer);
            Assert.Equal(5, joinedByRoom["ch0d"].Triggers[2].ZoneIndex);

            // 10 active out-of-range cond=2 flavor triggers (+ disabled pl0b T07)
            Assert.True(joinedByRoom["pl0b"].Triggers[7].Analysis.IsDisabled);
            Assert.True(joinedByRoom["pl0b"].Triggers[7].IsZoneOutOfRange);
            Assert.Equal(
                new[]
                {
                    ("pl06", 4, 2u, (int?)2),
                    ("pl07", 9, 2u, (int?)7),
                    ("pl0c", 8, 2u, (int?)5),
                    ("pl0c", 9, 2u, (int?)6),
                    ("pl0d", 12, 2u, (int?)6),
                    ("pl0d", 13, 2u, (int?)7),
                    ("pl0f", 5, 2u, (int?)2),
                    ("sh07", 12, 2u, (int?)7),
                    ("sh07", 13, 2u, (int?)8),
                    ("sh17", 7, 2u, (int?)3),
                },
                outOfRangeZoneTriggers.OrderBy(x => x.Room, StringComparer.Ordinal).ThenBy(x => x.TriggerIndex).ToArray());

            // 2 wildcard cond=8 triggers (sh03 T06 / T07)
            Assert.Equal(
                new[]
                {
                    ("sh03", 6, 8u, (ushort?)99),
                    ("sh03", 7, 8u, (ushort?)100),
                },
                wildcardTriggers.ToArray());

            // Multi-destination triggers, multi-trigger shared door opcodes, multi-opcode logical doors
            Assert.Equal(
                new[] { ("ch0c", 1), ("ch20", 1), ("pl19", 2), ("sh07", 4) },
                multiDestTriggers.OrderBy(x => x.Room, StringComparer.Ordinal).ToArray());
            Assert.Equal(
                new[] { ("ch00", 0x0413), ("ch05", 0x028A), ("pl17", 0x021E) },
                multiTriggerDoors.Select(x => (x.Room, x.Offset)).OrderBy(x => x.Room, StringComparer.Ordinal).ToArray());
            Assert.Equal(
                new[]
                {
                    ("ch00", "ch20:0"),
                    ("ch04", "ch20:0"),
                    ("pl0b", "pl11:0"),
                    ("tr0f", "tr11:0"),
                },
                multiOpcodeDoors.Select(x => (x.Room, $"{GetRoomCode(x.Target.RoomId)}:{x.Target.Entry}")).OrderBy(x => x.Room, StringComparer.Ordinal).ToArray());

            // Canonical script pickups (9 key/progression pickups from map.json overrides) & dumbwaiter/cabinet exclusions
            Assert.Contains(joinedByRoom["tr02"].Triggers[6].Analysis.ItemGives, g => g.ItemId == 103);
            Assert.Contains(joinedByRoom["tr03"].Triggers[5].Analysis.ItemGives, g => g.ItemId == 59);
            Assert.Contains(joinedByRoom["tr0a"].Triggers[2].Analysis.ItemGives, g => g.ItemId == 104);
            Assert.Contains(joinedByRoom["sh03"].Triggers[5].Analysis.ItemGives, g => g.ItemId == 124);
            Assert.Contains(joinedByRoom["sh0f"].Triggers[6].Analysis.ItemGives, g => g.ItemId == 126);
            Assert.Contains(joinedByRoom["sh12"].Triggers[5].Analysis.ItemGives, g => g.ItemId == 89);
            Assert.Contains(joinedByRoom["dm0a"].Triggers[5].Analysis.ItemGives, g => g.ItemId == 119);
            Assert.Contains(joinedByRoom["ch0b"].Triggers[2].Analysis.ItemGives, g => g.ItemId == 117);
            Assert.Contains(joinedByRoom["ch0e"].Triggers[4].Analysis.ItemGives, g => g.ItemId == 92);

            Assert.Empty(joinedByRoom["tr08"].Triggers[8].Analysis.ItemGives);
            Assert.Empty(joinedByRoom["tr11"].Triggers[5].Analysis.ItemGives);
            Assert.Empty(joinedByRoom["ch08"].Triggers[3].Analysis.ItemGives);
            Assert.Empty(joinedByRoom["ch0d"].Triggers[3].Analysis.ItemGives);

            // Character requirements
            Assert.Equal(EventScriptCharacterRequirement.Rebecca, joinedByRoom["pl0b"].Triggers[4].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Rebecca, joinedByRoom["dm02"].Triggers[5].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Rebecca, joinedByRoom["ch08"].Triggers[6].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Billy, joinedByRoom["sh0e"].Triggers[10].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Billy, joinedByRoom["sh1d"].Triggers[8].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Both, joinedByRoom["dm0b"].Triggers[5].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Both, joinedByRoom["ch03"].Triggers[2].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Both, joinedByRoom["pl20"].Triggers[4].Analysis.CharacterRequirement);
            Assert.Equal(EventScriptCharacterRequirement.Conditional, joinedByRoom["sh12"].Triggers[4].Analysis.CharacterRequirement);
            Assert.True((joinedByRoom["sh12"].Triggers[4].Analysis.CharacterChecks & EventScriptCharacterChecks.InRoomCheck) != 0);
            Assert.Equal(EventScriptCharacterRequirement.Both, joinedByRoom["tr08"].Triggers[10].Analysis.CharacterRequirement);
            Assert.True((joinedByRoom["tr08"].Triggers[10].Analysis.CharacterChecks & EventScriptCharacterChecks.NotOnBoth) != 0);

            _output.WriteLine($"Joined 109 main rooms: {distinctDoorOffsets.Count} door opcodes, {logicalDoors.Count} logical doors, {saveRooms.Count} save points");
        }

        [Re0Fact]
        public void Join_BgChangeVariantsAndLeechHunter_MatchesExpectedAnomalies()
        {
            var scenesById = LoadGameplayScenesByRoomId();
            var mainStems = new HashSet<string>(
                Directory.GetFiles(EventDirectory, "*.bes2", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileNameWithoutExtension)
                    .Where(s => s != null && !(s.Length == 5 && (s[4] == 'b' || s[4] == 'B')))
                    .Select(s => s!.ToLowerInvariant()),
                StringComparer.Ordinal);

            var variantCount = 0;
            foreach (var arcPath in Directory.GetFiles(SceneArcDirectory, "*.arc", SearchOption.TopDirectoryOnly).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var room = Path.GetFileNameWithoutExtension(arcPath).ToLowerInvariant();
                if (!TryGetRoomId(room, out _) || mainStems.Contains(room))
                    continue;

                variantCount++;
                var arc = new ArcFile(arcPath);
                var joined = RoomTriggerJoin.FromSceneArc(arc, room);

                // tr16b.evc2 has only 8 zones (0..7), while canonical tr0b T10 checks zone 8
                if (room == "tr16")
                    Assert.Contains(joined.OutOfRangeZoneTriggers, t => t.Analysis.TriggerIndex == 10 && t.ZoneIndex == 8);
            }
            Assert.Equal(50, variantCount);

            // bt02 variant entry truncation check against pl19 T02 -> bt02:3
            var pl19Arc = new ArcFile(Path.Combine(SceneArcDirectory, "pl19.arc"));
            foreach (var variant in new[] { ("bt06", true), ("bt07", true), ("bt08", false) })
            {
                Assert.True(TryGetRoomId(variant.Item1, out var variantId));
                var variantScene = scenesById[variantId];
                var pl19Joined = RoomTriggerJoin.FromSceneArc(
                    pl19Arc,
                    "pl19",
                    targetSceneResolver: id => id == 134 ? variantScene : null); // 134 = bt02

                var bt02Door = pl19Joined.Doors.Single(d => d.Door.TargetRoomId == 134);
                Assert.Equal(3, bt02Door.Door.TargetEntry);
                Assert.True(bt02Door.IsTargetEntryResolved);
                Assert.Equal(variant.Item2, bt02Door.IsTargetEntryOutOfRange);
            }

            // Leech Hunter (*b.bes2) sweep
            var lhStems = Directory.GetFiles(EventDirectory, "*.bes2", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileNameWithoutExtension)
                .Where(s => s != null && s.Length == 5 && (s[4] == 'b' || s[4] == 'B'))
                .Select(s => s!.ToLowerInvariant())
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(43, lhStems.Length);

            var lhDoorCount = 0;
            var lhUnreachable = new List<(string Stem, int Offset)>();
            foreach (var lhStem in lhStems)
            {
                var baseRoom = lhStem.Substring(0, 4);
                var arc = new ArcFile(Path.Combine(SceneArcDirectory, baseRoom + ".arc"));
                var joined = RoomTriggerJoin.FromSceneArc(arc, baseRoom, scriptStem: lhStem);
                lhDoorCount += joined.Script.GetDoorInstructions().Count;
                foreach (var u in joined.UnreachableDoors)
                    lhUnreachable.Add((lhStem, u.Offset));
            }

            Assert.Equal(93, lhDoorCount);
            Assert.Equal(
                new[]
                {
                    ("sh07b", 0x018E),
                    ("sh11b", 0x0160),
                    ("sh1db", 0x01DC),
                    ("sh1eb", 0x0134),
                },
                lhUnreachable.OrderBy(x => x.Stem, StringComparer.Ordinal).ToArray());
        }
    }
}
