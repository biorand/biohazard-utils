using System;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// External resource reference stored by <see cref="XfsPropertyType.Custom"/> properties.
    /// </summary>
    public readonly struct XfsResourceReference : IEquatable<XfsResourceReference>
    {
        public byte Tag { get; }
        public string TypeName { get; }
        public string Path { get; }

        public XfsResourceReference(byte tag, string typeName, string path)
        {
            Tag = tag;
            TypeName = typeName ?? throw new ArgumentNullException(nameof(typeName));
            Path = path ?? throw new ArgumentNullException(nameof(path));
        }

        public bool Equals(XfsResourceReference other)
        {
            return Tag == other.Tag &&
                   string.Equals(TypeName ?? string.Empty, other.TypeName ?? string.Empty, StringComparison.Ordinal) &&
                   string.Equals(Path ?? string.Empty, other.Path ?? string.Empty, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj) => obj is XfsResourceReference other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = Tag.GetHashCode();
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(TypeName ?? string.Empty);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Path ?? string.Empty);
                return hash;
            }
        }

        public static bool operator ==(XfsResourceReference left, XfsResourceReference right) => left.Equals(right);
        public static bool operator !=(XfsResourceReference left, XfsResourceReference right) => !left.Equals(right);

        public override string ToString() => $"{TypeName ?? string.Empty}: {Path ?? string.Empty}";
    }
}
