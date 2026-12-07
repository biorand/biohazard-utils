using System;
using System.Collections.Generic;
using System.IO;

namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// Deserialized object instance inside an <see cref="XfsFile"/>.
    /// </summary>
    public sealed class XfsObject
    {
        public int ClassIndex { get; }
        public XfsClassDefinition Class { get; }
        public uint TypeHash => Class.TypeHash;
        public ushort Id { get; }
        public IReadOnlyList<XfsPropertyValue> Properties { get; }

        public XfsObject(int classIndex, XfsClassDefinition @class, ushort id, IReadOnlyList<XfsPropertyValue> properties)
        {
            ClassIndex = classIndex;
            Class = @class ?? throw new ArgumentNullException(nameof(@class));
            Id = id;
            Properties = properties ?? throw new ArgumentNullException(nameof(properties));
        }

        public XfsPropertyValue? FindProperty(string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));

            for (var i = 0; i < Properties.Count; i++)
            {
                if (string.Equals(Properties[i].Name, name, StringComparison.Ordinal))
                    return Properties[i];
            }
            return null;
        }

        public XfsPropertyValue GetProperty(string name)
        {
            return FindProperty(name) ?? throw new InvalidDataException($"XFS object 0x{TypeHash:X8} is missing property '{name}'.");
        }

        public bool TryGetProperty(string name, out XfsPropertyValue? value)
        {
            value = FindProperty(name);
            return value != null;
        }

        /// <summary>
        /// Gets the child object array from an <c>MtArray</c> (<c>0x71134D41</c>) container via its <c>mpArray</c> property.
        /// </summary>
        public IReadOnlyList<XfsObject?> GetArrayElements()
        {
            var prop = GetProperty("mpArray");
            if (!prop.Definition.IsObject)
                throw new InvalidDataException($"XFS object 0x{TypeHash:X8} property 'mpArray' is {prop.Type}, expected an object array.");
            return prop.Objects;
        }

        public override string ToString() => $"0x{TypeHash:X8} (id={Id}, {Properties.Count} properties)";
    }
}
