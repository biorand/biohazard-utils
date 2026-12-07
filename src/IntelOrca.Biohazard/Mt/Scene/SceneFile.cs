using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Xfs;

namespace IntelOrca.Biohazard.Mt.Scene
{
    /// <summary>
    /// Resident Evil 0 HD room scene metadata (<c>rSceneInfo</c>, <c>.bscn</c>), stored as MT Framework
    /// XFS v15.1 under <c>nativePC/scene/*.bscn</c> and <c>nativePC/arc/scene/*.arc</c>.
    /// </summary>
    public sealed class SceneFile
    {
        public const uint RootTypeHash = 0x0B2FACE7;
        public const uint MtArrayTypeHash = 0x71134D41;
        public const uint PassPointTypeHash = 0x4EDFC3C1;
        public const uint SeTableTypeHash = 0x47F1A0F9;

        public XfsFile Xfs { get; }
        public ReadOnlyMemory<byte> Data => Xfs.Data;

        public int Quality { get; }
        public Vector3 Translation { get; }
        public IReadOnlyList<SceneCamera> Cameras { get; }
        public IReadOnlyList<SceneShadow> Shadows { get; }
        public IReadOnlyList<SceneEntry> Entries { get; }
        public IReadOnlyList<Vector3> EnemyPassPoints { get; }
        public IReadOnlyList<Vector3> SubPassPoints { get; }
        public IReadOnlyList<SceneNeckPoint> NeckPoints { get; }
        public int SeGroup { get; }
        public IReadOnlyList<int> SeTable { get; }
        public IReadOnlyList<SceneAnimSequence> SceneAnimSequences { get; }
        public IReadOnlyList<SceneCamera> UpcutCameras { get; }
        public int SceneChorus { get; }
        public int OtherArea { get; }
        public int EventAnim { get; }

        public SceneFile(string path)
            : this(new XfsFile(path))
        {
        }

        public SceneFile(ReadOnlyMemory<byte> data)
            : this(new XfsFile(data))
        {
        }

        public SceneFile(XfsFile xfs)
        {
            Xfs = xfs ?? throw new ArgumentNullException(nameof(xfs));
            var root = xfs.Root;
            if (root.TypeHash != RootTypeHash)
                throw new InvalidDataException($"Expected rSceneInfo root (0x{RootTypeHash:X8}), got 0x{root.TypeHash:X8}.");

            Quality = root.TryGetProperty("mQuality", out var qualityProp) ? qualityProp!.GetInt32() : 0;
            Translation = root.TryGetProperty("mTrans", out var transProp) ? transProp!.GetVector3() : Vector3.Zero;

            var cameraObjects = ReadContainer(root, "mCameraList", SceneCamera.TypeHash, required: true);
            var cameras = cameraObjects.Length == 0 ? Array.Empty<SceneCamera>() : new SceneCamera[cameraObjects.Length];
            for (var i = 0; i < cameraObjects.Length; i++)
                cameras[i] = SceneCamera.FromXfs(i, isUpcut: false, cameraObjects[i]);
            Cameras = cameras;

            var shadowObjects = ReadContainer(root, "mShadowList", SceneShadow.TypeHash, required: false);
            var shadows = shadowObjects.Length == 0 ? Array.Empty<SceneShadow>() : new SceneShadow[shadowObjects.Length];
            for (var i = 0; i < shadowObjects.Length; i++)
                shadows[i] = SceneShadow.FromXfs(i, shadowObjects[i]);
            Shadows = shadows;

            var entryObjects = ReadContainer(root, "mEntry", SceneEntry.TypeHash, required: true);
            var entries = entryObjects.Length == 0 ? Array.Empty<SceneEntry>() : new SceneEntry[entryObjects.Length];
            for (var i = 0; i < entryObjects.Length; i++)
                entries[i] = SceneEntry.FromXfs(i, entryObjects[i]);
            Entries = entries;

            EnemyPassPoints = ReadPassPoints(root, "mEnemyPassPoint");
            SubPassPoints = ReadPassPoints(root, "mSubPassPoint");

            var neckObjects = ReadContainer(root, "mNeckPoint", SceneNeckPoint.TypeHash, required: false);
            var neckPoints = neckObjects.Length == 0 ? Array.Empty<SceneNeckPoint>() : new SceneNeckPoint[neckObjects.Length];
            for (var i = 0; i < neckObjects.Length; i++)
                neckPoints[i] = SceneNeckPoint.FromXfs(neckObjects[i]);
            NeckPoints = neckPoints;

            SeGroup = root.TryGetProperty("mSeGroup", out var seGroupProp) ? seGroupProp!.GetInt32() : 0;

            if (root.TryGetProperty("mSeTable", out var seTableContainerProp))
            {
                var seTableObj = ReadSingleObject(seTableContainerProp!, "mSeTable", SeTableTypeHash);
                SeTable = seTableObj.GetProperty("se_table").GetInt32Array();
            }
            else
            {
                SeTable = Array.Empty<int>();
            }

            var animSeqObjects = ReadContainer(root, "mSceneAnimSeq", SceneAnimSequence.TypeHash, required: false);
            var animSeqs = animSeqObjects.Length == 0 ? Array.Empty<SceneAnimSequence>() : new SceneAnimSequence[animSeqObjects.Length];
            for (var i = 0; i < animSeqObjects.Length; i++)
                animSeqs[i] = SceneAnimSequence.FromXfs(animSeqObjects[i]);
            SceneAnimSequences = animSeqs;

            var upcutObjects = ReadContainer(root, "mUpcutCameraList", SceneCamera.TypeHash, required: false);
            var upcuts = upcutObjects.Length == 0 ? Array.Empty<SceneCamera>() : new SceneCamera[upcutObjects.Length];
            for (var i = 0; i < upcutObjects.Length; i++)
                upcuts[i] = SceneCamera.FromXfs(i, isUpcut: true, upcutObjects[i]);
            UpcutCameras = upcuts;

            SceneChorus = root.TryGetProperty("mSceneChorus", out var chorusProp) ? chorusProp!.GetInt32() : 0;
            OtherArea = root.TryGetProperty("mOtherArea", out var otherAreaProp) ? otherAreaProp!.GetInt32() : 0;
            EventAnim = root.TryGetProperty("mEventAnim", out var eventAnimProp) ? eventAnimProp!.GetInt32() : 0;
        }

