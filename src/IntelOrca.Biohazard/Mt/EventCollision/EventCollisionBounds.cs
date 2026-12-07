using System;
using System.Globalization;
using System.Numerics;

namespace IntelOrca.Biohazard.Mt.EventCollision
{
    /// <summary>
    /// Axis-aligned bounding box of an <see cref="EventCollisionZone"/> in RE0 room world coordinates.
    /// </summary>
    public readonly struct EventCollisionBounds : IEquatable<EventCollisionBounds>
    {
        private readonly bool _hasBounds;

        public static EventCollisionBounds Empty => default;

        public bool IsEmpty => !_hasBounds;
        public Vector3 Min { get; }
        public Vector3 Max { get; }

        public Vector3 Size => _hasBounds ? Max - Min : Vector3.Zero;

        public Vector3 Center => _hasBounds
            ? new Vector3(
                (float)(((double)Min.X + Max.X) * 0.5),
                (float)(((double)Min.Y + Max.Y) * 0.5),
                (float)(((double)Min.Z + Max.Z) * 0.5))
            : Vector3.Zero;

        public EventCollisionBounds(Vector3 min, Vector3 max)
        {
            if (!EventCollisionTriangle.IsFinite(min) || !EventCollisionTriangle.IsFinite(max))
                throw new ArgumentException("Zone bounds must contain finite coordinates.");
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
                throw new ArgumentException("Zone bounds min cannot exceed max.");
            if (!EventCollisionTriangle.IsFinite(max - min))
                throw new ArgumentException("Zone bounds span exceeds finite single-precision range.");

            _hasBounds = true;
            Min = min;
            Max = max;
        }

        public bool Equals(EventCollisionBounds other) =>
            _hasBounds == other._hasBounds && Min.Equals(other.Min) && Max.Equals(other.Max);

        public override bool Equals(object? obj) => obj is EventCollisionBounds other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = _hasBounds.GetHashCode();
                hash = (hash * 397) ^ Min.GetHashCode();
                hash = (hash * 397) ^ Max.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(EventCollisionBounds left, EventCollisionBounds right) => left.Equals(right);

        public static bool operator !=(EventCollisionBounds left, EventCollisionBounds right) => !left.Equals(right);

        public override string ToString()
        {
            if (!_hasBounds)
                return "[empty]";

            return string.Format(
                CultureInfo.InvariantCulture,
                "[{0:0.#}, {1:0.#}, {2:0.#}]..[{3:0.#}, {4:0.#}, {5:0.#}]",
                Min.X, Min.Y, Min.Z,
                Max.X, Max.Y, Max.Z);
        }
    }
}
