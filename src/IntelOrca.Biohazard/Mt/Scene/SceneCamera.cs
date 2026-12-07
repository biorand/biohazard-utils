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
                    obj.GetProperty($"sceneAnim[{i}].lno").GetUInt16(),
                    obj.GetProperty($"sceneAnim[{i}].no").GetUInt16());
            }

            var fog = new SceneCameraFog(
                obj.GetProperty("fog.type").GetUInt32(),
                obj.GetProperty("fog.color").GetVector3(),
                obj.GetProperty("fog.near").GetSingle(),
                obj.GetProperty("fog.far").GetSingle(),
                obj.GetProperty("fog.range").GetInt32());

            var scroll = new SceneCameraScroll(
                obj.GetProperty("scroll.flag").GetUInt32(),
                obj.GetProperty("scroll.speed").GetSingle(),
                obj.GetProperty("scroll.max_speed").GetSingle());

            return new SceneCamera(
                index,
                isUpcut,
                obj.GetProperty("trans").GetVector3(),
                obj.GetProperty("rot").GetVector3(),
                obj.GetProperty("fov_flag").GetBool(),
                obj.GetProperty("dist").GetSingle(),
                obj.GetProperty("near").GetSingle(),
                obj.GetProperty("far").GetSingle(),
                obj.GetProperty("dnear").GetSingle(),
                obj.GetProperty("dfar").GetSingle(),
                obj.GetProperty("dsize").GetUInt32(),
                obj.GetProperty("mapNo").GetInt32(),
                obj.GetProperty("roomNo").GetInt32(),
                fog,
                obj.GetProperty("bg.color").GetVector3(),
                obj.GetProperty("bg[0].offset").GetPoint(),
                obj.GetProperty("bg[1].offset").GetPoint(),
                sceneAnims,
                obj.GetProperty("mirror.pos").GetVector3(),
                obj.GetProperty("mirror.dir").GetVector3(),
                scroll,
                obj.GetProperty("se").GetInt32(),
                obj.GetProperty("ObjectNear").GetSingle());
        }

        public override string ToString()
        {
            var kind = IsUpcut ? "UpcutCamera" : "Camera";
            return $"{kind} {Index}: pos=({Position.X:0.#}, {Position.Y:0.#}, {Position.Z:0.#}), mapNo={MapNo}";
        }
    }
}
