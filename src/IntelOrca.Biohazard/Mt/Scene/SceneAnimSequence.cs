using System;
using System.Collections.Generic;
using System.IO;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.Scene
{
    /// <summary>
    /// Scene animation sequence table (<c>SceneAnimSeqXml</c>, <c>0x0AE79691</c>) in
    /// <c>rSceneInfo.mSceneAnimSeq</c>.
    /// </summary>
    public sealed class SceneAnimSequence
    {
        public const uint TypeHash = 0x0AE79691;

        public uint SequenceNo { get; }
        public IReadOnlyList<ushort> Data { get; }

        public SceneAnimSequence(uint sequenceNo, IReadOnlyList<ushort> data)
        {
            SequenceNo = sequenceNo;
            Data = data ?? throw new ArgumentNullException(nameof(data));
        }

        internal static SceneAnimSequence FromXfs(XfsObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            if (obj.TypeHash != TypeHash)
                throw new InvalidDataException($"Expected SceneAnimSeqXml (0x{TypeHash:X8}), got 0x{obj.TypeHash:X8}.");

            return new SceneAnimSequence(
                SceneFile.GetScalar(obj, "seq_no", XfsPropertyType.U32).GetUInt32(),
                SceneFile.GetArray(obj, "data", XfsPropertyType.U16).GetUInt16Array());
        }

        public override string ToString() => $"SceneAnimSeq {SequenceNo} ({Data.Count} entries)";
    }
}
