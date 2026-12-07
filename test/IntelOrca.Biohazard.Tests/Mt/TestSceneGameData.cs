using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.Scene;
using IntelOrca.Biohazard.Mt.Xfs;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestSceneGameData
    {
        private static readonly HashSet<uint> KnownSceneClasses = new HashSet<uint>
        {
            SceneFile.RootTypeHash,
            SceneFile.MtArrayTypeHash,
            SceneCamera.TypeHash,
            SceneShadow.TypeHash,
            SceneEntry.TypeHash,
            SceneFile.PassPointTypeHash,
            SceneNeckPoint.TypeHash,
            SceneFile.SeTableTypeHash,
            SceneAnimSequence.TypeHash,
        };

        private readonly ITestOutputHelper _output;

        public TestSceneGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string ScenePath(string roomCode)
        {
            return Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "scene", roomCode + ".bscn");
        }

        [Re0Fact]
        public void Read_AllLooseBscnFiles()
        {
            var sceneDir = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "scene");
            var files = Directory.GetFiles(sceneDir, "*.bscn", SearchOption.TopDirectoryOnly)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(220, files.Length);

            var totalEntries = 0;
            var totalFullEntries = 0;
            var totalUnsetPrimary = 0;
            var totalDemoOnly = 0;
            var totalCameras = 0;
            var totalUpcutCameras = 0;
            var totalShadows = 0;
            var totalEnemyPass = 0;
            var totalSubPass = 0;
            var totalNeckPoints = 0;
            var totalAnimSeqs = 0;

            foreach (var file in files)
            {
                var scene = new SceneFile(file);
                Assert.Equal(15, scene.Xfs.Version);
                Assert.Equal(1, scene.Xfs.MinorVersion);
                Assert.True(scene.Xfs.ObjectCount > 0);
                Assert.Equal(2, scene.Quality);
                Assert.Equal(0, scene.SceneChorus);
                Assert.InRange(scene.Entries.Count, 1, 10);
                Assert.InRange(scene.Cameras.Count, 1, 19);
                Assert.Equal(scene.Cameras.Count, scene.Shadows.Count);
                Assert.Equal(64, scene.SeTable.Count);

                foreach (var cls in scene.Xfs.Classes)
                    Assert.True(KnownSceneClasses.Contains(cls.TypeHash), $"{Path.GetFileName(file)} has unexpected class 0x{cls.TypeHash:X8}.");

                totalEntries += scene.Entries.Count;
                totalFullEntries += scene.Entries.Count(e => !e.IsDemoOnly);
                totalUnsetPrimary += scene.Entries.Count(e => !e.HasPrimaryPosition);
                totalDemoOnly += scene.Entries.Count(e => e.IsDemoOnly);
                totalCameras += scene.Cameras.Count;
                totalUpcutCameras += scene.UpcutCameras.Count;
                totalShadows += scene.Shadows.Count;
                totalEnemyPass += scene.EnemyPassPoints.Count;
                totalSubPass += scene.SubPassPoints.Count;
                totalNeckPoints += scene.NeckPoints.Count;
                totalAnimSeqs += scene.SceneAnimSequences.Count;
            }

            _output.WriteLine($"{files.Length} .bscn files: {totalEntries} entries ({totalFullEntries} full, {totalDemoOnly} demo-only), {totalCameras} cameras, {totalUpcutCameras} upcut cameras");
            Assert.Equal(517, totalEntries);
            Assert.Equal(393, totalFullEntries);
            Assert.Equal(89, totalUnsetPrimary);
            Assert.Equal(124, totalDemoOnly);
            Assert.Equal(1338, totalCameras);
            Assert.Equal(118, totalUpcutCameras);
            Assert.Equal(1338, totalShadows);
            Assert.Equal(524, totalEnemyPass);
            Assert.Equal(872, totalSubPass);
            Assert.Equal(3, totalNeckPoints);
            Assert.Equal(409, totalAnimSeqs);
        }

        [Re0Fact]
        public void Read_AllArcBscnFiles_MatchLoose()
        {
            var nativePc = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC");
            var arcDir = Path.Combine(nativePc, "arc", "scene");
            var arcFiles = Directory.GetFiles(arcDir, "*.arc", SearchOption.TopDirectoryOnly)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(220, arcFiles.Length);

            var bscnHash = ArcResourceTypes.GetHash("bscn");
            foreach (var arcPath in arcFiles)
            {
                var room = Path.GetFileNameWithoutExtension(arcPath);
                var arc = new ArcFile(arcPath);
                var idx = arc.IndexOf($"scene\\{room}", bscnHash);
                Assert.True(idx >= 0, $"{arcPath} does not contain scene\\{room}.bscn.");

                var arcBytes = arc.GetFileData(idx);
                var looseBytes = File.ReadAllBytes(ScenePath(room));
                Assert.True(arcBytes.Span.SequenceEqual(looseBytes), $"{room}.bscn inside ARC differs from loose file.");

                var scene = new SceneFile(arcBytes);
                Assert.True(scene.Entries.Count >= 1);
            }
        }

        [Re0Fact]
        public void Read_KnownRooms_EntriesAndCameras()
        {
            var tr02 = new SceneFile(ScenePath("tr02"));
            Assert.Equal(6, tr02.Entries.Count);
            Assert.False(tr02.Entries[0].IsDemoOnly);
            Assert.False(tr02.Entries[5].HasPrimaryPosition);
            Assert.True(tr02.Entries[5].IsDemoOnly);

            var tr05 = new SceneFile(ScenePath("tr05"));
            Assert.Single(tr05.Entries);
            Assert.Equal(2, tr05.Cameras.Count);
            Assert.Equal(71.0f, tr05.Entries[0].Position.X);
            Assert.Equal(188.0f, tr05.Entries[0].Position.Z);

            var tr06 = new SceneFile(ScenePath("tr06"));
            Assert.Equal(4, tr06.Entries.Count);
            Assert.False(tr06.Entries[3].HasPrimaryPosition);
            Assert.True(tr06.Entries[3].IsDemoOnly);

            var tr07 = new SceneFile(ScenePath("tr07"));
            Assert.Equal(3, tr07.Entries.Count);
            Assert.Equal(4, tr07.Cameras.Count);
            Assert.False(tr07.Entries[2].HasPrimaryPosition);
            Assert.True(tr07.Entries[2].IsDemoOnly);

            var tr1f = new SceneFile(ScenePath("tr1f"));
            Assert.Equal(5, tr1f.Entries.Count);
            Assert.Equal(new Vector3(4690.0f, 0.0f, 0.0f), tr1f.Translation);
            Assert.Equal(4744.0f, (tr1f.Entries[0].Position + tr1f.Translation).X, 3);
            Assert.Equal(0.0f, (tr1f.Entries[0].Position + tr1f.Translation).Y, 3);
            Assert.Equal(189.0f, (tr1f.Entries[0].Position + tr1f.Translation).Z, 3);
            Assert.Equal(4744.0f, (tr1f.Entries[4].Position + tr1f.Translation).X, 3);
            Assert.Equal(0.0f, (tr1f.Entries[4].Position + tr1f.Translation).Y, 3);
            Assert.Equal(189.0f, (tr1f.Entries[4].Position + tr1f.Translation).Z, 3);

            var tr0f = new SceneFile(ScenePath("tr0f"));
            Assert.Equal(5, tr0f.Entries.Count);
            Assert.False(tr0f.Entries[3].HasPrimaryPosition);
            Assert.False(tr0f.Entries[4].HasPrimaryPosition);

            var sh00 = new SceneFile(ScenePath("sh00"));
            Assert.Equal(10, sh00.Entries.Count);
            Assert.Equal(18, sh00.Cameras.Count);
            for (var i = 0; i <= 8; i++)
                Assert.False(sh00.Entries[i].IsDemoOnly);
            Assert.True(sh00.Entries[9].HasPrimaryPosition);
            Assert.False(sh00.Entries[9].HasPartnerPosition);
            Assert.True(sh00.Entries[9].IsDemoOnly);

            // sh06 upcut camera 1 contains uninitialized debug bytes (0xCDCDCDCD) and must parse cleanly
            var sh06 = new SceneFile(ScenePath("sh06"));
            Assert.Equal(2, sh06.UpcutCameras.Count);

            // bt02 variant entry counts match DoorTargetPatching rules
            Assert.Equal(7, new SceneFile(ScenePath("bt02")).Entries.Count);
            Assert.Equal(2, new SceneFile(ScenePath("bt06")).Entries.Count);
            Assert.Equal(3, new SceneFile(ScenePath("bt07")).Entries.Count);
            Assert.Equal(4, new SceneFile(ScenePath("bt08")).Entries.Count);

            var sh07 = new SceneFile(ScenePath("sh07"));
            Assert.Equal(4, sh07.Entries.Count);

            var sh20 = new SceneFile(ScenePath("sh20"));
            Assert.Equal(6, sh20.Entries.Count);
            Assert.Equal(new Vector3(2450.0f, 600.0f, 0.0f), sh20.Translation);
            Assert.Equal(new Vector3(600.0f, 200.0f, 1136.0f), sh20.Entries[0].Position);
            Assert.Equal(new Vector3(3050.0f, 800.0f, 1136.0f), sh20.Entries[0].Position + sh20.Translation);
            Assert.Equal(new Vector3(706.0f, 0.0f, 616.0f), sh20.Entries[5].Position);
            Assert.Equal(new Vector3(3156.0f, 600.0f, 616.0f), sh20.Entries[5].Position + sh20.Translation);

            var ch05 = new SceneFile(ScenePath("ch05"));
            Assert.Equal(4, ch05.Entries.Count);
            Assert.Equal(9, ch05.Cameras.Count);
            Assert.Single(ch05.UpcutCameras);
        }

        [Re0Fact]
        public void Read_AllCameras_MatchMlocFloorIds()
        {
            var nativePc = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC");
            var maplocArc = new ArcFile(Path.Combine(nativePc, "arc", "map", "maploc.arc"));
            var matched = 0;

            for (var i = 0; i < maplocArc.Count; i++)
            {
                var entry = maplocArc[i];
                var room = Path.GetFileName(entry.Path.Replace('\\', '/'));
                var bscnPath = ScenePath(room);
                if (!File.Exists(bscnPath))
                    continue;

                var mloc = maplocArc.GetFileData(i).Span;
                Assert.Equal(0x636F6C6Du, BinaryPrimitives.ReadUInt32LittleEndian(mloc)); // "mloc"
                Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(mloc.Slice(4)));
                var cutCount = mloc[8];
                Assert.Equal(9 + cutCount, mloc.Length);

                var scene = new SceneFile(bscnPath);
                Assert.Equal(cutCount, scene.Cameras.Count);
                for (var c = 0; c < cutCount; c++)
                    Assert.Equal(mloc[9 + c], unchecked((byte)scene.Cameras[c].MapNo));
                matched++;
            }

            Assert.Equal(159, matched);
        }

        [Re0Fact]
        public void Read_OtherShippedXfsFiles()
        {
            var nativePc = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC");

            var loosePatterns = new[]
            {
                ("*.evc2", 550),
                ("*.efcc", 57),
                ("*.epv", 232),
                ("*.msd", 84),
                ("*.tde", 1),
            };
            foreach (var (pattern, expectedCount) in loosePatterns)
            {
                var files = Directory.GetFiles(nativePc, pattern, SearchOption.AllDirectories);
                Assert.Equal(expectedCount, files.Length);
                foreach (var file in files)
                {
                    var xfs = new XfsFile(file);
                    Assert.Equal(15, xfs.Version);
                }
            }

            var bds2Hash = ArcResourceTypes.GetHash("bds2");
            var doorArcs = Directory.GetFiles(Path.Combine(nativePc, "arc", "game", "d"), "d*.arc", SearchOption.TopDirectoryOnly);
            var bds2Count = 0;
            foreach (var arcPath in doorArcs)
            {
                var arc = new ArcFile(arcPath);
                for (var i = 0; i < arc.Count; i++)
                {
                    if (arc[i].TypeHash != bds2Hash)
                        continue;
                    var xfs = new XfsFile(arc.GetFileData(i));
                    Assert.Equal(15, xfs.Version);
                    Assert.Equal(0, xfs.MinorVersion);
                    bds2Count++;
                }
            }
            Assert.Equal(179, bds2Count);
        }

        [Re0Fact]
        public void Read_Bt02_MalformedScalarCountRepro_ThrowsInvalidData()
        {
            var data = File.ReadAllBytes(ScenePath("bt02"));
            Assert.Equal(0x01, data[0x20EF]);
            Assert.Equal(0x06, data[0x284D]);

            data[0x20EF] = 0x09;
            data[0x284D] = 0xFF;

            // XfsFile parses the structurally valid bytes, while SceneFile must reject with InvalidDataException
            var xfs = new XfsFile(data);
            Assert.Throws<InvalidDataException>(() => new SceneFile(xfs));
            Assert.Throws<InvalidDataException>(() => new SceneFile(data));
        }
    }
}
