using System;
using System.Collections.Generic;
using System.IO;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.EventCollision
{
    /// <summary>
    /// Resident Evil 0 HD room event/camera/footstep/no-drop collision volumes (<c>rEventCollision</c>,
    /// <c>.evc2</c>), stored as MT Framework XFS v15.1 under <c>nativePC/scene/event/*.evc2</c> and
    /// inside <c>nativePC/arc/scene/*.arc</c>.
    /// </summary>
    public sealed class EventCollisionFile
    {
        public const uint RootTypeHash = 0x2B399B97;
        public const uint MtArrayTypeHash = 0x71134D41;
        public const uint MeshTypeHash = EventCollisionZone.TypeHash;

        public static uint ResourceTypeHash { get; } = ArcResourceTypes.GetHash("evc2");

        private readonly EventCollisionZone[] _zones;

        public XfsFile Xfs { get; }
        public ReadOnlyMemory<byte> Data => Xfs.Data;
        public int Quality { get; }
        public bool AutoDelete { get; }
        public IReadOnlyList<EventCollisionZone> Zones => _zones;

        public EventCollisionFile(string path)
            : this(new XfsFile(path))
        {
        }

        public EventCollisionFile(ReadOnlyMemory<byte> data)
            : this(new XfsFile(data))
        {
        }

        public EventCollisionFile(XfsFile xfs)
        {
            Xfs = xfs ?? throw new ArgumentNullException(nameof(xfs));
            var root = xfs.Root;
            if (root.TypeHash != RootTypeHash)
                throw new InvalidDataException($"Expected rEventCollision root (0x{RootTypeHash:X8}), got 0x{root.TypeHash:X8}.");

            Quality = GetScalar(root, "mQuality", XfsPropertyType.S32).GetInt32();

            var container = GetSingleObject(root, "mData", MtArrayTypeHash);
            AutoDelete = GetScalar(container, "mAutoDelete", XfsPropertyType.Bool).GetBool();

            var arrayProp = container.GetProperty("mpArray");
            if (arrayProp.Type != XfsPropertyType.ClassRef)
                throw new InvalidDataException($"Property 'mpArray' on 0x{container.TypeHash:X8} has type {arrayProp.Type}, expected {XfsPropertyType.ClassRef}.");

            var rawZones = arrayProp.Objects;
            var zones = rawZones.Count == 0 ? Array.Empty<EventCollisionZone>() : new EventCollisionZone[rawZones.Count];
            for (var i = 0; i < rawZones.Count; i++)
            {
                var el = rawZones[i] ?? throw new InvalidDataException($"'mpArray[{i}]' is null.");
                zones[i] = EventCollisionZone.FromXfs(i, el);
            }
            _zones = zones;
        }

        public static string GetArchiveEntryPath(string roomCode, EventCollisionLayer layer)
        {
            var stem = NormalizeRoomStem(roomCode);
            var suffix = EventCollisionLayers.GetSuffix(layer);
            return $"scene\\event\\{stem}{suffix}";
        }

        public static string GetArchiveFullPath(string roomCode, EventCollisionLayer layer)
        {
            return GetArchiveEntryPath(roomCode, layer) + ".evc2";
        }

        public static bool TryFromSceneArc(
            ArcFile sceneArc,
            string roomCode,
            EventCollisionLayer layer,
            out EventCollisionFile? file)
        {
            if (sceneArc == null)
                throw new ArgumentNullException(nameof(sceneArc));

            var index = sceneArc.IndexOf(GetArchiveEntryPath(roomCode, layer), ResourceTypeHash);
            if (index == -1)
            {
                file = null;
                return false;
            }

            file = new EventCollisionFile(sceneArc.GetFileData(index));
            return true;
        }

        public static EventCollisionFile FromSceneArc(ArcFile sceneArc, string roomCode, EventCollisionLayer layer)
        {
            if (!TryFromSceneArc(sceneArc, roomCode, layer, out var file) || file == null)
                throw new ArgumentException($"Event collision '{GetArchiveFullPath(roomCode, layer)}' not found in archive.", nameof(roomCode));
            return file;
        }

        private static XfsPropertyValue GetScalar(XfsObject obj, string name, XfsPropertyType expectedType)
        {
            var prop = obj.GetProperty(name);
            if (prop.Type != expectedType)
                throw new InvalidDataException($"Property '{name}' on 0x{obj.TypeHash:X8} has type {prop.Type}, expected {expectedType}.");
            if (prop.Count != 1)
                throw new InvalidDataException($"Scalar property '{name}' on 0x{obj.TypeHash:X8} has count {prop.Count}, expected 1.");
            return prop;
        }

        private static XfsObject GetSingleObject(XfsObject parent, string propertyName, uint expectedTypeHash)
        {
            var prop = parent.GetProperty(propertyName);
            if (!prop.Definition.IsObject || prop.Count != 1)
                throw new InvalidDataException($"Property '{propertyName}' must contain exactly 1 object.");
            var obj = prop.GetObject();
            if (obj.TypeHash != expectedTypeHash)
                throw new InvalidDataException($"Property '{propertyName}' expected 0x{expectedTypeHash:X8}, got 0x{obj.TypeHash:X8}.");
            return obj;
        }

        internal static string NormalizeRoomStem(string roomCode)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
                throw new ArgumentException("Room code cannot be null or whitespace.", nameof(roomCode));

            var normalized = roomCode.Trim().Replace('/', '\\');
            while (normalized.StartsWith("\\", StringComparison.Ordinal))
                normalized = normalized.Substring(1);

            if (normalized.StartsWith("scene\\event\\", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring("scene\\event\\".Length);

            if (normalized.EndsWith(".evc2", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(0, normalized.Length - ".evc2".Length);

            if (string.IsNullOrWhiteSpace(normalized))
                throw new ArgumentException($"Invalid room code '{roomCode}'.", nameof(roomCode));

            return normalized;
        }

        public override string ToString() => $"EventCollisionFile: {Zones.Count} zones (quality={Quality})";
    }
}
