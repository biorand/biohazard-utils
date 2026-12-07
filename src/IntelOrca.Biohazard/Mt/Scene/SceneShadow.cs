using System;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.Scene
{
    /// <summary>
    /// Per-camera shadow projection parameters (<c>SceneShadowXml</c>, <c>0x2E8D4474</c>) in
    /// <c>rSceneInfo.mShadowList</c>.
    /// </summary>
    public sealed class SceneShadow
    {
        public const uint TypeHash = 0x2E8D4474;

        public int Index { get; }
        public Vector3 At { get; }
        public Vector3 Rotation { get; }
        public float Length { get; }
        public float Zoom { get; }

        public SceneShadow(int index, Vector3 at, Vector3 rotation, float length, float zoom)
        {
            Index = index;
            At = at;
            Rotation = rotation;
            Length = length;
            Zoom = zoom;
        }

        internal static SceneShadow FromXfs(int index, XfsObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            if (obj.TypeHash != TypeHash)
                throw new InvalidDataException($"Expected SceneShadowXml (0x{TypeHash:X8}), got 0x{obj.TypeHash:X8}.");

            return new SceneShadow(
                index,
                SceneFile.GetScalar(obj, "at", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "rot", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "length", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "zoom", XfsPropertyType.F32).GetSingle());
        }

        public override string ToString() => $"Shadow {Index}: at=({At.X:0.#}, {At.Y:0.#}, {At.Z:0.#}), length={Length:0.##}, zoom={Zoom:0.###}";
    }
}
