using System;
using System.Collections.Generic;
using System.Globalization;

namespace IntelOrca.Biohazard.Mt.Arc
{
    /// <summary>
    /// A resource type that can be stored in an ARC file. Each entry in an ARC file stores the type
    /// hash (see <see cref="MtHash.GetTypeHash"/>) of the resource class name instead of a file
    /// extension.
    /// </summary>
    public sealed class ArcResourceType
    {
        public string ClassName { get; }
        public string Extension { get; }
        public uint Hash { get; }

        public ArcResourceType(string className, string extension)
        {
            ClassName = className ?? throw new ArgumentNullException(nameof(className));
            Extension = extension ?? throw new ArgumentNullException(nameof(extension));
            Hash = MtHash.GetTypeHash(className);
        }

        public override string ToString() => $"{ClassName} (.{Extension}, 0x{Hash:X8})";
    }

    /// <summary>
    /// Table of the resource types found in Resident Evil 0 HD ARC files.
    /// </summary>
    /// <remarks>
    /// Class names come from the game executable and hash to every type hash used by the game's ARC
    /// files. Extensions come from the matching loose files in nativePC, or from the extension string
    /// the executable registers next to the class name.
    /// </remarks>
    public static class ArcResourceTypes
    {
        private static readonly ArcResourceType[] g_known = new[]
        {
            new ArcResourceType("rArrange", "loc2"),
            new ArcResourceType("rBgChangeTable", "bct2"),
            new ArcResourceType("rCameraList", "lcm"),
            new ArcResourceType("rChainCol", "ccl"),
            new ArcResourceType("rCnsTinyChain", "ctc"),
            new ArcResourceType("rCollision", "sbc"),
            new ArcResourceType("rCutScrParamPackage", "cspp"),
            new ArcResourceType("rDoorScene", "bds2"),
            new ArcResourceType("rEffect2D", "e2d"),
            new ArcResourceType("rEffectAnim", "ean"),
            new ArcResourceType("rEffectColorCorrect", "efcc"),
            new ArcResourceType("rEffectList", "efl"),
            new ArcResourceType("rEffectProvider", "epv"),
            new ArcResourceType("rEffectStrip", "efs"),
            new ArcResourceType("rEventCollision", "evc2"),
            new ArcResourceType("rEventScript", "bes2"),
            new ArcResourceType("rGUI", "gui"),
            new ArcResourceType("rGUIFont", "gfd"),
            new ArcResourceType("rGUIIconInfo", "gii"),
            new ArcResourceType("rGUIMessage", "gmd"),
            new ArcResourceType("rItemAngle", "itm"),
            new ArcResourceType("rJointEx", "jex"),
            new ArcResourceType("rMapLocate", "mloc"),
            new ArcResourceType("rMaterial", "mrl"),
            new ArcResourceType("rMirrorSetData", "msd"),
            new ArcResourceType("rModel", "mod"),
            new ArcResourceType("rMotionList", "lmt"),
            new ArcResourceType("rMovieOnMemory", "wmv"),
            new ArcResourceType("rPartsSelector", "mps"),
            new ArcResourceType("rPlayerCostume", "pcos"),
            new ArcResourceType("rPlayerMotionTimeTable", "pmtt"),
            new ArcResourceType("rPropParam", "prp"),
            new ArcResourceType("rRenderTargetTexture", "rtex"),
            new ArcResourceType("rRoomCutListPackage", "rclp"),
            new ArcResourceType("rRumble", "rbl2"),
            new ArcResourceType("rSceneEffect", "stef"),
            new ArcResourceType("rSceneInfo", "bscn"),
            new ArcResourceType("rScheduler", "sdl"),
            new ArcResourceType("rShaderPackage", "spkg"),
            new ArcResourceType("rSoundBank", "sbkr"),
            new ArcResourceType("rSoundCurveSet", "scsr"),
            new ArcResourceType("rSoundDirectionalSet", "sdsr"),
            new ArcResourceType("rSoundRequest", "srqr"),
            new ArcResourceType("rSoundReverb", "revr"),
            new ArcResourceType("rSoundReverbTable", "rvt"),
            new ArcResourceType("rSoundSourceMSADPCM", "xsew"),
            new ArcResourceType("rTexture", "tex"),
            new ArcResourceType("rTextureDetailEdit", "tde"),
            new ArcResourceType("rUpCutElevator", "uce2"),
            new ArcResourceType("rUpCutObjTable", "uct2"),
            new ArcResourceType("rUpCutPuzzle", "ucp2"),
            new ArcResourceType("rVibration", "vib"),
            new ArcResourceType("rWeaponAttachOffset", "wao"),
            new ArcResourceType("rWeskerAttackData", "wad"),
            new ArcResourceType("rWeskerParamTable", "wpt"),
        };

        private static readonly Dictionary<uint, ArcResourceType> g_byHash = CreateHashLookup();
        private static readonly Dictionary<string, ArcResourceType> g_byExtension = CreateExtensionLookup();

        private static Dictionary<uint, ArcResourceType> CreateHashLookup()
        {
            var result = new Dictionary<uint, ArcResourceType>();
            foreach (var t in g_known)
                result.Add(t.Hash, t);
            return result;
        }

        private static Dictionary<string, ArcResourceType> CreateExtensionLookup()
        {
            var result = new Dictionary<string, ArcResourceType>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in g_known)
                result.Add(t.Extension, t);
            return result;
        }

        public static IReadOnlyList<ArcResourceType> Known => g_known;

        public static ArcResourceType? FromHash(uint hash)
        {
            return g_byHash.TryGetValue(hash, out var result) ? result : null;
        }

        public static ArcResourceType? FromExtension(string extension)
        {
            if (extension == null)
                throw new ArgumentNullException(nameof(extension));
            return g_byExtension.TryGetValue(TrimDot(extension), out var result) ? result : null;
        }

        /// <summary>
        /// Gets the file extension (without a leading dot) for a type hash. Unknown type hashes
        /// produce the hash as 8 upper case hexadecimal digits, which <see cref="GetHash"/> accepts.
        /// </summary>
        public static string GetExtension(uint hash)
        {
            return FromHash(hash)?.Extension ?? hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Gets the type hash for a file extension (with or without a leading dot). Accepts the known
        /// extensions and 8 hexadecimal digits for any other type.
        /// </summary>
        public static uint GetHash(string extension)
        {
            if (TryGetHash(extension, out var hash))
                return hash;
            throw new ArgumentException($"Unknown resource extension '{extension}'.", nameof(extension));
        }

        public static bool TryGetHash(string extension, out uint hash)
        {
            if (extension == null)
                throw new ArgumentNullException(nameof(extension));

            var type = FromExtension(extension);
            if (type != null)
            {
                hash = type.Hash;
                return true;
            }

            extension = TrimDot(extension);
            if (extension.Length == 8 &&
                uint.TryParse(extension, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out hash))
            {
                return true;
            }

            hash = 0;
            return false;
        }

        private static string TrimDot(string extension) => extension.StartsWith(".") ? extension.Substring(1) : extension;
    }
}
