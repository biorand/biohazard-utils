using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.EventCollision
{
    /// <summary>
    /// A single polygon zone mesh (<c>EventCollisionDataMesh</c>, <c>0x3842D2EF</c>) inside an
    /// <see cref="EventCollisionFile"/>. Zones are indexed 0-based by <see cref="Index"/>.
    /// </summary>
    public sealed class EventCollisionZone
    {
        public const uint TypeHash = 0x3842D2EF;

        private readonly EventCollisionTriangle[] _triangles;

        public int Index { get; }
        public IReadOnlyList<EventCollisionTriangle> Triangles => _triangles;
        public bool IsEmpty => _triangles.Length == 0;
        public EventCollisionBounds Bounds { get; }
        public Vector3 Center => Bounds.Center;

        public EventCollisionZone(int index, EventCollisionTriangle[] triangles)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (triangles == null)
                throw new ArgumentNullException(nameof(triangles));

            Index = index;
            _triangles = (EventCollisionTriangle[])triangles.Clone();
            Bounds = ComputeBounds(_triangles, out var error);
            if (error != null)
                throw new ArgumentException(error, nameof(triangles));
        }

        private EventCollisionZone(int index, EventCollisionTriangle[] triangles, EventCollisionBounds bounds)
        {
            Index = index;
            _triangles = triangles;
            Bounds = bounds;
        }

        internal static EventCollisionZone FromXfs(int index, XfsObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            if (obj.TypeHash != TypeHash)
                throw new InvalidDataException($"Zone {index} expected EventCollisionDataMesh (0x{TypeHash:X8}), got 0x{obj.TypeHash:X8}.");

            var dataProp = obj.GetProperty("data");
            if (dataProp.Type != XfsPropertyType.EventCollisionTriangle)
                throw new InvalidDataException($"Zone {index} property 'data' has type {dataProp.Type}, expected {XfsPropertyType.EventCollisionTriangle}.");
            if (dataProp.Definition.ElementSize != EventCollisionTriangle.WireSize)
                throw new InvalidDataException($"Zone {index} property 'data' has element size {dataProp.Definition.ElementSize}, expected {EventCollisionTriangle.WireSize}.");
            if ((long)dataProp.Count * EventCollisionTriangle.WireSize != dataProp.RawData.Length)
                throw new InvalidDataException($"Zone {index} property 'data' payload length {dataProp.RawData.Length} does not match count {dataProp.Count}.");

            var count = dataProp.Count;
            var triangles = count == 0 ? Array.Empty<EventCollisionTriangle>() : new EventCollisionTriangle[count];
            var span = dataProp.RawData.Span;
            for (var i = 0; i < count; i++)
                triangles[i] = EventCollisionTriangle.ReadFromWire(span.Slice(i * EventCollisionTriangle.WireSize, EventCollisionTriangle.WireSize), index, i);

            var bounds = ComputeBounds(triangles, out var error);
            if (error != null)
                throw new InvalidDataException($"Zone {index} bounds are invalid: {error}");

            return new EventCollisionZone(index, triangles, bounds);
        }

        private static EventCollisionBounds ComputeBounds(EventCollisionTriangle[] triangles, out string? error)
        {
            error = null;
            if (triangles.Length == 0)
                return EventCollisionBounds.Empty;

            var first = triangles[0].A;
            var min = first;
            var max = first;
            for (var i = 0; i < triangles.Length; i++)
            {
                ExpandBounds(ref min, ref max, triangles[i].A);
                ExpandBounds(ref min, ref max, triangles[i].B);
                ExpandBounds(ref min, ref max, triangles[i].C);
            }

            if (!EventCollisionTriangle.IsFinite(max - min))
            {
                error = "Zone bounds span exceeds finite single-precision range.";
                return EventCollisionBounds.Empty;
            }

            return new EventCollisionBounds(min, max);
        }

        private static void ExpandBounds(ref Vector3 min, ref Vector3 max, Vector3 point)
        {
            if (point.X < min.X) min.X = point.X;
            if (point.Y < min.Y) min.Y = point.Y;
            if (point.Z < min.Z) min.Z = point.Z;
            if (point.X > max.X) max.X = point.X;
            if (point.Y > max.Y) max.Y = point.Y;
            if (point.Z > max.Z) max.Z = point.Z;
        }

        public override string ToString()
        {
            return IsEmpty
                ? $"Zone {Index}: 0 triangles (empty)"
                : $"Zone {Index}: {_triangles.Length} triangles, center=({Center.X:0.#}, {Center.Y:0.#}, {Center.Z:0.#})";
        }
    }
}
