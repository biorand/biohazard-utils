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

            Quality = GetScalar(root, "mQuality", XfsPropertyType.S32).GetInt32();
            Translation = GetScalar(root, "mTrans", XfsPropertyType.Float3).GetVector3();

            var cameraObjects = ReadContainer(root, "mCameraList", SceneCamera.TypeHash);
            var cameras = cameraObjects.Length == 0 ? Array.Empty<SceneCamera>() : new SceneCamera[cameraObjects.Length];
            for (var i = 0; i < cameraObjects.Length; i++)
                cameras[i] = SceneCamera.FromXfs(i, isUpcut: false, cameraObjects[i]);
            Cameras = cameras;

            var shadowObjects = ReadContainer(root, "mShadowList", SceneShadow.TypeHash);
            var shadows = shadowObjects.Length == 0 ? Array.Empty<SceneShadow>() : new SceneShadow[shadowObjects.Length];
            for (var i = 0; i < shadowObjects.Length; i++)
                shadows[i] = SceneShadow.FromXfs(i, shadowObjects[i]);
            Shadows = shadows;

            var entryObjects = ReadContainer(root, "mEntry", SceneEntry.TypeHash);
            var entries = entryObjects.Length == 0 ? Array.Empty<SceneEntry>() : new SceneEntry[entryObjects.Length];
            for (var i = 0; i < entryObjects.Length; i++)
                entries[i] = SceneEntry.FromXfs(i, entryObjects[i]);
            Entries = entries;

            EnemyPassPoints = ReadPassPoints(root, "mEnemyPassPoint");
            SubPassPoints = ReadPassPoints(root, "mSubPassPoint");

            var neckObjects = ReadContainer(root, "mNeckPoint", SceneNeckPoint.TypeHash);
            var neckPoints = neckObjects.Length == 0 ? Array.Empty<SceneNeckPoint>() : new SceneNeckPoint[neckObjects.Length];
            for (var i = 0; i < neckObjects.Length; i++)
                neckPoints[i] = SceneNeckPoint.FromXfs(neckObjects[i]);
            NeckPoints = neckPoints;

            SeGroup = GetScalar(root, "mSeGroup", XfsPropertyType.S32).GetInt32();

            var seTableObj = ReadSingleObject(root, "mSeTable", SeTableTypeHash);
            SeTable = GetArray(seTableObj, "se_table", XfsPropertyType.S32).GetInt32Array();

            var animSeqObjects = ReadContainer(root, "mSceneAnimSeq", SceneAnimSequence.TypeHash);
            var animSeqs = animSeqObjects.Length == 0 ? Array.Empty<SceneAnimSequence>() : new SceneAnimSequence[animSeqObjects.Length];
            for (var i = 0; i < animSeqObjects.Length; i++)
                animSeqs[i] = SceneAnimSequence.FromXfs(animSeqObjects[i]);
            SceneAnimSequences = animSeqs;

            var upcutObjects = ReadContainer(root, "mUpcutCameraList", SceneCamera.TypeHash);
            var upcuts = upcutObjects.Length == 0 ? Array.Empty<SceneCamera>() : new SceneCamera[upcutObjects.Length];
            for (var i = 0; i < upcutObjects.Length; i++)
                upcuts[i] = SceneCamera.FromXfs(i, isUpcut: true, upcutObjects[i]);
            UpcutCameras = upcuts;

            SceneChorus = GetScalar(root, "mSceneChorus", XfsPropertyType.S32).GetInt32();
            OtherArea = GetScalar(root, "mOtherArea", XfsPropertyType.S32).GetInt32();
            EventAnim = GetScalar(root, "mEventAnim", XfsPropertyType.S32).GetInt32();
        }

        internal static XfsPropertyValue GetScalar(XfsObject obj, string name, XfsPropertyType expectedType)
        {
            var prop = obj.GetProperty(name);
            if (prop.Type != expectedType)
                throw new InvalidDataException($"Property '{name}' on 0x{obj.TypeHash:X8} has type {prop.Type}, expected {expectedType}.");
            if (prop.Count != 1)
                throw new InvalidDataException($"Scalar property '{name}' on 0x{obj.TypeHash:X8} has count {prop.Count}, expected 1.");
            return prop;
        }

        internal static XfsPropertyValue GetArray(XfsObject obj, string name, XfsPropertyType expectedType)
        {
            var prop = obj.GetProperty(name);
            if (prop.Type != expectedType)
                throw new InvalidDataException($"Property '{name}' on 0x{obj.TypeHash:X8} has type {prop.Type}, expected {expectedType}.");
            return prop;
        }

        private static Vector3[] ReadPassPoints(XfsObject root, string propertyName)
        {
            var objs = ReadContainer(root, propertyName, PassPointTypeHash);
            if (objs.Length == 0)
                return Array.Empty<Vector3>();

            var points = new Vector3[objs.Length];
            for (var i = 0; i < objs.Length; i++)
                points[i] = GetScalar(objs[i], "point", XfsPropertyType.Float3).GetVector3();
            return points;
        }

        private static XfsObject ReadSingleObject(XfsObject parent, string propertyName, uint expectedTypeHash)
        {
            var prop = parent.GetProperty(propertyName);
            if (!prop.Definition.IsObject || prop.Count != 1)
                throw new InvalidDataException($"Property '{propertyName}' must contain exactly 1 object.");
            var obj = prop.GetObject();
            if (obj.TypeHash != expectedTypeHash)
                throw new InvalidDataException($"Property '{propertyName}' expected 0x{expectedTypeHash:X8}, got 0x{obj.TypeHash:X8}.");
            return obj;
        }

        private static XfsObject[] ReadContainer(XfsObject root, string propertyName, uint expectedElementHash)
        {
            var container = ReadSingleObject(root, propertyName, MtArrayTypeHash);
            var mpArray = GetArray(container, "mpArray", XfsPropertyType.ClassRef);
            var rawElements = mpArray.Objects;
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
