using System;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// Two-dimensional signed 32-bit integer point (<see cref="XfsPropertyType.Point"/>).
    /// </summary>
    public readonly struct XfsPoint : IEquatable<XfsPoint>
    {
        public int X { get; }
        public int Y { get; }

        public XfsPoint(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(XfsPoint other) => X == other.X && Y == other.Y;

        public override bool Equals(object? obj) => obj is XfsPoint other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public static bool operator ==(XfsPoint left, XfsPoint right) => left.Equals(right);
        public static bool operator !=(XfsPoint left, XfsPoint right) => !left.Equals(right);

        public override string ToString() => $"({X}, {Y})";
    }
}
