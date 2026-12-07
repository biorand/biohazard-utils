using System;
using System.IO;
using IntelOrca.Biohazard.Mt.Arc;

namespace IntelOrca.Biohazard.Mt.EventCollision
{
    /// <summary>
    /// The up-to-four <c>.evc2</c> collision layers (<c>b</c>, <c>c</c>, <c>d</c>, <c>f</c>) loaded for a single room.
    /// </summary>
    public sealed class RoomEventCollisionSet
    {
        public EventCollisionFile? EventZones { get; }
        public EventCollisionFile? CameraZones { get; }
        public EventCollisionFile? FootstepZones { get; }
        public EventCollisionFile? NoDropZones { get; }

        public RoomEventCollisionSet(
            EventCollisionFile? eventZones,
            EventCollisionFile? cameraZones = null,
            EventCollisionFile? footstepZones = null,
            EventCollisionFile? noDropZones = null)
        {
            EventZones = eventZones;
            CameraZones = cameraZones;
            FootstepZones = footstepZones;
            NoDropZones = noDropZones;
        }

        public EventCollisionFile? GetLayer(EventCollisionLayer layer)
        {
            switch (layer)
            {
                case EventCollisionLayer.Event: return EventZones;
                case EventCollisionLayer.Camera: return CameraZones;
                case EventCollisionLayer.Footstep: return FootstepZones;
                case EventCollisionLayer.NoDrop: return NoDropZones;
                default:
                    throw new ArgumentOutOfRangeException(nameof(layer), layer, "Unknown event collision layer.");
            }
        }

        public static RoomEventCollisionSet FromSceneArc(ArcFile sceneArc, string roomCode)
        {
            if (sceneArc == null)
                throw new ArgumentNullException(nameof(sceneArc));

            EventCollisionFile.TryFromSceneArc(sceneArc, roomCode, EventCollisionLayer.Event, out var eventZones);
            EventCollisionFile.TryFromSceneArc(sceneArc, roomCode, EventCollisionLayer.Camera, out var cameraZones);
            EventCollisionFile.TryFromSceneArc(sceneArc, roomCode, EventCollisionLayer.Footstep, out var footstepZones);
            EventCollisionFile.TryFromSceneArc(sceneArc, roomCode, EventCollisionLayer.NoDrop, out var noDropZones);
            return new RoomEventCollisionSet(eventZones, cameraZones, footstepZones, noDropZones);
        }

        public static RoomEventCollisionSet FromDirectory(string eventCollisionDirectory, string roomCode)
        {
            if (eventCollisionDirectory == null)
                throw new ArgumentNullException(nameof(eventCollisionDirectory));
            if (!Directory.Exists(eventCollisionDirectory))
                throw new DirectoryNotFoundException($"Event collision directory not found: '{eventCollisionDirectory}'.");

            var stem = EventCollisionFile.NormalizeRoomStem(roomCode);
            return new RoomEventCollisionSet(
                TryReadLayerFile(eventCollisionDirectory, stem, EventCollisionLayer.Event),
                TryReadLayerFile(eventCollisionDirectory, stem, EventCollisionLayer.Camera),
                TryReadLayerFile(eventCollisionDirectory, stem, EventCollisionLayer.Footstep),
                TryReadLayerFile(eventCollisionDirectory, stem, EventCollisionLayer.NoDrop));
        }

        private static EventCollisionFile? TryReadLayerFile(string directory, string stem, EventCollisionLayer layer)
        {
            var suffix = EventCollisionLayers.GetSuffix(layer);
            var exactFileName = $"{stem}{suffix}.evc2";
            var exactPath = Path.Combine(directory, exactFileName);
            if (File.Exists(exactPath))
                return new EventCollisionFile(exactPath);

            var lowerPath = Path.Combine(directory, exactFileName.ToLowerInvariant());
            if (!string.Equals(exactPath, lowerPath, StringComparison.Ordinal) && File.Exists(lowerPath))
                return new EventCollisionFile(lowerPath);

            var files = Directory.GetFiles(directory, "*.evc2", SearchOption.TopDirectoryOnly);
            for (var i = 0; i < files.Length; i++)
            {
                if (string.Equals(Path.GetFileName(files[i]), exactFileName, StringComparison.OrdinalIgnoreCase))
                    return new EventCollisionFile(files[i]);
            }

            return null;
        }

        public override string ToString()
        {
            return $"RoomEventCollisionSet(b={EventZones?.Zones.Count ?? 0}, c={CameraZones?.Zones.Count ?? 0}, d={FootstepZones?.Zones.Count ?? 0}, f={NoDropZones?.Zones.Count ?? 0})";
        }
    }
}
