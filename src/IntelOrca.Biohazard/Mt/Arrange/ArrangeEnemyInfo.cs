using System;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    public enum ArrangeEnemyCategory
    {
        Zombie,
        StandardCreature,
        SpecialCreature,
        Boss,
        Internal,
    }

    [Flags]
    public enum ArrangeEnemyTraits
    {
        None = 0,
        ElevatedSpawn = 1 << 0,
        WaterBound = 1 << 1,
        Swarm = 1 << 2,
        MiniBoss = 1 << 3,
        WideFootprint = 1 << 4,
        ScriptedInVanillaRoom = 1 << 5,
    }

    /// <summary>
    /// Sound effect bank id from <c>re0hd.exe</c>'s <c>EnemySeMap</c> (<c>0x00DB4120</c>).
    /// The game loads enemy SE into a single shared slot (slot 6), so mixing families in one room
    /// evicts the earlier family's sound bank when a later family spawns.
    /// </summary>
    public enum ArrangeEnemySeFamily
    {
        None = -1,
        Cerberus = 11,
        Crow = 13,
        PlagueCrawler = 15,
        Hunter = 16,
        Centurion = 17,
        Bat = 18,
        Zombie = 19,
        Lurker = 21,
        Stinger = 22,
        GiantSpider = 23,
        ProtoTyrant = 24,
        Eliminator = 25,
        Leech = 26,
        MimicryMarcus = 27,
        QueenLeech = 28,
        QueenLeech2 = 29,
    }

    /// <summary>
    /// Fixed 20-slot handle pools inside <c>sEnemy</c> (<c>0x00DCDC78</c>).
    /// </summary>
    public enum ArrangeEnemyPool
    {
        None = 0,
        Zombie,
        Cerberus,
        Stinger,
        Crow,
        PlagueCrawler,
        GiantSpider,
        Lurker,
    }

    /// <summary>
    /// Static engine compatibility metadata for all 38 <c>uEnemy*</c> classes in Resident Evil 0 HD
    /// (Jan 28 2025 build), including HP tier bounds (<c>Enemy_Life_tbl</c> at <c>0x00D79E78</c>),
    /// SE families (<c>0x00DB4120</c>), <c>sEnemy</c> pool caps, child asset dependencies, elevation
    /// behavior, and all 22 rooms with <c>.bes2</c> enemy-type script couplings (<c>EnemyDeathTypeAll</c>
    /// opcode <c>0x0B2</c>, <c>cond = 25</c> trigger, and <c>ObjPosSetOff</c> opcode <c>0x0F1</c>).
    /// </summary>
    public sealed class ArrangeEnemyInfo
    {
        public const int EnemyPoolCapacity = 20;
        public const int MaxSimultaneousUnits = 90;
        public const int MaxSaveableArrangeSlots = 980;
        public const int EnemySeBankSlot = 6;

        public const float DefaultCrowElevation = 180f;
        public const float DefaultBatElevation = 200f;
        public const float DefaultInfectedBatElevation = 239f;

        private static readonly ArrangeEnemyInfo[] g_allEntries = CreateEntries();
        private static readonly Dictionary<byte, ArrangeEnemyInfo> g_byType = CreateLookup(g_allEntries);
        private static readonly ArrangeEnemyInfo[] g_placeableEntries = Filter(g_allEntries, x => x.IsPlaceable);
        private static readonly ArrangeEnemyInfo[] g_randomizableEntries = Filter(g_allEntries, x => x.IsRandomizable);
        private static readonly ArrangeEnemyInfo[] g_standardRandomizableEntries = Filter(g_allEntries, x => x.IsStandardRandomizable);
        private static readonly ArrangeEnemyScriptCheck[] g_scriptChecks = CreateScriptChecks();
        private static readonly ArrangeEnemyScriptCheck[] g_enemyDeathTypeAllRooms = Filter(g_scriptChecks, x => x.HasEnemyDeathTypeAllOpcode);
        private static readonly ArrangeEnemyScriptCheck[] g_enemyDeathTypeAllTriggerRooms = Filter(g_scriptChecks, x => x.HasEnemyDeathTypeAllTrigger);
        private static readonly ArrangeEnemyScriptCheck[] g_objPosSetOffEnemyRooms = Filter(g_scriptChecks, x => x.HasObjPosSetOffOpcode);

        public byte EntityType { get; }
        public string Name { get; }
        public ArrangeEnemyCategory Category { get; }
        public ArrangeEnemyTraits Traits { get; }
        public bool HasModel { get; }
        public byte DefaultState { get; }
        public int HpTierCount { get; }
        public ArrangeEnemySeFamily SeFamily { get; }
        public ArrangeEnemyPool Pool { get; }
        public float DefaultElevationOffset { get; }
        public IReadOnlyList<byte> ChildDependencyTypes { get; }
        public string? ArcPath { get; }
        public string? SeArcPath { get; }

        public bool IsPlaceable => Category != ArrangeEnemyCategory.Internal && HasModel;
        public bool IsBoss => Category == ArrangeEnemyCategory.Boss;
        public bool IsInternal => Category == ArrangeEnemyCategory.Internal;
        public bool IsRandomizable => IsPlaceable && !IsBoss;
        public bool IsStandardRandomizable =>
            Category == ArrangeEnemyCategory.Zombie ||
            Category == ArrangeEnemyCategory.StandardCreature;
        public int SeBankId => (int)SeFamily;
        public int? PoolCapacity => Pool == ArrangeEnemyPool.None ? (int?)null : EnemyPoolCapacity;
        public bool SpawnsElevated => DefaultElevationOffset > 0f;
        public bool HasElevatedVanillaSpawns => (Traits & ArrangeEnemyTraits.ElevatedSpawn) != 0;

        private ArrangeEnemyInfo(
            byte entityType,
            ArrangeEnemyCategory category,
            ArrangeEnemyTraits traits,
            bool hasModel,
            byte defaultState,
            int hpTierCount,
            ArrangeEnemySeFamily seFamily,
            ArrangeEnemyPool pool,
            float defaultElevationOffset,
            byte[] childDependencyTypes,
            string? arcPath)
        {
            EntityType = entityType;
            Name = ArrangeEntityType.GetName(entityType) ?? $"Enemy 0x{entityType:X2}";
            Category = category;
            Traits = traits;
            HasModel = hasModel;
            DefaultState = defaultState;
            HpTierCount = hpTierCount;
            SeFamily = seFamily;
            Pool = pool;
            DefaultElevationOffset = defaultElevationOffset;
            ChildDependencyTypes = Array.AsReadOnly(childDependencyTypes);
            ArcPath = arcPath;
            SeArcPath = GetSeArcPath(seFamily);
        }

        public static IReadOnlyList<ArrangeEnemyInfo> All { get; } = Array.AsReadOnly(g_allEntries);
        public static IReadOnlyList<ArrangeEnemyInfo> Placeable { get; } = Array.AsReadOnly(g_placeableEntries);
        public static IReadOnlyList<ArrangeEnemyInfo> Randomizable { get; } = Array.AsReadOnly(g_randomizableEntries);
        public static IReadOnlyList<ArrangeEnemyInfo> StandardRandomizable { get; } = Array.AsReadOnly(g_standardRandomizableEntries);
        public static IReadOnlyList<ArrangeEnemyScriptCheck> ScriptChecks { get; } = Array.AsReadOnly(g_scriptChecks);
        public static IReadOnlyList<ArrangeEnemyScriptCheck> EnemyDeathTypeAllRooms { get; } = Array.AsReadOnly(g_enemyDeathTypeAllRooms);
        public static IReadOnlyList<ArrangeEnemyScriptCheck> EnemyDeathTypeAllTriggerRooms { get; } = Array.AsReadOnly(g_enemyDeathTypeAllTriggerRooms);
        public static IReadOnlyList<ArrangeEnemyScriptCheck> ObjPosSetOffEnemyRooms { get; } = Array.AsReadOnly(g_objPosSetOffEnemyRooms);

        public static ArrangeEnemyInfo? Find(byte entityType)
        {
            return g_byType.TryGetValue(entityType, out var info) ? info : null;
        }

        public static bool TryGet(byte entityType, out ArrangeEnemyInfo? info)
        {
            return g_byType.TryGetValue(entityType, out info);
        }

        public static ArrangeEnemyInfo Get(byte entityType)
        {
            return Find(entityType)
                ?? throw new ArgumentOutOfRangeException(nameof(entityType), $"Unknown enemy entity type 0x{entityType:X2}.");
        }

        public static byte GetDefaultState(byte entityType)
        {
            return Find(entityType)?.DefaultState ?? 0;
        }

        public static bool SharesSeFamily(byte enemyTypeA, byte enemyTypeB)
        {
            var a = Find(enemyTypeA);
            var b = Find(enemyTypeB);
            return a != null && b != null && a.SeFamily != ArrangeEnemySeFamily.None && a.SeFamily == b.SeFamily;
        }

        /// <summary>
        /// True when two enemies map to different non-empty sound banks, so spawning both in the same
        /// room causes the later spawn to evict the earlier family from SE slot 6.
        /// </summary>
        public static bool CausesSeBankEviction(byte enemyTypeA, byte enemyTypeB)
        {
            var a = Find(enemyTypeA);
            var b = Find(enemyTypeB);
            return a != null &&
                b != null &&
                a.SeFamily != ArrangeEnemySeFamily.None &&
                b.SeFamily != ArrangeEnemySeFamily.None &&
                a.SeFamily != b.SeFamily;
        }

        /// <summary>
        /// Gets all placeable enemy types that share the SE bank of <paramref name="enemyType"/>.
        /// </summary>
        public static IReadOnlyList<ArrangeEnemyInfo> GetSameSeFamily(byte enemyType)
        {
            var target = Find(enemyType);
            if (target == null || target.SeFamily == ArrangeEnemySeFamily.None)
                return Array.Empty<ArrangeEnemyInfo>();

            var result = new List<ArrangeEnemyInfo>();
            for (var i = 0; i < g_placeableEntries.Length; i++)
            {
                if (g_placeableEntries[i].SeFamily == target.SeFamily)
                    result.Add(g_placeableEntries[i]);
            }
            return result.ToArray();
        }

        public static bool HasScriptCheck(ushort roomId)
        {
            return HasScriptCheckForRoom(roomId, ArrangeEnemyScriptCheckKind.Any);
        }

        public static bool HasScriptCheck(
            ushort roomId,
            byte enemyType,
            byte subId = 0,
            ArrangeEnemyScriptCheckKind kinds = ArrangeEnemyScriptCheckKind.Any)
        {
            if (kinds == ArrangeEnemyScriptCheckKind.None)
                return false;

            for (var i = 0; i < g_scriptChecks.Length; i++)
            {
                var check = g_scriptChecks[i];
                if ((check.RoomId == roomId || check.CanonicalRoomId == roomId) && check.Matches(enemyType, subId, kinds))
                    return true;
            }
            return false;
        }

        public static IReadOnlyList<ArrangeEnemyScriptCheck> GetScriptChecks(
            ushort roomId,
            ArrangeEnemyScriptCheckKind kinds = ArrangeEnemyScriptCheckKind.Any)
        {
            if (kinds == ArrangeEnemyScriptCheckKind.None)
                return Array.Empty<ArrangeEnemyScriptCheck>();

            var matches = new List<ArrangeEnemyScriptCheck>();
            for (var i = 0; i < g_scriptChecks.Length; i++)
            {
                var check = g_scriptChecks[i];
                if ((check.RoomId == roomId || check.CanonicalRoomId == roomId) && (check.Kinds & kinds) != 0)
                    matches.Add(check);
            }
            return matches.Count == 0 ? Array.Empty<ArrangeEnemyScriptCheck>() : matches.ToArray();
        }

        public static bool HasEnemyDeathTypeAllCheck(ushort roomId)
        {
            return HasScriptCheckForRoom(roomId, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode);
        }

        public static bool HasEnemyDeathTypeAllCheck(ushort roomId, byte enemyType, byte subId = 0)
        {
            return HasScriptCheck(roomId, enemyType, subId, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode);
        }

        public static IReadOnlyList<ArrangeEnemyScriptCheck> GetEnemyDeathTypeAllChecks(ushort roomId)
        {
            return GetScriptChecks(roomId, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode);
        }

        private static bool HasScriptCheckForRoom(ushort roomId, ArrangeEnemyScriptCheckKind kinds)
        {
            if (kinds == ArrangeEnemyScriptCheckKind.None)
                return false;

            for (var i = 0; i < g_scriptChecks.Length; i++)
            {
                var check = g_scriptChecks[i];
                if ((check.RoomId == roomId || check.CanonicalRoomId == roomId) && (check.Kinds & kinds) != 0)
                    return true;
            }
            return false;
        }

        public override string ToString() => $"{Name} (0x{EntityType:X2}, {Category})";

        private static ArrangeEnemyInfo[] CreateEntries()
        {
            return new[]
            {
                // Zombies (15)
                Zombie(ArrangeEntityType.ZombieConductor),
                Zombie(ArrangeEntityType.ZombieConductorNoHat),
                Zombie(ArrangeEntityType.ZombieVestOneStrap),
                Zombie(ArrangeEntityType.ZombieEdward, ArrangeEnemyTraits.ScriptedInVanillaRoom),
                Zombie(ArrangeEntityType.ZombieTestSubject),
                Zombie(ArrangeEntityType.ZombieVestTwoStraps),
                Zombie(ArrangeEntityType.ZombieRippedSleeve),
                Zombie(ArrangeEntityType.ZombieJacketA),
                Zombie(ArrangeEntityType.ZombieJacketB),
                Zombie(ArrangeEntityType.ZombiePassengerSuit),
                Zombie(ArrangeEntityType.ZombiePassengerVest),
                Zombie(ArrangeEntityType.ZombieWorkerGreen),
                Zombie(ArrangeEntityType.ZombieWorkerHardhat),
                Zombie(ArrangeEntityType.ZombieResearcherMustache),
                Zombie(ArrangeEntityType.ZombieResearcherBald),

                // Standard creatures (4)
                Create(ArrangeEntityType.Cerberus, ArrangeEnemyCategory.StandardCreature, ArrangeEnemyTraits.None, true, 0, 1, ArrangeEnemySeFamily.Cerberus, ArrangeEnemyPool.Cerberus),
                Create(ArrangeEntityType.PlagueCrawler, ArrangeEnemyCategory.StandardCreature, ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.PlagueCrawler, ArrangeEnemyPool.PlagueCrawler),
                Create(ArrangeEntityType.Hunter, ArrangeEnemyCategory.StandardCreature, ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.Hunter, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.Eliminator, ArrangeEnemyCategory.StandardCreature, ArrangeEnemyTraits.None, true, 0, 4, ArrangeEnemySeFamily.Eliminator, ArrangeEnemyPool.None),

                // Special creatures (6)
                Create(ArrangeEntityType.Crow, ArrangeEnemyCategory.SpecialCreature, ArrangeEnemyTraits.ElevatedSpawn, true, 0, 1, ArrangeEnemySeFamily.Crow, ArrangeEnemyPool.Crow, DefaultCrowElevation),
                Create(ArrangeEntityType.Lurker, ArrangeEnemyCategory.SpecialCreature, ArrangeEnemyTraits.WaterBound | ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.Lurker, ArrangeEnemyPool.Lurker),
                Create(ArrangeEntityType.GiantSpider, ArrangeEnemyCategory.SpecialCreature, ArrangeEnemyTraits.ElevatedSpawn | ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.GiantSpider, ArrangeEnemyPool.GiantSpider),
                Create(ArrangeEntityType.Bat, ArrangeEnemyCategory.SpecialCreature, ArrangeEnemyTraits.ElevatedSpawn, true, 0, 1, ArrangeEnemySeFamily.Bat, ArrangeEnemyPool.None, DefaultBatElevation),
                Create(ArrangeEntityType.Leech, ArrangeEnemyCategory.SpecialCreature, ArrangeEnemyTraits.Swarm, true, 0, 1, ArrangeEnemySeFamily.Leech, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.MimicryMarcus, ArrangeEnemyCategory.SpecialCreature, ArrangeEnemyTraits.MiniBoss, true, 0, 2, ArrangeEnemySeFamily.MimicryMarcus, ArrangeEnemyPool.None, 0f,
                    new[] { ArrangeEntityType.MimicryLeech, ArrangeEntityType.MimicryCompanion, ArrangeEntityType.LeechCluster }),

                // Bosses (7)
                Create(ArrangeEntityType.Stinger, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.Stinger, ArrangeEnemyPool.Stinger),
                Create(ArrangeEntityType.ProtoTyrant, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.WideFootprint, true, 0, 2, ArrangeEnemySeFamily.ProtoTyrant, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.ProtoTyrant2, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.ProtoTyrant, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.Centurion, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.Centurion, ArrangeEnemyPool.None, 0f,
                    new[] { ArrangeEntityType.CaptiveRebecca }),
                Create(ArrangeEntityType.InfectedBat, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.ElevatedSpawn | ArrangeEnemyTraits.WideFootprint, true, 0, 1, ArrangeEnemySeFamily.Bat, ArrangeEnemyPool.None, DefaultInfectedBatElevation,
                    new[] { ArrangeEntityType.Bat }),
                Create(ArrangeEntityType.QueenLeech, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.WideFootprint, true, 0x01, 1, ArrangeEnemySeFamily.QueenLeech, ArrangeEnemyPool.None, 0f,
                    null, @"arc\game\em\em46\em4600.arc"),
                Create(ArrangeEntityType.QueenLeech2, ArrangeEnemyCategory.Boss, ArrangeEnemyTraits.WideFootprint, true, 0x00, 1, ArrangeEnemySeFamily.QueenLeech2, ArrangeEnemyPool.None, 0f,
                    null, @"arc\game\em\em47\em4700.arc"),

                // Internal / sub-unit classes (6)
                Create(ArrangeEntityType.CaptiveRebecca, ArrangeEnemyCategory.Internal, ArrangeEnemyTraits.None, false, 0, 1, ArrangeEnemySeFamily.None, ArrangeEnemyPool.None, 0f, null, null, hasArcPath: false),
                Create(ArrangeEntityType.CenturionHelper, ArrangeEnemyCategory.Internal, ArrangeEnemyTraits.None, false, 0, 4, ArrangeEnemySeFamily.None, ArrangeEnemyPool.None, 0f,
                    new[] { ArrangeEntityType.CaptiveRebecca }),
                Create(ArrangeEntityType.MimicryLeech, ArrangeEnemyCategory.Internal, ArrangeEnemyTraits.None, true, 0, 1, ArrangeEnemySeFamily.MimicryMarcus, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.SecondaryLeech, ArrangeEnemyCategory.Internal, ArrangeEnemyTraits.None, true, 0, 1, ArrangeEnemySeFamily.None, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.MimicryCompanion, ArrangeEnemyCategory.Internal, ArrangeEnemyTraits.None, true, 0, 2, ArrangeEnemySeFamily.MimicryMarcus, ArrangeEnemyPool.None),
                Create(ArrangeEntityType.LeechCluster, ArrangeEnemyCategory.Internal, ArrangeEnemyTraits.None, true, 0, 1, ArrangeEnemySeFamily.None, ArrangeEnemyPool.None),
            };
        }

        private static ArrangeEnemyInfo Zombie(byte entityType, ArrangeEnemyTraits traits = ArrangeEnemyTraits.None)
        {
            return Create(
                entityType,
                ArrangeEnemyCategory.Zombie,
                traits,
                hasModel: true,
                defaultState: 0,
                hpTierCount: 4,
                ArrangeEnemySeFamily.Zombie,
                ArrangeEnemyPool.Zombie);
        }

        private static ArrangeEnemyInfo Create(
            byte entityType,
            ArrangeEnemyCategory category,
            ArrangeEnemyTraits traits,
            bool hasModel,
            byte defaultState,
            int hpTierCount,
            ArrangeEnemySeFamily seFamily,
            ArrangeEnemyPool pool,
            float defaultElevationOffset = 0f,
            byte[]? childDependencyTypes = null,
            string? arcPath = null,
            bool hasArcPath = true)
        {
            var resolvedArcPath = !hasArcPath
                ? null
                : arcPath ?? $"arc\\game\\em\\em{entityType:x2}\\em{entityType:x2}.arc";
            return new ArrangeEnemyInfo(
                entityType,
                category,
                traits,
                hasModel,
                defaultState,
                hpTierCount,
                seFamily,
                pool,
                defaultElevationOffset,
                childDependencyTypes ?? Array.Empty<byte>(),
                resolvedArcPath);
        }

        private static Dictionary<byte, ArrangeEnemyInfo> CreateLookup(ArrangeEnemyInfo[] entries)
        {
            var map = new Dictionary<byte, ArrangeEnemyInfo>(entries.Length);
            for (var i = 0; i < entries.Length; i++)
                map.Add(entries[i].EntityType, entries[i]);
            return map;
        }

        private static T[] Filter<T>(T[] entries, Func<T, bool> predicate)
        {
            var list = new List<T>(entries.Length);
            for (var i = 0; i < entries.Length; i++)
            {
                if (predicate(entries[i]))
                    list.Add(entries[i]);
            }
            return list.ToArray();
        }

        private static string? GetSeArcPath(ArrangeEnemySeFamily seFamily)
        {
            switch (seFamily)
            {
                case ArrangeEnemySeFamily.Cerberus: return @"arc\sound\se\enemy\em2a.arc";
                case ArrangeEnemySeFamily.Crow: return @"arc\sound\se\enemy\em2b.arc";
                case ArrangeEnemySeFamily.PlagueCrawler: return @"arc\sound\se\enemy\em2c.arc";
                case ArrangeEnemySeFamily.Hunter: return @"arc\sound\se\enemy\em2f.arc";
                case ArrangeEnemySeFamily.Centurion: return @"arc\sound\se\enemy\em3a.arc";
                case ArrangeEnemySeFamily.Bat: return @"arc\sound\se\enemy\em3c.arc";
                case ArrangeEnemySeFamily.Zombie: return @"arc\sound\se\enemy\em10.arc";
                case ArrangeEnemySeFamily.Lurker: return @"arc\sound\se\enemy\em30.arc";
                case ArrangeEnemySeFamily.Stinger: return @"arc\sound\se\enemy\em31.arc";
                case ArrangeEnemySeFamily.GiantSpider: return @"arc\sound\se\enemy\em34.arc";
                case ArrangeEnemySeFamily.ProtoTyrant: return @"arc\sound\se\enemy\em37.arc";
                case ArrangeEnemySeFamily.Eliminator: return @"arc\sound\se\enemy\em39.arc";
                case ArrangeEnemySeFamily.Leech: return @"arc\sound\se\enemy\em40.arc";
                case ArrangeEnemySeFamily.MimicryMarcus: return @"arc\sound\se\enemy\em44.arc";
                case ArrangeEnemySeFamily.QueenLeech: return @"arc\sound\se\enemy\em46.arc";
                case ArrangeEnemySeFamily.QueenLeech2: return @"arc\sound\se\enemy\em47.arc";
                default: return null;
            }
        }

        private static ArrangeEnemyScriptCheck[] CreateScriptChecks()
        {
            return new[]
            {
                new ArrangeEnemyScriptCheck(7, "tr07", 7, new[] { ArrangeEntityType.ZombieEdward }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(9, "tr09", 9, new[] { ArrangeEntityType.Cerberus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(31, "tr1f", 7, new[] { ArrangeEntityType.ZombieEdward }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(40, "sh04", 40, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(41, "sh05", 41, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(55, "sh13", 55, new[] { ArrangeEntityType.Crow }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(58, "sh16", 58, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(59, "sh17", 59, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(63, "sh1b", 63, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(74, "sh26", 55, new[] { ArrangeEntityType.Crow }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(94, "dm08", 94, new byte[] { ArrangeEntityType.PlagueCrawler, 0x2D, 0x2E }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode, isBossProgression: false),
                new ArrangeEnemyScriptCheck(96, "dm0a", 96, new[] { ArrangeEntityType.Hunter }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger | ArrangeEnemyScriptCheckKind.ObjPosSetOffOpcode, isBossProgression: false),
                new ArrangeEnemyScriptCheck(100, "ch01", 100, new[] { ArrangeEntityType.InfectedBat }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode, isBossProgression: true),
                new ArrangeEnemyScriptCheck(110, "ch0b", 110, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(116, "ch11", 100, new[] { ArrangeEntityType.InfectedBat }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode, isBossProgression: true),
                new ArrangeEnemyScriptCheck(126, "ch1b", 110, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(130, "ch1f", 100, new[] { ArrangeEntityType.InfectedBat }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode, isBossProgression: true),
                new ArrangeEnemyScriptCheck(145, "pl04", 145, new[] { ArrangeEntityType.MimicryMarcus }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(160, "pl13", 160, new[] { ArrangeEntityType.ProtoTyrant2 }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: true),
                new ArrangeEnemyScriptCheck(161, "pl14", 161, new[] { ArrangeEntityType.PlagueCrawler }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
                new ArrangeEnemyScriptCheck(164, "pl17", 164, new[] { ArrangeEntityType.QueenLeech }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode | ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: true),
                new ArrangeEnemyScriptCheck(171, "pl1e", 161, new[] { ArrangeEntityType.PlagueCrawler }, 0, ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger, isBossProgression: false),
            };
        }
    }
}
