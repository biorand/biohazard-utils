using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.EventCollision
{
    /// <summary>
    /// A 48-byte triangle record in an <c>.evc2</c> zone (<c>XfsPropertyType.EventCollisionTriangle</c>),
    /// stored on disk as three little-endian padded <c>vec4</c> vertices (<c>(x, y, z, w)</c>).
    /// </summary>
    public readonly struct EventCollisionTriangle : IEquatable<EventCollisionTriangle>
    {
        public const int WireSize = 48;

        public Vector3 A { get; }
        public Vector3 B { get; }
        public Vector3 C { get; }

        public Vector3 Center => new Vector3(
            (float)(((double)A.X + B.X + C.X) / 3.0),
            (float)(((double)A.Y + B.Y + C.Y) / 3.0),
            (float)(((double)A.Z + B.Z + C.Z) / 3.0));

        public EventCollisionTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            if (!IsFinite(a) || !IsFinite(b) || !IsFinite(c))
                throw new ArgumentException("Triangle vertices must contain finite coordinates.");

            A = a;
            B = b;
            C = c;
        }

        internal static EventCollisionTriangle ReadFromWire(ReadOnlySpan<byte> span, int zoneIndex, int triangleIndex)
        {
            if (span.Length < WireSize)
                throw new InvalidDataException($"Zone {zoneIndex} triangle {triangleIndex} is truncated ({span.Length} bytes, expected {WireSize}).");

            var ax = ReadSingle(span.Slice(0));
            var ay = ReadSingle(span.Slice(4));
            var az = ReadSingle(span.Slice(8));
            var aw = ReadSingle(span.Slice(12));
            var bx = ReadSingle(span.Slice(16));
            var by = ReadSingle(span.Slice(20));
            var bz = ReadSingle(span.Slice(24));
            var bw = ReadSingle(span.Slice(28));
            var cx = ReadSingle(span.Slice(32));
            var cy = ReadSingle(span.Slice(36));
            var cz = ReadSingle(span.Slice(40));
            var cw = ReadSingle(span.Slice(44));

            if (!IsFinite(ax) || !IsFinite(ay) || !IsFinite(az) || !IsFinite(aw) ||
                !IsFinite(bx) || !IsFinite(by) || !IsFinite(bz) || !IsFinite(bw) ||
                !IsFinite(cx) || !IsFinite(cy) || !IsFinite(cz) || !IsFinite(cw))
            {
                throw new InvalidDataException($"Zone {zoneIndex} triangle {triangleIndex} contains non-finite coordinates.");
            }

            return new EventCollisionTriangle(
                new Vector3(ax, ay, az),
                new Vector3(bx, by, bz),
                new Vector3(cx, cy, cz));
        }

        internal static bool IsFinite(float value) => !(float.IsNaN(value) || float.IsInfinity(value));

        internal static bool IsFinite(Vector3 value) => IsFinite(value.X) && IsFinite(value.Y) && IsFinite(value.Z);

        private static unsafe float ReadSingle(ReadOnlySpan<byte> span)
        {
            var bits = BinaryPrimitives.ReadInt32LittleEndian(span);
            return *(float*)&bits;
        }

        public bool Equals(EventCollisionTriangle other) => A.Equals(other.A) && B.Equals(other.B) && C.Equals(other.C);

        public override bool Equals(object? obj) => obj is EventCollisionTriangle other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = A.GetHashCode();
                hash = (hash * 397) ^ B.GetHashCode();
                hash = (hash * 397) ^ C.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(EventCollisionTriangle left, EventCollisionTriangle right) => left.Equals(right);

        public static bool operator !=(EventCollisionTriangle left, EventCollisionTriangle right) => !left.Equals(right);

        public override string ToString()
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "[({0:0.#}, {1:0.#}, {2:0.#}), ({3:0.#}, {4:0.#}, {5:0.#}), ({6:0.#}, {7:0.#}, {8:0.#})]",
                A.X, A.Y, A.Z,
                B.X, B.Y, B.Z,
                C.X, C.Y, C.Z);
        }
    }
}
