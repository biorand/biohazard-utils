using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// Entity types (<see cref="ArrangeEntry.EntityType"/>) found in the Resident Evil 0 HD placement
    /// tables. An enemy's entity type is its unit id, which also names its assets
    /// (<c>arc\game\em\em&lt;id&gt;</c>).
    /// </summary>
    public static class ArrangeEntityType
    {
        // Players
        public const byte Rebecca = 0x02;
        public const byte Billy = 0x05;

        // Zombies
        public const byte ZombieConductor = 0x10;
        public const byte ZombieConductorNoHat = 0x11;
        public const byte ZombieVestOneStrap = 0x12;
        public const byte ZombieEdward = 0x14;
        public const byte ZombieTestSubject = 0x15;
        public const byte ZombieVestTwoStraps = 0x16;
        public const byte ZombieRippedSleeve = 0x17;
        public const byte ZombieJacketA = 0x19;
        public const byte ZombieJacketB = 0x1A;
        public const byte ZombiePassengerSuit = 0x50;
        public const byte ZombiePassengerVest = 0x51;
        public const byte ZombieWorkerGreen = 0x5A;
        public const byte ZombieWorkerHardhat = 0x5B;
        public const byte ZombieResearcherMustache = 0x6A;
        public const byte ZombieResearcherBald = 0x6B;

        // Creatures
        public const byte Cerberus = 0x2A;
        public const byte Crow = 0x2B;
        public const byte PlagueCrawler = 0x2C;
        public const byte Hunter = 0x2F;
        public const byte Lurker = 0x30;
        public const byte GiantSpider = 0x34;
        public const byte Bat = 0x35;
        public const byte Eliminator = 0x39;
        public const byte Leech = 0x40;
        public const byte MimicryMarcus = 0x43;

        // Bosses
        public const byte Stinger = 0x31;
        public const byte ProtoTyrant = 0x37;
        public const byte ProtoTyrant2 = 0x38;
        public const byte Centurion = 0x3A;
        public const byte InfectedBat = 0x3C;
        public const byte QueenLeech = 0x46;
        public const byte QueenLeech2 = 0x47;

        // Internal / parent-spawned sub-unit classes (never placed directly in .loc2)
        /// <summary>
        /// Captive Rebecca spawned dynamically by Centurion (<see cref="Centurion"/>).
        /// </summary>
        public const byte CaptiveRebecca = 0x3B;

        /// <summary>
        /// Centurion sub-class / motion helper. <c>em3e.arc</c> has no <c>.mod</c> model; never spawn standalone.
        /// </summary>
        public const byte CenturionHelper = 0x3E;

        /// <summary>
        /// Leech unit spawned dynamically by Mimicry Marcus (<see cref="MimicryMarcus"/>).
        /// </summary>
        public const byte MimicryLeech = 0x41;

        /// <summary>
        /// Secondary leech sub-unit (not placed in <c>loctbl</c>).
        /// </summary>
        public const byte SecondaryLeech = 0x42;

        /// <summary>
        /// Companion / disguise body spawned dynamically by Mimicry Marcus (<see cref="MimicryMarcus"/>).
        /// </summary>
        public const byte MimicryCompanion = 0x44;

        /// <summary>
        /// Small leech cluster spawned dynamically by Mimicry Marcus (<see cref="MimicryMarcus"/>).
        /// </summary>
        public const byte LeechCluster = 0x45;

        // Other
        /// <summary>
        /// Fixed room objects such as typewriters and obstacles, only in the <c>locfix</c> tables (and one in <c>loctbl0400</c>).
        /// </summary>
        public const byte Obstacle = 0x70;

        /// <summary>
        /// A floor pickup. <see cref="ArrangeEntry.ItemId"/> and <see cref="ArrangeEntry.Amount"/> say what it gives.
        /// </summary>
        public const byte Item = 0x71;

        /// <summary>
        /// Marks the spot where a room script hands out an item, e.g. the key on a corpse; the sub type
        /// is the item id. The game does not spawn these records, so changing one does not change
        /// what the script gives.
        /// </summary>
        public const byte ScriptItem = 0x78;

        /// <summary>
        /// The 32 enemy types that appear in the shipped placement tables.
        /// </summary>
        public static IReadOnlyList<byte> Enemies { get; } = new byte[]
        {
            ZombieConductor, ZombieConductorNoHat, ZombieVestOneStrap, ZombieEdward, ZombieTestSubject,
            ZombieVestTwoStraps, ZombieRippedSleeve, ZombieJacketA, ZombieJacketB, ZombiePassengerSuit,
            ZombiePassengerVest, ZombieWorkerGreen, ZombieWorkerHardhat, ZombieResearcherMustache,
            ZombieResearcherBald,
            Cerberus, Crow, PlagueCrawler, Hunter, Lurker, GiantSpider, Bat, Eliminator, Leech, MimicryMarcus,
            Stinger, ProtoTyrant, ProtoTyrant2, Centurion, InfectedBat, QueenLeech, QueenLeech2,
        };

        /// <summary>
        /// The 6 internal or parent-spawned enemy classes that must never be placed directly in <c>.loc2</c>.
        /// </summary>
        public static IReadOnlyList<byte> InternalEnemies { get; } = new byte[]
        {
            CaptiveRebecca, CenturionHelper, MimicryLeech, SecondaryLeech, MimicryCompanion, LeechCluster,
        };

        /// <summary>
        /// True for one of the <see cref="Enemies"/>.
        /// </summary>
        public static bool IsEnemy(byte entityType) => IsZombie(entityType) || IsCreature(entityType) || IsBoss(entityType);

        /// <summary>
        /// True for one of the <see cref="InternalEnemies"/>.
        /// </summary>
        public static bool IsInternalEnemy(byte entityType)
        {
            switch (entityType)
            {
                case CaptiveRebecca:
                case CenturionHelper:
                case MimicryLeech:
                case SecondaryLeech:
                case MimicryCompanion:
                case LeechCluster:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsCreature(byte entityType)
        {
            switch (entityType)
            {
                case Cerberus:
                case Crow:
                case PlagueCrawler:
                case Hunter:
                case Lurker:
                case GiantSpider:
                case Bat:
                case Eliminator:
                case Leech:
                case MimicryMarcus:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsBoss(byte entityType)
        {
            switch (entityType)
            {
                case Stinger:
                case ProtoTyrant:
                case ProtoTyrant2:
                case Centurion:
                case InfectedBat:
                case QueenLeech:
                case QueenLeech2:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsZombie(byte entityType)
        {
            switch (entityType)
            {
                case ZombieConductor:
                case ZombieConductorNoHat:
                case ZombieVestOneStrap:
                case ZombieEdward:
                case ZombieTestSubject:
                case ZombieVestTwoStraps:
                case ZombieRippedSleeve:
                case ZombieJacketA:
                case ZombieJacketB:
                case ZombiePassengerSuit:
                case ZombiePassengerVest:
                case ZombieWorkerGreen:
                case ZombieWorkerHardhat:
                case ZombieResearcherMustache:
                case ZombieResearcherBald:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Gets the name of a known entity type, or null.
        /// </summary>
        public static string? GetName(byte entityType)
        {
            switch (entityType)
            {
                case Rebecca: return "Rebecca";
                case Billy: return "Billy";
                case ZombieConductor: return "Zombie (conductor)";
                case ZombieConductorNoHat: return "Zombie (conductor, no hat)";
                case ZombieVestOneStrap: return "Zombie (vest, one strap)";
                case ZombieEdward: return "Zombie (Edward)";
                case ZombieTestSubject: return "Zombie (test subject)";
                case ZombieVestTwoStraps: return "Zombie (vest, two straps)";
                case ZombieRippedSleeve: return "Zombie (ripped sleeve)";
                case ZombieJacketA: return "Zombie (jacket A)";
                case ZombieJacketB: return "Zombie (jacket B)";
                case ZombiePassengerSuit: return "Zombie (passenger, suit)";
                case ZombiePassengerVest: return "Zombie (passenger, vest)";
                case ZombieWorkerGreen: return "Zombie (worker, green)";
                case ZombieWorkerHardhat: return "Zombie (worker, hardhat)";
                case ZombieResearcherMustache: return "Zombie (researcher, mustache)";
                case ZombieResearcherBald: return "Zombie (researcher, bald)";
                case Cerberus: return "Cerberus";
                case Crow: return "Crow";
                case PlagueCrawler: return "Plague Crawler";
                case Hunter: return "Hunter";
                case Lurker: return "Lurker";
                case GiantSpider: return "Giant Spider";
                case Bat: return "Bat";
                case Eliminator: return "Eliminator";
                case Leech: return "Leech";
                case MimicryMarcus: return "Mimicry Marcus";
                case Stinger: return "Stinger";
                case ProtoTyrant: return "Proto Tyrant";
                case ProtoTyrant2: return "Proto Tyrant (second fight)";
                case Centurion: return "Centurion";
                case InfectedBat: return "Infected Bat";
                case QueenLeech: return "Queen Leech";
                case QueenLeech2: return "Queen Leech (second form)";
                case CaptiveRebecca: return "Captive Rebecca";
                case CenturionHelper: return "Centurion (motion helper)";
                case MimicryLeech: return "Leech (Mimicry Marcus)";
                case SecondaryLeech: return "Leech (secondary)";
                case MimicryCompanion: return "Mimicry Marcus (companion)";
                case LeechCluster: return "Leech cluster";
                case Obstacle: return "Obstacle";
                case Item: return "Item";
                case ScriptItem: return "Script item";
                default: return null;
            }
        }
    }
}
