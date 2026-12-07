using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// Where the Resident Evil 0 HD placement tables are. All of them are <see cref="ArrangeFile"/>
    /// entries of <see cref="ArcPath"/>.
    /// </summary>
    public static class LocTbl
    {
        /// <summary>
        /// The archive with every placement table, relative to <c>nativePC</c>.
        /// </summary>
        public const string ArcPath = @"arc\arrange\loctbl.arc";

        public const string Easy = @"arrange\loctbl0000";
        public const string Normal = @"arrange\loctbl0100";
        public const string Hard = @"arrange\loctbl0200";

        /// <summary>
        /// All three main story difficulty tables (<see cref="Easy"/>, <see cref="Normal"/>, <see cref="Hard"/>).
        /// Shipped campaign enemy placements are identical across all three, so enemy edits should patch all three.
        /// </summary>
        public static IReadOnlyList<string> Campaign { get; } = new[] { Easy, Normal, Hard };

        /// <summary>
        /// Fixed obstacles, loaded next to the table of every story and Leech Hunter mode.
        /// </summary>
        public const string Obstacles = @"arrange\locfix00";

        /// <summary>
        /// Leech Hunter picks one of five tables at random.
        /// </summary>
        public const int LeechHunterVariantCount = 5;

        /// <summary>
        /// Gets the path of a Leech Hunter table (<c>arrange\loctbl0300</c> to <c>arrange\loctbl0304</c>).
        /// </summary>
        public static string GetLeechHunter(int variant)
        {
            if (variant < 0 || variant >= LeechHunterVariantCount)
                throw new System.ArgumentOutOfRangeException(nameof(variant));
            return $@"arrange\loctbl030{variant}";
        }

        /// <summary>
        /// Gets the path of an entry including its extension, as used by
        /// <see cref="Arc.ArcFile.GetFileData(string)"/>.
        /// </summary>
        public static string WithExtension(string path) => path + ".loc2";
    }
}
