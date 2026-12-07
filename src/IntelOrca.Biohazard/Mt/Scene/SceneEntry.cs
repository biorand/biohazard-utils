using System;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.Scene
{
    /// <summary>
    /// A room spawn / entry record (<c>EntryPointXml</c>, <c>0x42890DA7</c>) in <c>rSceneInfo.mEntry</c>.
    /// </summary>
    public sealed class SceneEntry
    {
        public const uint TypeHash = 0x42890DA7;

        public int Index { get; }
        public Vector3 Trans0 { get; }
        public Vector3 Rot0 { get; }
        public Vector3 Trans1 { get; }
        public Vector3 Rot1 { get; }
        public Vector3 Trans2 { get; }
        public Vector3 Rot2 { get; }

        public Vector3 Position => Trans0;
        public Vector3 Rotation => Rot0;
        public float HeadingRadians => -Rot0.Y;
        public float HeadingDegrees => HeadingRadians * (180f / (float)Math.PI);
        public Vector3 PartnerPosition => Trans2;
        public Vector3 PartnerRotation => Rot2;

        public bool HasPrimaryPosition => !IsUnsetPosition(Trans0);
        public bool HasAlternatePosition => !IsUnsetPosition(Trans1);
        public bool HasPartnerPosition => !IsUnsetPosition(Trans2);

        /// <summary>
        /// True when any of the three placement slots (<c>trans0</c>, <c>trans1</c>, <c>trans2</c>) uses
        /// the unset <c>(0, 0, -0.0)</c> sentinel. Every real door-targetable entry in RE0 HD has all
        /// three slots populated; entries with unset slots are reserved for cutscenes, splits, or dummy
        /// placeholders.
        /// </summary>
        public bool IsDemoOnly => !HasPrimaryPosition || !HasAlternatePosition || !HasPartnerPosition;

        public SceneEntry(
            int index,
            Vector3 trans0,
            Vector3 rot0,
            Vector3 trans1,
            Vector3 rot1,
            Vector3 trans2,
            Vector3 rot2)
        {
            Index = index;
            Trans0 = trans0;
            Rot0 = rot0;
            Trans1 = trans1;
            Rot1 = rot1;
            Trans2 = trans2;
            Rot2 = rot2;
        }

        internal static SceneEntry FromXfs(int index, XfsObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            if (obj.TypeHash != TypeHash)
                throw new InvalidDataException($"Expected EntryPointXml (0x{TypeHash:X8}), got 0x{obj.TypeHash:X8}.");

            return new SceneEntry(
                index,
                SceneFile.GetScalar(obj, "trans0", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "rot0", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "trans1", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "rot1", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "trans2", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "rot2", XfsPropertyType.Float3).GetVector3());
        }

        /// <summary>
        /// Checks whether a position vector equals the exact IEEE-754 unset sentinel
        /// <c>(+0.0f, +0.0f, -0.0f)</c> (<c>0x00000000, 0x00000000, 0x80000000</c>).
        /// </summary>
        public static unsafe bool IsUnsetPosition(Vector3 position)
        {
            var x = position.X;
            var y = position.Y;
            var z = position.Z;
            return *(uint*)&x == 0u && *(uint*)&y == 0u && *(uint*)&z == 0x80000000u;
        }

        public override string ToString()
        {
            var tag = IsDemoOnly ? " (demo-only)" : string.Empty;
            return $"Entry {Index}: pos=({Position.X:0.#}, {Position.Y:0.#}, {Position.Z:0.#}), heading={HeadingDegrees:0.#}deg{tag}";
        }
    }
}
