using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.Scene
{
    public readonly struct SceneCameraFog
    {
        public uint Type { get; }
        public Vector3 Color { get; }
        public float Near { get; }
        public float Far { get; }
        public int Range { get; }

        public SceneCameraFog(uint type, Vector3 color, float near, float far, int range)
        {
            Type = type;
            Color = color;
            Near = near;
            Far = far;
            Range = range;
        }
    }

    public readonly struct SceneCameraScroll
    {
        public uint Flag { get; }
        public float Speed { get; }
        public float MaxSpeed { get; }

        public bool IsScrolling => Flag != 0;

        public SceneCameraScroll(uint flag, float speed, float maxSpeed)
        {
            Flag = flag;
            Speed = speed;
            MaxSpeed = maxSpeed;
        }
    }

    public readonly struct SceneCameraAnimRef
    {
        public ushort ListNo { get; }
        public ushort No { get; }

        public SceneCameraAnimRef(ushort listNo, ushort no)
        {
            ListNo = listNo;
            No = no;
        }

        public override string ToString() => $"({ListNo}, {No})";
    }

    /// <summary>
    /// A camera cut (<c>SceneCameraXml</c>, <c>0x7CFCFF8F</c>) in <c>rSceneInfo.mCameraList</c> or
    /// <c>rSceneInfo.mUpcutCameraList</c>.
    /// </summary>
    public sealed class SceneCamera
    {
        public const uint TypeHash = 0x7CFCFF8F;
        public const int SceneAnimSlotCount = 8;

        public int Index { get; }
        public bool IsUpcut { get; }
        public Vector3 Position { get; }
        public Vector3 Rotation { get; }
        public bool FovFlag { get; }
        public float Distance { get; }
        public float Near { get; }
        public float Far { get; }
        public float DepthNear { get; }
        public float DepthFar { get; }
        public uint DepthSize { get; }
        public int MapNo { get; }
        public int RoomNo { get; }
        public SceneCameraFog Fog { get; }
        public Vector3 BackgroundColor { get; }
        public XfsPoint BackgroundOffset0 { get; }
        public XfsPoint BackgroundOffset1 { get; }
        public IReadOnlyList<SceneCameraAnimRef> SceneAnims { get; }
        public Vector3 MirrorPosition { get; }
        public Vector3 MirrorDirection { get; }
        public SceneCameraScroll Scroll { get; }
        public int Se { get; }
        public float ObjectNear { get; }

        public SceneCamera(
            int index,
            bool isUpcut,
            Vector3 position,
            Vector3 rotation,
            bool fovFlag,
            float distance,
            float near,
            float far,
            float depthNear,
            float depthFar,
            uint depthSize,
            int mapNo,
            int roomNo,
            SceneCameraFog fog,
            Vector3 backgroundColor,
            XfsPoint backgroundOffset0,
            XfsPoint backgroundOffset1,
            IReadOnlyList<SceneCameraAnimRef> sceneAnims,
            Vector3 mirrorPosition,
            Vector3 mirrorDirection,
            SceneCameraScroll scroll,
            int se,
            float objectNear)
        {
            Index = index;
            IsUpcut = isUpcut;
            Position = position;
            Rotation = rotation;
            FovFlag = fovFlag;
            Distance = distance;
            Near = near;
            Far = far;
            DepthNear = depthNear;
            DepthFar = depthFar;
            DepthSize = depthSize;
            MapNo = mapNo;
            RoomNo = roomNo;
            Fog = fog;
            BackgroundColor = backgroundColor;
            BackgroundOffset0 = backgroundOffset0;
            BackgroundOffset1 = backgroundOffset1;
            SceneAnims = sceneAnims ?? throw new ArgumentNullException(nameof(sceneAnims));
            MirrorPosition = mirrorPosition;
            MirrorDirection = mirrorDirection;
            Scroll = scroll;
            Se = se;
            ObjectNear = objectNear;
        }

        internal static SceneCamera FromXfs(int index, bool isUpcut, XfsObject obj)
        {
            if (obj == null)
                throw new ArgumentNullException(nameof(obj));
            if (obj.TypeHash != TypeHash)
                throw new InvalidDataException($"Expected SceneCameraXml (0x{TypeHash:X8}), got 0x{obj.TypeHash:X8}.");

            var sceneAnims = new SceneCameraAnimRef[SceneAnimSlotCount];
            for (var i = 0; i < SceneAnimSlotCount; i++)
            {
                sceneAnims[i] = new SceneCameraAnimRef(
                    SceneFile.GetScalar(obj, $"sceneAnim[{i}].lno", XfsPropertyType.U16).GetUInt16(),
                    SceneFile.GetScalar(obj, $"sceneAnim[{i}].no", XfsPropertyType.U16).GetUInt16());
            }

            var fog = new SceneCameraFog(
                SceneFile.GetScalar(obj, "fog.type", XfsPropertyType.U32).GetUInt32(),
                SceneFile.GetScalar(obj, "fog.color", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "fog.near", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "fog.far", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "fog.range", XfsPropertyType.S32).GetInt32());

            var scroll = new SceneCameraScroll(
                SceneFile.GetScalar(obj, "scroll.flag", XfsPropertyType.U32).GetUInt32(),
                SceneFile.GetScalar(obj, "scroll.speed", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "scroll.max_speed", XfsPropertyType.F32).GetSingle());

            return new SceneCamera(
                index,
                isUpcut,
                SceneFile.GetScalar(obj, "trans", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "rot", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "fov_flag", XfsPropertyType.Bool).GetBool(),
                SceneFile.GetScalar(obj, "dist", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "near", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "far", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "dnear", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "dfar", XfsPropertyType.F32).GetSingle(),
                SceneFile.GetScalar(obj, "dsize", XfsPropertyType.U32).GetUInt32(),
                SceneFile.GetScalar(obj, "mapNo", XfsPropertyType.S32).GetInt32(),
                SceneFile.GetScalar(obj, "roomNo", XfsPropertyType.S32).GetInt32(),
                fog,
                SceneFile.GetScalar(obj, "bg.color", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "bg[0].offset", XfsPropertyType.Point).GetPoint(),
                SceneFile.GetScalar(obj, "bg[1].offset", XfsPropertyType.Point).GetPoint(),
                sceneAnims,
                SceneFile.GetScalar(obj, "mirror.pos", XfsPropertyType.Float3).GetVector3(),
                SceneFile.GetScalar(obj, "mirror.dir", XfsPropertyType.Float3).GetVector3(),
                scroll,
                SceneFile.GetScalar(obj, "se", XfsPropertyType.S32).GetInt32(),
                SceneFile.GetScalar(obj, "ObjectNear", XfsPropertyType.F32).GetSingle());
        }

        public override string ToString()
        {
            var kind = IsUpcut ? "UpcutCamera" : "Camera";
            return $"{kind} {Index}: pos=({Position.X:0.#}, {Position.Y:0.#}, {Position.Z:0.#}), mapNo={MapNo}";
        }
    }
}
