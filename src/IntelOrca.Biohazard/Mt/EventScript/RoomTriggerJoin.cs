using System;
using System.Collections.Generic;
using System.IO;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventCollision;
using IntelOrca.Biohazard.Mt.Scene;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// A door opcode reached by a specific trigger, optionally joined against the target room's
    /// <see cref="SceneFile.Entries"/> (<c>mEntry</c>).
    /// </summary>
    public sealed class JoinedDoorTarget
    {
        public EventScriptDoorInfo Door { get; }
        public int TriggerIndex { get; }
        public SceneEntry? TargetEntry { get; }
        public bool IsTargetEntryResolved { get; }
        public bool IsTargetEntryOutOfRange { get; }
        public bool IsTargetEntryDemoOnly { get; }

        public JoinedDoorTarget(
            EventScriptDoorInfo door,
            int triggerIndex,
            SceneEntry? targetEntry,
            bool isTargetEntryResolved,
            bool isTargetEntryOutOfRange,
            bool isTargetEntryDemoOnly)
        {
            Door = door;
            TriggerIndex = triggerIndex;
            TargetEntry = targetEntry;
            IsTargetEntryResolved = isTargetEntryResolved;
            IsTargetEntryOutOfRange = isTargetEntryOutOfRange;
            IsTargetEntryDemoOnly = isTargetEntryDemoOnly;
        }

        public override string ToString()
        {
            if (TargetEntry != null)
                return $"T{TriggerIndex:D2} -> {Door.Target} ({TargetEntry})";
            if (IsTargetEntryOutOfRange)
                return $"T{TriggerIndex:D2} -> {Door.Target} (entry out of range)";
            return $"T{TriggerIndex:D2} -> {Door.Target}";
        }
    }

    /// <summary>
    /// One <see cref="EventScriptTriggerAnalysis"/> joined with its <see cref="EventCollisionZone"/>,
    /// room <see cref="SceneEntry"/> (for <see cref="EventScriptConditionType.RoomEntry"/>), and
    /// target-entry-joined <see cref="JoinedDoorTarget"/> records.
    /// </summary>
    public sealed class JoinedTrigger
    {
        public EventScriptTriggerAnalysis Analysis { get; }
        public EventCollisionZone? Zone { get; }
        public EventCollisionLayer? ZoneLayer { get; }
        public int? ZoneIndex { get; }
        public bool IsZoneOutOfRange { get; }
        public SceneEntry? RoomEntry { get; }
        public IReadOnlyList<JoinedDoorTarget> Doors { get; }

        public JoinedTrigger(
            EventScriptTriggerAnalysis analysis,
            EventCollisionZone? zone,
            EventCollisionLayer? zoneLayer,
            int? zoneIndex,
            bool isZoneOutOfRange,
            SceneEntry? roomEntry,
            IReadOnlyList<JoinedDoorTarget> doors)
        {
            Analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
            Zone = zone;
            ZoneLayer = zoneLayer;
            ZoneIndex = zoneIndex;
            IsZoneOutOfRange = isZoneOutOfRange;
            RoomEntry = roomEntry;
            Doors = doors ?? throw new ArgumentNullException(nameof(doors));
        }

        public override string ToString() => Analysis.ToString();
    }

    /// <summary>
    /// An <see cref="EventCollisionZone"/> paired with every <see cref="JoinedTrigger"/> referencing it.
    /// </summary>
    public sealed class JoinedEventZone
    {
        public EventCollisionLayer Layer { get; }
        public EventCollisionZone Zone { get; }
        public IReadOnlyList<JoinedTrigger> Triggers { get; }

        public JoinedEventZone(
            EventCollisionLayer layer,
            EventCollisionZone zone,
            IReadOnlyList<JoinedTrigger> triggers)
        {
            Layer = layer;
            Zone = zone ?? throw new ArgumentNullException(nameof(zone));
            Triggers = triggers ?? throw new ArgumentNullException(nameof(triggers));
        }

        public override string ToString()
        {
            var suffix = EventCollisionLayers.GetSuffix(Layer);
            return $"{suffix}[{Zone.Index}]: {Triggers.Count} triggers, {Zone.Triangles.Count} triangles";
        }
    }

    /// <summary>
    /// Joined room trigger, collision zone, door target, and <c>mEntry</c> view for one scene.
    /// </summary>
    public sealed class RoomTriggerJoinResult
    {
        public EventScriptFile Script { get; }
        public RoomEventCollisionSet Collision { get; }
        public SceneFile? Scene { get; }

        public IReadOnlyList<JoinedEventZone> EventZones { get; }
        public IReadOnlyList<JoinedEventZone> CameraZones { get; }
        public IReadOnlyList<EventCollisionZone> FootstepZones { get; }
        public IReadOnlyList<EventCollisionZone> NoDropZones { get; }

        public IReadOnlyList<JoinedTrigger> Triggers { get; }

        /// <summary>
        /// All triggers in <see cref="Triggers"/> with <see cref="JoinedTrigger.Zone"/> equal to <c>null</c>
        /// (non-zone triggers, wildcard <c>0xFFFFFFFF</c> triggers, and out-of-range zone triggers).
        /// </summary>
        public IReadOnlyList<JoinedTrigger> UnboundTriggers { get; }
        public IReadOnlyList<JoinedTrigger> OutOfRangeZoneTriggers { get; }

        /// <summary>
        /// One <see cref="JoinedDoorTarget"/> per reachable <c>(trigger, door instruction)</c> pair in trigger order.
        /// </summary>
        public IReadOnlyList<JoinedDoorTarget> Doors { get; }
        public IReadOnlyList<EventScriptDoorInfo> UnreachableDoors { get; }
        public IReadOnlyList<JoinedTrigger> SavePoints { get; }
        public IReadOnlyList<JoinedTrigger> ScriptPickups { get; }

        internal RoomTriggerJoinResult(
            EventScriptFile script,
            RoomEventCollisionSet collision,
            SceneFile? scene,
            JoinedEventZone[] eventZones,
            JoinedEventZone[] cameraZones,
            IReadOnlyList<EventCollisionZone> footstepZones,
            IReadOnlyList<EventCollisionZone> noDropZones,
            JoinedTrigger[] triggers,
            JoinedTrigger[] unboundTriggers,
            JoinedTrigger[] outOfRangeZoneTriggers,
            JoinedDoorTarget[] doors,
            EventScriptDoorInfo[] unreachableDoors,
            JoinedTrigger[] savePoints,
            JoinedTrigger[] scriptPickups)
        {
            Script = script;
            Collision = collision;
            Scene = scene;
            EventZones = eventZones;
            CameraZones = cameraZones;
            FootstepZones = footstepZones;
            NoDropZones = noDropZones;
            Triggers = triggers;
            UnboundTriggers = unboundTriggers;
            OutOfRangeZoneTriggers = outOfRangeZoneTriggers;
            Doors = doors;
            UnreachableDoors = unreachableDoors;
            SavePoints = savePoints;
            ScriptPickups = scriptPickups;
        }

        public override string ToString()
        {
            return $"RoomTriggerJoin: {EventZones.Count} event zones, {CameraZones.Count} camera zones, {Triggers.Count} triggers, {Doors.Count} door links";
        }
    }

    /// <summary>
    /// Joins an <see cref="EventScriptFile"/> (<c>.bes2</c>) with its <see cref="RoomEventCollisionSet"/>
    /// (<c>.evc2</c>) and room/target <see cref="SceneFile"/> (<c>.bscn</c>) entries.
    /// </summary>
    public static class RoomTriggerJoin
    {
        public static uint SceneResourceTypeHash { get; } = ArcResourceTypes.GetHash("bscn");

        public static RoomTriggerJoinResult Join(
            EventScriptFile script,
            RoomEventCollisionSet collision,
            SceneFile? roomScene = null,
            Func<ushort, SceneFile?>? targetSceneResolver = null)
        {
            if (script == null)
                throw new ArgumentNullException(nameof(script));
            if (collision == null)
                throw new ArgumentNullException(nameof(collision));

            var analyses = script.AnalyzeTriggers();
            var eventZoneCount = collision.EventZones?.Zones.Count ?? 0;
            var cameraZoneCount = collision.CameraZones?.Zones.Count ?? 0;

            var eventZoneTriggers = new List<JoinedTrigger>[eventZoneCount];
            for (var i = 0; i < eventZoneTriggers.Length; i++)
                eventZoneTriggers[i] = new List<JoinedTrigger>();

            var cameraZoneTriggers = new List<JoinedTrigger>[cameraZoneCount];
            for (var i = 0; i < cameraZoneTriggers.Length; i++)
                cameraZoneTriggers[i] = new List<JoinedTrigger>();

            var joinedTriggers = new JoinedTrigger[analyses.Count];
            var unboundTriggers = new List<JoinedTrigger>();
            var outOfRangeZoneTriggers = new List<JoinedTrigger>();
            var allDoorTargets = new List<JoinedDoorTarget>();
            var savePoints = new List<JoinedTrigger>();
            var scriptPickups = new List<JoinedTrigger>();

            for (var i = 0; i < analyses.Count; i++)
            {
                var analysis = analyses[i];

                EventCollisionZone? boundZone = null;
                var zoneLayer = analysis.ZoneLayer;
                var zoneIndex = analysis.ZoneIndex;
                var isZoneOutOfRange = false;

                if (zoneLayer.HasValue && !analysis.IsWildcardZone)
                {
                    var layerFile = collision.GetLayer(zoneLayer.Value);
                    if (layerFile != null &&
                        zoneIndex.HasValue &&
                        zoneIndex.Value >= 0 &&
                        zoneIndex.Value < layerFile.Zones.Count)
                    {
                        boundZone = layerFile.Zones[zoneIndex.Value];
                    }
                    else
                    {
                        isZoneOutOfRange = true;
                    }
                }

                SceneEntry? roomEntry = null;
                if (roomScene != null &&
                    analysis.EntryIndex.HasValue &&
                    analysis.EntryIndex.Value >= 0 &&
                    analysis.EntryIndex.Value < roomScene.Entries.Count)
                {
                    roomEntry = roomScene.Entries[analysis.EntryIndex.Value];
                }

                var triggerDoors = analysis.Doors.Count == 0
                    ? Array.Empty<JoinedDoorTarget>()
                    : new JoinedDoorTarget[analysis.Doors.Count];

                for (var d = 0; d < analysis.Doors.Count; d++)
                {
                    var doorInfo = analysis.Doors[d];
                    var targetScene = targetSceneResolver?.Invoke(doorInfo.TargetRoomId);
                    SceneEntry? targetEntry = null;
                    var isResolved = false;
                    var isOutOfRange = false;
                    var isDemoOnly = false;

                    if (targetScene != null)
                    {
                        isResolved = true;
                        if (doorInfo.TargetEntry < targetScene.Entries.Count)
                        {
                            targetEntry = targetScene.Entries[doorInfo.TargetEntry];
                            isDemoOnly = targetEntry.IsDemoOnly;
                        }
                        else
                        {
                            isOutOfRange = true;
                        }
                    }

                    var joinedDoor = new JoinedDoorTarget(
                        doorInfo,
                        analysis.TriggerIndex,
                        targetEntry,
                        isResolved,
                        isOutOfRange,
                        isDemoOnly);

                    triggerDoors[d] = joinedDoor;
                    allDoorTargets.Add(joinedDoor);
                }

                var joinedTrigger = new JoinedTrigger(
                    analysis,
                    boundZone,
                    zoneLayer,
                    zoneIndex,
                    isZoneOutOfRange,
                    roomEntry,
                    triggerDoors);

                joinedTriggers[i] = joinedTrigger;

                if (boundZone != null)
                {
                    if (zoneLayer == EventCollisionLayer.Event)
                        eventZoneTriggers[boundZone.Index].Add(joinedTrigger);
                    else if (zoneLayer == EventCollisionLayer.Camera)
                        cameraZoneTriggers[boundZone.Index].Add(joinedTrigger);
                    else
                        unboundTriggers.Add(joinedTrigger);
                }
                else
                {
                    unboundTriggers.Add(joinedTrigger);
                    if (isZoneOutOfRange)
                        outOfRangeZoneTriggers.Add(joinedTrigger);
                }

                if (analysis.IsSavePoint)
                    savePoints.Add(joinedTrigger);
                if (analysis.ItemGives.Count > 0)
                    scriptPickups.Add(joinedTrigger);
            }

            var eventZones = new JoinedEventZone[eventZoneCount];
            for (var i = 0; i < eventZoneCount; i++)
                eventZones[i] = new JoinedEventZone(EventCollisionLayer.Event, collision.EventZones!.Zones[i], eventZoneTriggers[i].ToArray());

            var cameraZones = new JoinedEventZone[cameraZoneCount];
            for (var i = 0; i < cameraZoneCount; i++)
                cameraZones[i] = new JoinedEventZone(EventCollisionLayer.Camera, collision.CameraZones!.Zones[i], cameraZoneTriggers[i].ToArray());

            var footstepZones = collision.FootstepZones?.Zones ?? Array.Empty<EventCollisionZone>();
            var noDropZones = collision.NoDropZones?.Zones ?? Array.Empty<EventCollisionZone>();

            var allScriptDoors = script.GetDoors();
            var unreachableDoorsList = new List<EventScriptDoorInfo>();
            for (var i = 0; i < allScriptDoors.Count; i++)
            {
                if (allScriptDoors[i].TriggerIndices.Count == 0)
                    unreachableDoorsList.Add(allScriptDoors[i]);
            }

            return new RoomTriggerJoinResult(
                script,
                collision,
                roomScene,
                eventZones,
                cameraZones,
                footstepZones,
                noDropZones,
                joinedTriggers,
                unboundTriggers.ToArray(),
                outOfRangeZoneTriggers.ToArray(),
                allDoorTargets.ToArray(),
                unreachableDoorsList.ToArray(),
                savePoints.ToArray(),
                scriptPickups.ToArray());
        }

        public static RoomTriggerJoinResult FromSceneArc(
            ArcFile sceneArc,
            string roomCode,
            string? scriptStem = null,
            Func<ushort, SceneFile?>? targetSceneResolver = null)
        {
            if (sceneArc == null)
                throw new ArgumentNullException(nameof(sceneArc));

            var normalizedRoom = EventCollisionFile.NormalizeRoomStem(roomCode);

            SceneFile? roomScene = null;
            var sceneIndex = sceneArc.IndexOf($"scene\\{normalizedRoom}", SceneResourceTypeHash);
            if (sceneIndex != -1)
                roomScene = new SceneFile(sceneArc.GetFileData(sceneIndex));

            var collision = RoomEventCollisionSet.FromSceneArc(sceneArc, normalizedRoom);
            var script = ResolveScript(sceneArc, normalizedRoom, scriptStem);

            return Join(script, collision, roomScene, targetSceneResolver);
        }

        private static EventScriptFile ResolveScript(ArcFile sceneArc, string normalizedRoom, string? scriptStem)
        {
            if (scriptStem != null)
                return EventScriptSceneArc.ReadScript(sceneArc, scriptStem);

            if (EventScriptSceneArc.TryReadScript(sceneArc, normalizedRoom, out var exact) && exact != null)
                return exact;

            var bes2Hash = EventScriptSceneArc.EventScriptTypeHash;
            var candidateIndex = -1;
            string? candidatePath = null;
            for (var i = 0; i < sceneArc.Count; i++)
            {
                var entry = sceneArc[i];
                if (entry.TypeHash != bes2Hash)
                    continue;

                var stem = Path.GetFileName(entry.Path.Replace('\\', '/'));
                if (IsLeechHunterStem(stem))
                    continue;

                if (candidateIndex != -1)
                {
                    throw new InvalidDataException(
                        $"Scene archive for '{normalizedRoom}' contains multiple main-game scripts ('{candidatePath}' and '{entry.FullPath}').");
                }

                candidateIndex = i;
                candidatePath = entry.FullPath;
            }

            if (candidateIndex == -1)
                throw new ArgumentException($"No event script found in scene archive for '{normalizedRoom}'.", nameof(normalizedRoom));

            return new EventScriptFile(sceneArc.GetFileData(candidateIndex));
        }

        private static bool IsLeechHunterStem(string stem)
        {
            return stem.Length == 5 && (stem[4] == 'b' || stem[4] == 'B');
        }
    }
}
