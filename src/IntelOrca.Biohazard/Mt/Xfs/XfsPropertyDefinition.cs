using System;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// Schema definition for a single property in an <see cref="XfsClassDefinition"/>.
    /// </summary>
    public sealed class XfsPropertyDefinition
    {
        public string Name { get; }
        public XfsPropertyType Type { get; }
        public byte Attributes { get; }
        public ushort ElementSize { get; }

        public bool IsObject => Type == XfsPropertyType.Class || Type == XfsPropertyType.ClassRef;

        public XfsPropertyDefinition(string name, XfsPropertyType type, byte attributes, ushort elementSize)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Type = type;
            Attributes = attributes;
            ElementSize = elementSize;
        }

        public override string ToString() => $"{Name} ({Type}, size={ElementSize}, attr=0x{Attributes:X2})";
    }
}
