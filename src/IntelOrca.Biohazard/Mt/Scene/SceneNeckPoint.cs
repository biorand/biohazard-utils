using System;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.Scene
{
    /// <summary>
    /// Neck look-at target point (<c>NeckPointXml</c>, <c>0x2B99EF20</c>) in <c>rSceneInfo.mNeckPoint</c>.
    /// </summary>
    public sealed class SceneNeckPoint
    {
        public const uint TypeHash = 0x2B99EF20;

        public Vector3 Position { get; }
        public uint No { get; }
        public int Flag { get; }

        public SceneNeckPoint(Vector3 position, uint no, int flag)
        {
            Position = position;
            No = no;
            Flag = flag;
        }

        internal static SceneNeckPoint FromXfs(XfsObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            if (obj.TypeHash != TypeHash)
                throw new InvalidDataException($"Expected NeckPointXml (0x{TypeHash:X8}), got 0x{obj.TypeHash:X8}.");

            return new SceneNeckPoint(
                SceneFile.GetScalar(obj, "trans", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "no", XfsPropertyType.U32).GetUInt32(),
                SceneFile.GetScalar(obj, "flag", XfsPropertyType.S32).GetInt32());
        }

        public override string ToString() => $"NeckPoint: pos=({Position.X:0.#}, {Position.Y:0.#}, {Position.Z:0.#}), no={No}, flag={Flag}";
    }
}
