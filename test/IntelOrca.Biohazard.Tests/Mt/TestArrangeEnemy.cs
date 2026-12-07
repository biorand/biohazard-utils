using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Arrange;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArrangeEnemy
    {
        [Fact]
        public void TypedEnemyAccessors_ReadAndWrite()
        {
            var builder = new ArrangeBuilderEntry();
            builder.EntityType = ArrangeEntityType.ZombiePassengerVest;
            builder.EnemySubId = 0x02;
            builder.EnemyFlag = 0x23;
            builder.ActFlag = 0x07;
            builder.DisplayFlag = 0x11;
            builder.EnemyState = 0x86;
            builder.EnemyHpTier = 0x0103;
            builder.Position = new Vector3(490, 0, 341);
            builder.Rotation = new Vector3(0, -1.5f, 0);

            Assert.True(builder.IsEnemy);
            Assert.Equal(ArrangeEntityType.ZombiePassengerVest, builder.EntityType);
            Assert.Equal(0x02, builder.SubType);
            Assert.Equal(0x02, builder.EnemySubId);
            Assert.Equal(0x23, builder.Flag);
            Assert.Equal(0x23, builder.EnemyFlag);
            Assert.Equal(0x07, builder.Param3);
            Assert.Equal(0x07, builder.ActFlag);
            Assert.Equal(0x11, builder.Param4);
            Assert.Equal(0x11, builder.DisplayFlag);
            Assert.Equal(0x86, builder.Param5);
            Assert.Equal(0x86, builder.EnemyState);
            Assert.Equal(0x0103, builder.Amount);
            Assert.Equal(0x0103, builder.EnemyParam);
            Assert.Equal(0x0103, builder.EnemyHpTier);

            builder.EnemyParam = 2;
            Assert.Equal(2, builder.EnemyHpTier);
            Assert.Equal(2, builder.Amount);

            var fileBuilder = new ArrangeFile.Builder();
            fileBuilder.GetOrAddRoom(7).Entries.Add(builder);
            var entry = fileBuilder.ToArrangeFile().GetEntries(7).Single();

            Assert.Equal(ArrangeEntityType.ZombiePassengerVest, entry.EntityType);
            Assert.Equal(0x02, entry.EnemySubId);
            Assert.Equal(0x23, entry.EnemyFlag);
            Assert.Equal(0x07, entry.ActFlag);
            Assert.Equal(0x11, entry.DisplayFlag);
            Assert.Equal(0x86, entry.EnemyState);
            Assert.Equal(2, entry.EnemyParam);
            Assert.Equal(2, entry.EnemyHpTier);
            Assert.Equal(new byte[] { 0x51, 0x02, 0x23, 0x07, 0x11, 0x86, 0x02, 0x00 }, entry.Data.Slice(0, 8).ToArray());
        }

        [Fact]
        public void CreateEnemy_UsesSafeDefaultsAndValidates()
        {
            var cerberus = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.Cerberus,
                new Vector3(10, 0, 20),
                new Vector3(0, 1.5f, 0),
                enemyFlag: 4,
                actFlag: 5,
                displayFlag: 6);

            Assert.True(cerberus.IsEnemy);
            Assert.Equal(ArrangeEntityType.Cerberus, cerberus.EntityType);
            Assert.Equal(0, cerberus.EnemySubId);
            Assert.Equal(4, cerberus.EnemyFlag);
            Assert.Equal(5, cerberus.ActFlag);
            Assert.Equal(6, cerberus.DisplayFlag);
            Assert.Equal(0x00, cerberus.EnemyState);
            Assert.Equal(0, cerberus.EnemyParam);
            Assert.Equal(new Vector3(10, 0, 20), cerberus.Position);
            Assert.Equal(new Vector3(0, 1.5f, 0), cerberus.Rotation);

            var queen = ArrangeBuilderEntry.CreateEnemy(ArrangeEntityType.QueenLeech, Vector3.Zero, Vector3.Zero);
            Assert.Equal(0x01, queen.EnemyState);
            Assert.Equal(0, queen.EnemyParam);

            var custom = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieConductor,
                Vector3.Zero,
                Vector3.Zero,
                enemyState: 0x80,
                enemyParam: 3,
                enemySubId: 1);
            Assert.Equal(0x80, custom.EnemyState);
            Assert.Equal(3, custom.EnemyHpTier);
            Assert.Equal(1, custom.EnemySubId);

            foreach (var invalid in new byte[]
            {
                ArrangeEntityType.CenturionHelper,
                ArrangeEntityType.CaptiveRebecca,
                ArrangeEntityType.MimicryLeech,
                ArrangeEntityType.SecondaryLeech,
                ArrangeEntityType.MimicryCompanion,
                ArrangeEntityType.LeechCluster,
                ArrangeEntityType.Item,
                ArrangeEntityType.Rebecca,
                0x00,
                0xEE,
            })
            {
                Assert.Throws<ArgumentException>(() => ArrangeBuilderEntry.CreateEnemy(invalid, Vector3.Zero, Vector3.Zero));
            }
        }

        [Fact]
        public void SetEnemyType_CrossFamily_ResetsStateAndParam_PreservesFlagsAndTransform()
        {
            var entry = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieConductor,
                new Vector3(1162f, -0.0f, 218f),
                new Vector3(0f, -1.5f, 0f),
                enemyFlag: 3,
                actFlag: 7,
                displayFlag: 9,
                enemyState: 0x80,
                enemyParam: 1,
                enemySubId: 0);

            var before = entry.Data.ToArray();
            // Verify -0.0f bit pattern (sign bit set) is present before swap
            Assert.Equal(0x80000000u, BinaryPrimitives.ReadUInt32LittleEndian(before.AsSpan(0x0C)));

            entry.SetEnemyType(ArrangeEntityType.Cerberus);

            Assert.Equal(ArrangeEntityType.Cerberus, entry.EntityType);
            Assert.Equal(0, entry.EnemySubId);
            Assert.Equal(0x00, entry.EnemyState);
            Assert.Equal(0, entry.EnemyParam);
            Assert.Equal(3, entry.EnemyFlag);
            Assert.Equal(7, entry.ActFlag);
            Assert.Equal(9, entry.DisplayFlag);
            Assert.Equal(new Vector3(1162f, -0.0f, 218f), entry.Position);
            Assert.Equal(new Vector3(0f, -1.5f, 0f), entry.Rotation);

            var after = entry.Data.ToArray();
            // -0.0f bit pattern in Y is untouched
            Assert.Equal(0x80000000u, BinaryPrimitives.ReadUInt32LittleEndian(after.AsSpan(0x0C)));

            var changed = Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).ToArray();
            Assert.Equal(new[] { 0, 5, 6 }, changed);
        }

        [Fact]
        public void SetEnemyType_QueenLeech_SetsStateOne()
        {
            var entry = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieVestTwoStraps,
                new Vector3(443f, 0f, 428f),
                Vector3.Zero,
                enemyState: 0x85,
                enemyParam: 2);

            entry.SetEnemyType(ArrangeEntityType.QueenLeech);
            Assert.Equal(ArrangeEntityType.QueenLeech, entry.EntityType);
            Assert.Equal(0x01, entry.EnemyState);
            Assert.Equal(0, entry.EnemyParam);

            entry.SetEnemyType(ArrangeEntityType.Cerberus);
            Assert.Equal(ArrangeEntityType.Cerberus, entry.EntityType);
            Assert.Equal(0x00, entry.EnemyState);
            Assert.Equal(0, entry.EnemyParam);
        }

        [Fact]
        public void SetEnemyType_ClampsEnemyParamAndSupportsPreserveState()
        {
            // Zombie -> Zombie (HpTierCount == 4) preserves tier 3 and resets state by default
            var zombie = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieConductor,
                new Vector3(100f, 0f, 200f),
                Vector3.Zero,
                enemyState: 0x80,
                enemyParam: 3);
            var before = zombie.Data.ToArray();
            zombie.SetEnemyType(ArrangeEntityType.ZombieVestTwoStraps);
            Assert.Equal(ArrangeEntityType.ZombieVestTwoStraps, zombie.EntityType);
            Assert.Equal(0x00, zombie.EnemyState);
            Assert.Equal(3, zombie.EnemyParam);
            Assert.Equal(new[] { 0, 5 }, Enumerable.Range(0, before.Length).Where(i => before[i] != zombie.Data[i]).ToArray());

            // preserveState: true keeps zombie pose byte and valid HP tier untouched
            var zombiePreserve = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieConductor,
                new Vector3(100f, 0f, 200f),
                Vector3.Zero,
                enemyState: 0x80,
                enemyParam: 3);
            var beforePreserve = zombiePreserve.Data.ToArray();
            zombiePreserve.SetEnemyType(ArrangeEntityType.ZombieVestTwoStraps, preserveState: true);
            Assert.Equal(ArrangeEntityType.ZombieVestTwoStraps, zombiePreserve.EntityType);
            Assert.Equal(0x80, zombiePreserve.EnemyState);
            Assert.Equal(3, zombiePreserve.EnemyParam);
            Assert.Equal(new[] { 0 }, Enumerable.Range(0, beforePreserve.Length).Where(i => beforePreserve[i] != zombiePreserve.Data[i]).ToArray());

            // Zombie tier 3 -> MimicryMarcus (HpTierCount == 2) resets out-of-range tier to 0
            var toMarcusHigh = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombiePassengerSuit,
                Vector3.Zero,
                Vector3.Zero,
                enemyParam: 3);
            toMarcusHigh.SetEnemyType(ArrangeEntityType.MimicryMarcus);
            Assert.Equal(0, toMarcusHigh.EnemyParam);

            // Zombie tier 1 -> MimicryMarcus (HpTierCount == 2) preserves valid tier 1
            var toMarcusValid = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombiePassengerSuit,
                Vector3.Zero,
                Vector3.Zero,
                enemyParam: 1);
            toMarcusValid.SetEnemyType(ArrangeEntityType.MimicryMarcus);
            Assert.Equal(1, toMarcusValid.EnemyParam);

            // Zombie tier 2 -> Eliminator (HpTierCount == 4) preserves valid tier 2
            var toEliminator = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieVestOneStrap,
                Vector3.Zero,
                Vector3.Zero,
                enemyParam: 2);
            toEliminator.SetEnemyType(ArrangeEntityType.Eliminator);
            Assert.Equal(2, toEliminator.EnemyParam);

            // Zombie tier 1 -> Cerberus (HpTierCount == 1) resets out-of-range tier to 0
            var toCerberus = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieConductor,
                Vector3.Zero,
                Vector3.Zero,
                enemyParam: 1);
            toCerberus.SetEnemyType(ArrangeEntityType.Cerberus);
            Assert.Equal(0, toCerberus.EnemyParam);
        }

        [Fact]
        public void SetEnemyType_ElevationAdjustments()
        {
            // Elevated GiantSpider -> ground zombie without floorY leaves Y unchanged (never guesses Y = 0)
            var ceilingSpiderNoFloor = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.GiantSpider,
                new Vector3(927f, 295f, 1145f),
                Vector3.Zero,
                enemyState: 0x10);
            ceilingSpiderNoFloor.SetEnemyType(ArrangeEntityType.ZombieVestTwoStraps);
            Assert.Equal(295f, ceilingSpiderNoFloor.Position.Y);
            Assert.Equal(0x00, ceilingSpiderNoFloor.EnemyState);

            // Ceiling GiantSpider -> ground zombie with explicit floorY moves Y to floorY
            var ceilingSpiderWithFloor = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.GiantSpider,
                new Vector3(927f, 295f, 1145f),
                Vector3.Zero,
                enemyState: 0x10);
            ceilingSpiderWithFloor.SetEnemyType(ArrangeEntityType.ZombieVestTwoStraps, floorY: 0f);
            Assert.Equal(0f, ceilingSpiderWithFloor.Position.Y);
            Assert.Equal(0x00, ceilingSpiderWithFloor.EnemyState);

            // Wall GiantSpider -> Hunter with explicit floorY uses floorY
            var wallSpider = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.GiantSpider,
                new Vector3(503f, 180f, 339f),
                Vector3.Zero,
                enemyState: 0x20);
            wallSpider.SetEnemyType(ArrangeEntityType.Hunter, floorY: 25f);
            Assert.Equal(25f, wallSpider.Position.Y);
            Assert.Equal(0x00, wallSpider.EnemyState);

            // Perched Crow -> ground enemy without floorY leaves Y unchanged (e.g. sh09 roof at Y = 785)
            var crowNoFloor = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.Crow,
                new Vector3(712f, 785f, 575f),
                Vector3.Zero,
                enemyState: 0x06);
            crowNoFloor.SetEnemyType(ArrangeEntityType.Cerberus);
            Assert.Equal(785f, crowNoFloor.Position.Y);

            // Perched Crow -> ground enemy with explicit sh09 roof floorY = 700
            var crowRoofFloor = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.Crow,
                new Vector3(712f, 785f, 575f),
                Vector3.Zero,
                enemyState: 0x06);
            crowRoofFloor.SetEnemyType(ArrangeEntityType.Cerberus, floorY: 700f);
            Assert.Equal(700f, crowRoofFloor.Position.Y);

            // Flying Bat -> ground zombie without floorY leaves Y unchanged; with floorY sets floor
            var bat = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.Bat,
                new Vector3(1035f, 432f, 2261f),
                Vector3.Zero);
            bat.SetEnemyType(ArrangeEntityType.ZombieJacketA);
            Assert.Equal(432f, bat.Position.Y);

            // Ground zombie -> Crow lifts by DefaultCrowElevation
            var groundZombie = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.ZombieConductor,
                new Vector3(252f, 0f, 188f),
                Vector3.Zero,
                enemyState: 0x80,
                enemyParam: 1);
            groundZombie.SetEnemyType(ArrangeEntityType.Crow);
            Assert.Equal(ArrangeEnemyInfo.DefaultCrowElevation, groundZombie.Position.Y);
            Assert.Equal(0x00, groundZombie.EnemyState);
            Assert.Equal(0, groundZombie.EnemyParam);

            // Elevated ground floor (Y=300) -> Bat lifts to floor + DefaultBatElevation (500)
            var upperFloorCrawler = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.PlagueCrawler,
                new Vector3(820f, 300f, 809f),
                Vector3.Zero,
                enemyState: 0x04);
            upperFloorCrawler.SetEnemyType(ArrangeEntityType.Bat);
            Assert.Equal(300f + ArrangeEnemyInfo.DefaultBatElevation, upperFloorCrawler.Position.Y);

            // Elevated ground floor (Y=300) -> GiantSpider keeps floor Y (0 default offset) and resets state
            var upperFloorSpider = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.PlagueCrawler,
                new Vector3(820f, 300f, 809f),
                Vector3.Zero,
                enemyState: 0x04);
            upperFloorSpider.SetEnemyType(ArrangeEntityType.GiantSpider);
            Assert.Equal(300f, upperFloorSpider.Position.Y);
            Assert.Equal(0x00, upperFloorSpider.EnemyState);

            // Elevated Spider -> Bat without floorY leaves Y unchanged; with floorY uses floorY + offset
            var spiderToBatNoFloor = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.GiantSpider,
                new Vector3(927f, 295f, 1145f),
                Vector3.Zero,
                enemyState: 0x10);
            spiderToBatNoFloor.SetEnemyType(ArrangeEntityType.Bat);
            Assert.Equal(295f, spiderToBatNoFloor.Position.Y);

            spiderToBatNoFloor.SetEnemyType(ArrangeEntityType.Bat, floorY: 0f);
            Assert.Equal(ArrangeEnemyInfo.DefaultBatElevation, spiderToBatNoFloor.Position.Y);

            // Airborne Crow -> Airborne Bat preserves existing elevated Y unless floorY is specified
            var crowToBat = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.Crow,
                new Vector3(625f, 180f, 617f),
                Vector3.Zero,
                enemyState: 0x03);
            crowToBat.SetEnemyType(ArrangeEntityType.Bat);
            Assert.Equal(180f, crowToBat.Position.Y);

            crowToBat.SetEnemyType(ArrangeEntityType.Bat, floorY: 50f);
            Assert.Equal(50f + ArrangeEnemyInfo.DefaultBatElevation, crowToBat.Position.Y);

            // Ground -> Ground on elevated platform preserves Y=600
            var sh1dCrawler = ArrangeBuilderEntry.CreateEnemy(
                ArrangeEntityType.PlagueCrawler,
                new Vector3(1342f, 600f, 1250f),
                Vector3.Zero,
                enemyState: 0x03);
            sh1dCrawler.SetEnemyType(ArrangeEntityType.Hunter);
            Assert.Equal(600f, sh1dCrawler.Position.Y);
        }

        [Fact]
        public void SetEnemyType_RejectsInvalidTargetsAndNonEnemyEntries()
        {
            var enemy = ArrangeBuilderEntry.CreateEnemy(ArrangeEntityType.ZombieConductor, Vector3.Zero, Vector3.Zero);
            foreach (var invalid in new byte[]
            {
                ArrangeEntityType.CenturionHelper,
                ArrangeEntityType.CaptiveRebecca,
                ArrangeEntityType.MimicryLeech,
                ArrangeEntityType.SecondaryLeech,
                ArrangeEntityType.MimicryCompanion,
                ArrangeEntityType.LeechCluster,
                ArrangeEntityType.Item,
                ArrangeEntityType.Obstacle,
                ArrangeEntityType.ScriptItem,
                ArrangeEntityType.Rebecca,
                ArrangeEntityType.Billy,
                0x00,
                0xEE,
            })
            {
                Assert.Throws<ArgumentException>(() => enemy.SetEnemyType(invalid));
            }

            var item = ArrangeBuilderEntry.CreateItem(32, 15, Vector3.Zero, Vector3.Zero);
            Assert.Throws<InvalidOperationException>(() => item.SetEnemyType(ArrangeEntityType.Cerberus));

            var player = new ArrangeBuilderEntry { EntityType = ArrangeEntityType.Rebecca };
            Assert.Throws<InvalidOperationException>(() => player.SetEnemyType(ArrangeEntityType.Cerberus));
        }

        [Fact]
        public void EnemyInfo_CatalogAndMetadata()
        {
            Assert.Equal(38, ArrangeEnemyInfo.All.Count);
            Assert.Equal(32, ArrangeEnemyInfo.Placeable.Count);
            Assert.Equal(25, ArrangeEnemyInfo.Randomizable.Count);
            Assert.Equal(19, ArrangeEnemyInfo.StandardRandomizable.Count);
            Assert.Equal(7, ArrangeEnemyInfo.All.Count(x => x.IsBoss));
            Assert.Equal(6, ArrangeEnemyInfo.All.Count(x => x.IsInternal));
            Assert.Equal(38, ArrangeEnemyInfo.All.Select(x => x.EntityType).Distinct().Count());

            Assert.Equal(
                ArrangeEntityType.Enemies.OrderBy(x => x),
                ArrangeEnemyInfo.Placeable.Select(x => x.EntityType).OrderBy(x => x));

            foreach (var id in ArrangeEntityType.InternalEnemies)
            {
                Assert.True(ArrangeEntityType.IsInternalEnemy(id));
                Assert.False(ArrangeEntityType.IsEnemy(id));
                Assert.NotNull(ArrangeEntityType.GetName(id));
                var info = ArrangeEnemyInfo.Get(id);
                Assert.True(info.IsInternal);
                Assert.False(info.IsPlaceable);
                Assert.False(info.IsRandomizable);
            }
            Assert.False(ArrangeEntityType.IsInternalEnemy(ArrangeEntityType.ZombieConductor));

            // 0x3E has no model and must never be placeable
            var helper3e = ArrangeEnemyInfo.Get(ArrangeEntityType.CenturionHelper);
            Assert.False(helper3e.HasModel);
            Assert.False(helper3e.IsPlaceable);
            Assert.False(helper3e.IsRandomizable);
            Assert.Equal(@"arc\game\em\em3e\em3e.arc", helper3e.ArcPath);

            // SE family grouping & slot-6 eviction rules
            Assert.True(ArrangeEnemyInfo.SharesSeFamily(ArrangeEntityType.ZombieConductor, ArrangeEntityType.ZombieResearcherBald));
            Assert.False(ArrangeEnemyInfo.CausesSeBankEviction(ArrangeEntityType.ZombieConductor, ArrangeEntityType.ZombieResearcherBald));
            Assert.True(ArrangeEnemyInfo.CausesSeBankEviction(ArrangeEntityType.ZombieConductor, ArrangeEntityType.Cerberus));
            Assert.True(ArrangeEnemyInfo.SharesSeFamily(ArrangeEntityType.Bat, ArrangeEntityType.InfectedBat));
            Assert.True(ArrangeEnemyInfo.SharesSeFamily(ArrangeEntityType.ProtoTyrant, ArrangeEntityType.ProtoTyrant2));
            Assert.False(ArrangeEnemyInfo.CausesSeBankEviction(ArrangeEntityType.ZombieConductor, ArrangeEntityType.CenturionHelper));
            Assert.Equal(15, ArrangeEnemyInfo.GetSameSeFamily(ArrangeEntityType.ZombieConductor).Count);
            Assert.Equal(2, ArrangeEnemyInfo.GetSameSeFamily(ArrangeEntityType.Bat).Count);
            Assert.Empty(ArrangeEnemyInfo.GetSameSeFamily(ArrangeEntityType.CenturionHelper));
            Assert.Empty(ArrangeEnemyInfo.GetSameSeFamily(0xEE));

            // 7 sEnemy 20-slot pools vs unpooled enemies
            var pooled = ArrangeEnemyInfo.Placeable.Where(x => x.Pool != ArrangeEnemyPool.None).ToArray();
            Assert.Equal(7, pooled.Select(x => x.Pool).Distinct().Count());
            Assert.All(pooled, x => Assert.Equal(20, x.PoolCapacity));
            Assert.Null(ArrangeEnemyInfo.Get(ArrangeEntityType.Leech).PoolCapacity);
            Assert.Null(ArrangeEnemyInfo.Get(ArrangeEntityType.Hunter).PoolCapacity);
            Assert.Null(ArrangeEnemyInfo.Get(ArrangeEntityType.Eliminator).PoolCapacity);
            Assert.Null(ArrangeEnemyInfo.Get(ArrangeEntityType.MimicryMarcus).PoolCapacity);

            // Child dependencies
            Assert.Equal(new[] { ArrangeEntityType.CaptiveRebecca }, ArrangeEnemyInfo.Get(ArrangeEntityType.Centurion).ChildDependencyTypes);
            Assert.Equal(new[] { ArrangeEntityType.Bat }, ArrangeEnemyInfo.Get(ArrangeEntityType.InfectedBat).ChildDependencyTypes);
            Assert.Equal(
                new[] { ArrangeEntityType.MimicryLeech, ArrangeEntityType.MimicryCompanion, ArrangeEntityType.LeechCluster },
                ArrangeEnemyInfo.Get(ArrangeEntityType.MimicryMarcus).ChildDependencyTypes);
            Assert.Empty(ArrangeEnemyInfo.Get(ArrangeEntityType.ZombieConductor).ChildDependencyTypes);

            // HP tier counts from Enemy_Life_tbl
            Assert.Equal(4, ArrangeEnemyInfo.Get(ArrangeEntityType.ZombieConductor).HpTierCount);
            Assert.Equal(4, ArrangeEnemyInfo.Get(ArrangeEntityType.Eliminator).HpTierCount);
            Assert.Equal(2, ArrangeEnemyInfo.Get(ArrangeEntityType.ProtoTyrant).HpTierCount);
            Assert.Equal(1, ArrangeEnemyInfo.Get(ArrangeEntityType.ProtoTyrant2).HpTierCount);
            Assert.Equal(2, ArrangeEnemyInfo.Get(ArrangeEntityType.MimicryMarcus).HpTierCount);
            Assert.Equal(1, ArrangeEnemyInfo.Get(ArrangeEntityType.Cerberus).HpTierCount);

            // Queen Leech 1 state default
            Assert.Equal(0x01, ArrangeEnemyInfo.GetDefaultState(ArrangeEntityType.QueenLeech));
            Assert.Equal(0x00, ArrangeEnemyInfo.GetDefaultState(ArrangeEntityType.QueenLeech2));
            Assert.Equal(0x00, ArrangeEnemyInfo.GetDefaultState(0xEE));

            // TryGet / Find / Get
            Assert.Null(ArrangeEnemyInfo.Find(0xEE));
            Assert.False(ArrangeEnemyInfo.TryGet(0xEE, out _));
            Assert.True(ArrangeEnemyInfo.TryGet(ArrangeEntityType.Hunter, out var hunterInfo));
            Assert.NotNull(hunterInfo);
            Assert.Throws<ArgumentOutOfRangeException>(() => ArrangeEnemyInfo.Get(0xEE));

            // 14 .bes2 EnemyDeathTypeAll rooms (including bgchange.bct2 variants)
            Assert.Equal(14, ArrangeEnemyInfo.EnemyDeathTypeAllRooms.Count);
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(9));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(9, ArrangeEntityType.Cerberus));
            Assert.False(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(9, ArrangeEntityType.ZombieConductor));

            // sh05 (41) and sh1b (63) check Mimicry Marcus (0x43) only, not the zombies in those rooms
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(41, ArrangeEntityType.MimicryMarcus));
            Assert.False(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(41, ArrangeEntityType.ZombieResearcherMustache));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(63, ArrangeEntityType.MimicryMarcus));
            Assert.False(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(63, ArrangeEntityType.ZombieVestOneStrap));

            // Variant room lookups (sh26 -> sh13, ch11/ch1f -> ch01, ch1b -> ch0b)
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(74, ArrangeEntityType.Crow));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(116, ArrangeEntityType.InfectedBat));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(130, ArrangeEntityType.InfectedBat));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(126, ArrangeEntityType.MimicryMarcus));
            Assert.False(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(6));
            Assert.Empty(ArrangeEnemyInfo.GetEnemyDeathTypeAllChecks(6));
            Assert.NotEmpty(ArrangeEnemyInfo.GetEnemyDeathTypeAllChecks(94));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(94, ArrangeEntityType.PlagueCrawler));
            Assert.True(ArrangeEnemyInfo.HasEnemyDeathTypeAllCheck(164, ArrangeEntityType.QueenLeech));

            foreach (var check in ArrangeEnemyInfo.EnemyDeathTypeAllRooms)
            {
                Assert.False(check.EnemyTypes is byte[]);
                Assert.Throws<NotSupportedException>(() => ((IList<byte>)check.EnemyTypes)[0] = 0xFF);
            }

            Assert.Equal(new[] { LocTbl.Easy, LocTbl.Normal, LocTbl.Hard }, LocTbl.Campaign);
        }
    }
}
