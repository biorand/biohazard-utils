using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using IntelOrca.Biohazard.Mt.EventCollision;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestEventCollisionGameData
    {
        private readonly ITestOutputHelper _output;

        public TestEventCollisionGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        private static string EventCollisionDirectory =>
            Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "scene", "event");

        private static string SceneArcDirectory =>
            Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "scene");

        [Re0Fact]
        public void Read_AllLooseEvc2Files()
        {
            var files = Directory.GetFiles(EventCollisionDirectory, "*.evc2", SearchOption.TopDirectoryOnly)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(550, files.Length);

            var filesByLayer = new Dictionary<EventCollisionLayer, int>();
            var zonesByLayer = new Dictionary<EventCollisionLayer, int>();
            var trisByLayer = new Dictionary<EventCollisionLayer, int>();
            var maxZonesByLayer = new Dictionary<EventCollisionLayer, int>();
            foreach (var layer in EventCollisionLayers.All)
            {
                filesByLayer[layer] = 0;
                zonesByLayer[layer] = 0;
                trisByLayer[layer] = 0;
                maxZonesByLayer[layer] = 0;
            }

            var emptyZones = new List<(string File, int ZoneIndex)>();

            foreach (var path in files)
            {
                var stem = Path.GetFileNameWithoutExtension(path);
                var layer = EventCollisionLayers.FromSuffix(stem[stem.Length - 1]);
                var evc = new EventCollisionFile(path);

                Assert.Equal(15, evc.Xfs.Version);
                Assert.Equal(1, evc.Xfs.MinorVersion);
                Assert.Equal(2, evc.Quality);
                Assert.True(evc.AutoDelete);
                Assert.True(evc.Zones.Count >= 1);

                filesByLayer[layer]++;
                zonesByLayer[layer] += evc.Zones.Count;
                if (evc.Zones.Count > maxZonesByLayer[layer])
                    maxZonesByLayer[layer] = evc.Zones.Count;

                for (var zi = 0; zi < evc.Zones.Count; zi++)
                {
                    var zone = evc.Zones[zi];
                    Assert.Equal(zi, zone.Index);
                    trisByLayer[layer] += zone.Triangles.Count;

                    if (zone.IsEmpty)
                    {
                        emptyZones.Add((Path.GetFileName(path).ToLowerInvariant(), zi));
                    }
                    else
                    {
                        Assert.True(IsFinite(zone.Bounds.Min));
                        Assert.True(IsFinite(zone.Bounds.Max));
                        Assert.True(IsFinite(zone.Bounds.Size));
                        Assert.True(IsFinite(zone.Center));
                    }
                }
            }

            Assert.Equal(166, filesByLayer[EventCollisionLayer.Event]);
            Assert.Equal(1243, zonesByLayer[EventCollisionLayer.Event]);
            Assert.Equal(17902, trisByLayer[EventCollisionLayer.Event]);

            Assert.Equal(163, filesByLayer[EventCollisionLayer.Camera]);
            Assert.Equal(936, zonesByLayer[EventCollisionLayer.Camera]);
            Assert.Equal(15598, trisByLayer[EventCollisionLayer.Camera]);

            Assert.Equal(147, filesByLayer[EventCollisionLayer.Footstep]);
            Assert.Equal(349, zonesByLayer[EventCollisionLayer.Footstep]);
            Assert.Equal(7, maxZonesByLayer[EventCollisionLayer.Footstep]);
            Assert.Equal(9910, trisByLayer[EventCollisionLayer.Footstep]);

            Assert.Equal(74, filesByLayer[EventCollisionLayer.NoDrop]);
            Assert.Equal(74, zonesByLayer[EventCollisionLayer.NoDrop]);
            Assert.Equal(1, maxZonesByLayer[EventCollisionLayer.NoDrop]);
            Assert.Equal(3028, trisByLayer[EventCollisionLayer.NoDrop]);

            Assert.Single(emptyZones);
            Assert.Equal(("tr01c.evc2", 3), emptyZones[0]);

            _output.WriteLine($"550 loose .evc2: b={filesByLayer[EventCollisionLayer.Event]}({zonesByLayer[EventCollisionLayer.Event]}z), c={filesByLayer[EventCollisionLayer.Camera]}({zonesByLayer[EventCollisionLayer.Camera]}z), d={filesByLayer[EventCollisionLayer.Footstep]}({zonesByLayer[EventCollisionLayer.Footstep]}z), f={filesByLayer[EventCollisionLayer.NoDrop]}({zonesByLayer[EventCollisionLayer.NoDrop]}z)");
        }

        [Re0Fact]
        public void Read_AllSceneArcEvc2Files_MatchLoose()
        {
            var arcFiles = Directory.GetFiles(SceneArcDirectory, "*.arc", SearchOption.TopDirectoryOnly)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Assert.Equal(220, arcFiles.Length);

            var looseByStem = Directory.GetFiles(EventCollisionDirectory, "*.evc2", SearchOption.TopDirectoryOnly)
                .ToDictionary(Path.GetFileNameWithoutExtension, File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);

            var packedStems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var packedCount = 0;
            var mainRoomsMissingEventLayer = new List<string>();
            var cutsceneRoomsWithEvc2 = new List<string>();

            foreach (var arcPath in arcFiles)
            {
                var room = Path.GetFileNameWithoutExtension(arcPath).ToLowerInvariant();
                var arc = new ArcFile(arcPath);

                for (var i = 0; i < arc.Count; i++)
                {
                    var entry = arc[i];
                    if (entry.TypeHash != EventCollisionFile.ResourceTypeHash)
                        continue;

                    packedCount++;
                    var stem = Path.GetFileName(entry.Path.Replace('\\', '/'));
                    packedStems.Add(stem);

                    Assert.True(looseByStem.TryGetValue(stem, out var looseBytes), $"Missing loose file for {entry.FullPath} in {room}.arc.");
                    var arcBytes = arc.GetFileData(i);
                    Assert.True(arcBytes.Span.SequenceEqual(looseBytes), $"{stem}.evc2 in {room}.arc differs from loose file.");

                    var parsed = new EventCollisionFile(arcBytes);
                    Assert.True(parsed.Zones.Count >= 1);
                }

                var set = RoomEventCollisionSet.FromSceneArc(arc, room);
                var prefix = room.Substring(0, 2);
                if (prefix == "dc" || prefix == "dd" || prefix == "dp" || prefix == "ds" || prefix == "dt")
                {
                    if (set.EventZones != null || set.CameraZones != null || set.FootstepZones != null || set.NoDropZones != null)
                        cutsceneRoomsWithEvc2.Add(room);
                }
                else
                {
                    var hasOwnBes2 = EventScriptSceneArc_ContainsOwn(arc, room);
                    if (hasOwnBes2 && set.EventZones == null)
                        mainRoomsMissingEventLayer.Add(room);
                }
            }

            Assert.Equal(530, packedCount);
            Assert.Equal(530, packedStems.Count);
            Assert.Equal(20, looseByStem.Count - packedStems.Count);
            Assert.Empty(cutsceneRoomsWithEvc2);
            Assert.Equal(new[] { "pl18" }, mainRoomsMissingEventLayer.ToArray());
        }

        [Re0Fact]
        public void Fuzz_MutatedShippedEvc2Files_ThrowsOnlyInvalidDataOrNotSupported()
        {
            var sampleFiles = new[] { "tr01c.evc2", "sh00b.evc2", "sh09d.evc2", "sh00f.evc2", "bt02b.evc2" };
            var rng = new Random(91002);

            foreach (var name in sampleFiles)
            {
                var raw = File.ReadAllBytes(Path.Combine(EventCollisionDirectory, name));
                // Sample prefixes including header and early data tree
                for (var len = 0; len < Math.Min(raw.Length, 160); len++)
                {
                    Assert.ThrowsAny<Exception>(() =>
                    {
                        try
                        {
                            new EventCollisionFile(raw.AsMemory(0, len));
                        }
                        catch (InvalidDataException)
                        {
                            throw;
                        }
                        catch (NotSupportedException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            Assert.Fail($"{name} truncated to {len} threw unexpected {ex.GetType().Name}: {ex.Message}");
                        }
                    });
                }

                for (var iter = 0; iter < 200; iter++)
                {
                    var mutated = (byte[])raw.Clone();
                    var flips = 1 + (iter % 4);
                    for (var f = 0; f < flips; f++)
                    {
                        var idx = rng.Next(mutated.Length);
                        mutated[idx] ^= (byte)(1 << rng.Next(8));
                    }

                    // Occasionally inject NaN / Inf bit pattern into the triangle float region
                    if (iter % 10 == 0 && mutated.Length > 0x100)
                    {
                        var off = rng.Next(0xF0, mutated.Length - 4);
                        mutated[off] = 0x00;
                        mutated[off + 1] = 0x00;
                        mutated[off + 2] = 0x80;
                        mutated[off + 3] = 0x7F;
                    }

                    try
                    {
                        var parsed = new EventCollisionFile(mutated);
                        foreach (var z in parsed.Zones)
                        {
                            Assert.True(IsFinite(z.Bounds.Size));
                            Assert.True(IsFinite(z.Center));
                        }
                    }
                    catch (InvalidDataException)
                    {
                    }
                    catch (NotSupportedException)
                    {
                    }
                }
            }
        }

        private static bool EventScriptSceneArc_ContainsOwn(ArcFile arc, string room)
        {
            var bes2Hash = IntelOrca.Biohazard.Mt.EventScript.EventScriptSceneArc.EventScriptTypeHash;
            return arc.IndexOf($"event\\{room}", bes2Hash) != -1;
        }

        private static bool IsFinite(System.Numerics.Vector3 v)
        {
            return !(float.IsNaN(v.X) || float.IsInfinity(v.X) ||
                     float.IsNaN(v.Y) || float.IsInfinity(v.Y) ||
                     float.IsNaN(v.Z) || float.IsInfinity(v.Z));
        }
    }
}
