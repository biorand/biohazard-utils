using System;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// Schema definition for a serialized MT Framework DTI class inside an <see cref="XfsFile"/>.
    /// </summary>
    public sealed class XfsClassDefinition
    {
        public uint TypeHash { get; }
        public uint Flags { get; }
        public IReadOnlyList<XfsPropertyDefinition> Properties { get; }

        public XfsClassDefinition(uint typeHash, uint flags, IReadOnlyList<XfsPropertyDefinition> properties)
        {
            TypeHash = typeHash;
            Flags = flags;
            Properties = properties ?? throw new ArgumentNullException(nameof(properties));
        }

        public override string ToString() => $"0x{TypeHash:X8} ({Properties.Count} properties)";
    }
}