        private static Vector3[] ReadPassPoints(XfsObject root, string propertyName)
        {
            var objs = ReadContainer(root, propertyName, PassPointTypeHash, required: false);
            if (objs.Length == 0)
                return Array.Empty<Vector3>();

            var points = new Vector3[objs.Length];
            for (var i = 0; i < objs.Length; i++)
                points[i] = objs[i].GetProperty("point").GetVector3();
            return points;
        }

        private static XfsObject ReadSingleObject(XfsPropertyValue prop, string propertyName, uint expectedTypeHash)
        {
            if (!prop.Definition.IsObject || prop.Count != 1)
                throw new InvalidDataException($"Property '{propertyName}' must contain exactly 1 object.");
            var obj = prop.GetObject();
            if (obj.TypeHash != expectedTypeHash)
                throw new InvalidDataException($"Property '{propertyName}' expected 0x{expectedTypeHash:X8}, got 0x{obj.TypeHash:X8}.");
            return obj;
        }

        private static XfsObject[] ReadContainer(XfsObject root, string propertyName, uint expectedElementHash, bool required)
        {
            if (!root.TryGetProperty(propertyName, out var prop))
            {
                if (required)
                    throw new InvalidDataException($"rSceneInfo is missing required property '{propertyName}'.");
                return Array.Empty<XfsObject>();
            }

            var container = ReadSingleObject(prop!, propertyName, MtArrayTypeHash);
            var rawElements = container.GetArrayElements();
            if (rawElements.Count == 0)
                return Array.Empty<XfsObject>();

            var result = new XfsObject[rawElements.Count];
            for (var i = 0; i < rawElements.Count; i++)
            {
                var el = rawElements[i] ?? throw new InvalidDataException($"'{propertyName}[{i}]' is null.");
                if (el.TypeHash != expectedElementHash)
                    throw new InvalidDataException($"'{propertyName}[{i}]' expected 0x{expectedElementHash:X8}, got 0x{el.TypeHash:X8}.");
                result[i] = el;
            }
            return result;
        }

        public override string ToString() => $"SceneFile: {Entries.Count} entries, {Cameras.Count} cameras, {UpcutCameras.Count} upcut cameras";
    }
}
