using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using IntelOrca.Biohazard.Arc;
using IntelOrca.Biohazard.Mt.Arc;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArcCli
    {
        private const uint TexHash = 0x241F5DEB;
        private const uint ModHash = 0x58A15856;
        private const uint MrlHash = 0x2749C8A8;
        private const uint UnknownHash = 0x1234ABCD;

        [Fact]
        public void List_TabularOutput_ShowsExpectedColumnsAndSummary()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("sample.arc");
            var arc = WriteSampleArchive(arcPath);
            var expectedCompressed = arc.Entries.Sum(e => e.CompressedSize);

            var (code, stdout, stderr) = RunCli("list", arcPath);
            Assert.Equal(0, code);
            Assert.Equal(string.Empty, stderr);

            var lines = SplitLines(stdout);
            Assert.Equal(6, lines.Length);
            Assert.Contains("Index", lines[0]);
            Assert.Contains("Offset", lines[0]);
            Assert.Contains("Compressed", lines[0]);
            Assert.Contains("Decompressed", lines[0]);
            Assert.Contains("Flags", lines[0]);
            Assert.Contains("TypeHash", lines[0]);
            Assert.Contains("Type", lines[0]);
            Assert.Contains("Path", lines[0]);

            Assert.Contains("0x241F5DEB", lines[2]);
            Assert.Contains("rTexture", lines[2]);
            Assert.Contains("0x40000000", lines[2]);
            Assert.Contains(@"effect\dds\tx0001.tex", lines[2]);

            Assert.Contains("0x1234ABCD", lines[3]);
            Assert.Contains("(unknown)", lines[3]);
            Assert.Contains("0x20000000", lines[3]);
            Assert.Contains(@"misc\custom.1234ABCD", lines[3]);

            Assert.Contains(@"model\em00.mrl", lines[4]);
            Assert.Equal($"3 entries ({expectedCompressed} compressed / 24 decompressed bytes), ARC v7", lines[5]);
        }

        [Fact]
        public void List_JsonOutput_MatchesArchiveMetadataAndEntries()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("sample.arc");
            var arc = WriteSampleArchive(arcPath);
            var expectedCompressed = arc.Entries.Sum(e => e.CompressedSize);

            var (code, stdout, stderr) = RunCli("list", arcPath, "--json");
            Assert.Equal(0, code);
            Assert.Equal(string.Empty, stderr);

            using var doc = JsonDocument.Parse(stdout);
            var root = doc.RootElement;
            Assert.Equal(arcPath, root.GetProperty("archive").GetString());
            Assert.Equal(7, root.GetProperty("version").GetInt32());
            Assert.Equal(3, root.GetProperty("count").GetInt32());
            Assert.Equal(3, root.GetProperty("matched").GetInt32());

            var entries = root.GetProperty("entries");
            Assert.Equal(3, entries.GetArrayLength());

            var first = entries[0];
            Assert.Equal(0, first.GetProperty("index").GetInt32());
            Assert.Equal(@"effect\dds\tx0001", first.GetProperty("path").GetString());
            Assert.Equal("tex", first.GetProperty("extension").GetString());
            Assert.Equal(@"effect\dds\tx0001.tex", first.GetProperty("fullPath").GetString());
            Assert.Equal("0x241F5DEB", first.GetProperty("typeHash").GetString());
            Assert.Equal("rTexture", first.GetProperty("typeName").GetString());
            Assert.Equal(5, first.GetProperty("decompressedSize").GetInt32());
            Assert.Equal("0x40000000", first.GetProperty("flags").GetString());
            Assert.Equal(0x8000, first.GetProperty("offset").GetInt32());

            var second = entries[1];
            Assert.Equal(1, second.GetProperty("index").GetInt32());
            Assert.Equal("1234ABCD", second.GetProperty("extension").GetString());
            Assert.Equal("0x1234ABCD", second.GetProperty("typeHash").GetString());
            Assert.Equal(JsonValueKind.Null, second.GetProperty("typeName").ValueKind);
            Assert.Equal("0x20000000", second.GetProperty("flags").GetString());
        }

        [Fact]
        public void List_PathsOnly_PrintsOneEntryPerLine()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("sample.arc");
            var arc = WriteSampleArchive(arcPath);
            var expectedCompressed = arc.Entries.Sum(e => e.CompressedSize);

            var (code, stdout, stderr) = RunCli("list", arcPath, "--paths-only");
            Assert.Equal(0, code);
            Assert.Equal(string.Empty, stderr);

            var lines = SplitLines(stdout);
            Assert.Equal(new[]
            {
                @"effect\dds\tx0001.tex",
                @"misc\custom.1234ABCD",
                @"model\em00.mrl"
            }, lines);
        }

        [Fact]
        public void List_FilterAndType_MatchesSubstringsWildcardsExtensionsClassesAndHashes()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("sample.arc");
            var arc = WriteSampleArchive(arcPath);
            var expectedCompressed = arc.Entries.Sum(e => e.CompressedSize);

            var (c1, out1, _) = RunCli("list", arcPath, "--filter", "dds/tx*", "--paths-only");
            Assert.Equal(0, c1);
            Assert.Empty(SplitLines(out1));

            var (c2, out2, _) = RunCli("list", arcPath, "--filter", "*dds/tx*", "--paths-only");
            Assert.Equal(0, c2);
            Assert.Equal(new[] { @"effect\dds\tx0001.tex" }, SplitLines(out2));

            var (c3, out3, _) = RunCli("list", arcPath, "--filter", "custom", "--paths-only");
            Assert.Equal(0, c3);
            Assert.Equal(new[] { @"misc\custom.1234ABCD" }, SplitLines(out3));

            var (c4, out4, _) = RunCli("list", arcPath, "--type", "rMaterial", "--paths-only");
            Assert.Equal(0, c4);
            Assert.Equal(new[] { @"model\em00.mrl" }, SplitLines(out4));

            var (c5, out5, _) = RunCli("list", arcPath, "--type", ".tex", "--json");
            Assert.Equal(0, c5);
            using (var doc = JsonDocument.Parse(out5))
            {
                Assert.Equal(1, doc.RootElement.GetProperty("matched").GetInt32());
                Assert.Equal(0, doc.RootElement.GetProperty("entries")[0].GetProperty("index").GetInt32());
            }

            var (c6, out6, _) = RunCli("list", arcPath, "--type", "0x1234ABCD", "--paths-only");
            Assert.Equal(0, c6);
            Assert.Equal(new[] { @"misc\custom.1234ABCD" }, SplitLines(out6));
        }

        [Fact]
        public void List_InvalidArgumentsOrFiles_ReturnsNonZero()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("sample.arc");
            var arc = WriteSampleArchive(arcPath);
            var expectedCompressed = arc.Entries.Sum(e => e.CompressedSize);

            var (c1, _, e1) = RunCli("list", temp.PathOf("missing.arc"));
            Assert.NotEqual(0, c1);
            Assert.Contains("Archive not found", e1);

            var (c2, _, e2) = RunCli("list", arcPath, "--json", "--paths-only");
            Assert.NotEqual(0, c2);
            Assert.Contains("cannot be used together", e2);

            var (c3, _, e3) = RunCli("list", arcPath, "--type", "unknown_ext");
            Assert.NotEqual(0, c3);
            Assert.Contains("Unknown resource type", e3);
        }

        [Fact]
        public void ExtractAndPack_WithManifest_PreservesOrderFlagsUnknownTypesAndSamePathDiffTypes()
        {
            using var temp = new TempDirectory();
            var srcArcPath = temp.PathOf("source.arc");

            // Intentionally non-alphabetical order, unknown type hash, 0-byte payload, custom flags,
            // and two entries sharing the exact same internal path with different type hashes.
            var builder = new ArcFile.Builder();
            builder.Add(@"z\last", TexHash, Encoding.ASCII.GetBytes("alpha"));
            builder.Add(@"model\em00", MrlHash, new byte[] { 1, 2, 3, 4 });
            builder.Entries[1].Flags = 0x20000000;
            builder.Add(@"model\em00", ModHash, new byte[] { 5, 6, 7, 8, 9 });
            builder.Add(@"a\first", UnknownHash, ReadOnlyMemory<byte>.Empty);
            builder.Entries[3].Flags = 0x00000000;
            var sourceArc = builder.ToArcFile();
            File.WriteAllBytes(srcArcPath, sourceArc.Data.ToArray());

            var extractDir = temp.PathOf("unpacked");
            var (extractCode, extractOut, extractErr) = RunCli("extract", srcArcPath, "-o", extractDir, "--json");
            Assert.Equal(0, extractCode);
            Assert.Equal(string.Empty, extractErr);

            using (var doc = JsonDocument.Parse(extractOut))
            {
                Assert.Equal(4, doc.RootElement.GetProperty("extracted").GetInt32());
                Assert.Equal(4, doc.RootElement.GetProperty("totalEntries").GetInt32());
                Assert.Equal(14, doc.RootElement.GetProperty("decompressedBytes").GetInt64());
            }

            Assert.True(File.Exists(Path.Combine(extractDir, ArcManifest.DefaultFileName)));
            Assert.Equal(Encoding.ASCII.GetBytes("alpha"), File.ReadAllBytes(Path.Combine(extractDir, "z", "last.tex")));
            Assert.Equal(new byte[] { 1, 2, 3, 4 }, File.ReadAllBytes(Path.Combine(extractDir, "model", "em00.mrl")));
            Assert.Equal(new byte[] { 5, 6, 7, 8, 9 }, File.ReadAllBytes(Path.Combine(extractDir, "model", "em00.mod")));
            Assert.Empty(File.ReadAllBytes(Path.Combine(extractDir, "a", "first.1234ABCD")));

            var repackedPath = temp.PathOf("nested", "repacked.arc");
            var (packCode, packOut, packErr) = RunCli("pack", extractDir, repackedPath, "--verify", "--json");
            Assert.Equal(0, packCode);
            Assert.Equal(string.Empty, packErr);

            using (var doc = JsonDocument.Parse(packOut))
            {
                Assert.Equal(4, doc.RootElement.GetProperty("entries").GetInt32());
                Assert.True(doc.RootElement.GetProperty("verified").GetBoolean());
            }

            var repacked = new ArcFile(repackedPath);
            TestArcFile.AssertLayout(repacked);
            Assert.Equal(sourceArc.Version, repacked.Version);
            Assert.Equal(sourceArc.Count, repacked.Count);
            for (var i = 0; i < sourceArc.Count; i++)
            {
                Assert.Equal(sourceArc[i].Path, repacked[i].Path);
                Assert.Equal(sourceArc[i].TypeHash, repacked[i].TypeHash);
                Assert.Equal(sourceArc[i].Flags, repacked[i].Flags);
                Assert.Equal(sourceArc.GetFileData(i).ToArray(), repacked.GetFileData(i).ToArray());
            }
        }

        [Fact]
        public void Extract_SelectionByPositionalFilterAndType_AndNoManifest()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("sample.arc");
            var arc = WriteSampleArchive(arcPath);
            var expectedCompressed = arc.Entries.Sum(e => e.CompressedSize);

            var outPositional = temp.PathOf("out_pos");
            var (c1, _, e1) = RunCli("extract", arcPath, "model/em00.mrl", "effect\\dds\\tx0001", "-o", outPositional, "--no-manifest", "--quiet");
            Assert.Equal(0, c1);
            Assert.Equal(string.Empty, e1);
            Assert.False(File.Exists(Path.Combine(outPositional, ArcManifest.DefaultFileName)));
            Assert.True(File.Exists(Path.Combine(outPositional, "model", "em00.mrl")));
            Assert.True(File.Exists(Path.Combine(outPositional, "effect", "dds", "tx0001.tex")));
            Assert.False(File.Exists(Path.Combine(outPositional, "misc", "custom.1234ABCD")));

            var outFiltered = temp.PathOf("out_filter");
            var (c2, _, _) = RunCli("extract", arcPath, "-o", outFiltered, "--type", "0x1234ABCD");
            Assert.Equal(0, c2);
            Assert.True(File.Exists(Path.Combine(outFiltered, "misc", "custom.1234ABCD")));
            Assert.False(File.Exists(Path.Combine(outFiltered, "model", "em00.mrl")));

            var outEmpty = temp.PathOf("out_none");
            var (c3, _, e3) = RunCli("extract", arcPath, "does/not/exist.tex", "-o", outEmpty);
            Assert.NotEqual(0, c3);
            Assert.Contains("No entries matched", e3);
            Assert.False(Directory.Exists(outEmpty));
        }

        [Theory]
        [InlineData(@"..\evil")]
        [InlineData("/abs/path")]
        [InlineData(@"a\..\..\escape")]
        [InlineData(@"C:\drive\evil")]
        [InlineData(@"foo\.\bar")]
        public void Extract_RejectsPathTraversalEntries(string maliciousPath)
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("malicious.arc");

            var builder = new ArcFile.Builder();
            builder.Add(@"safe\ok", TexHash, Encoding.ASCII.GetBytes("ok"));
            builder.Add(maliciousPath, TexHash, Encoding.ASCII.GetBytes("bad"));
            File.WriteAllBytes(arcPath, builder.ToArcFile().Data.ToArray());

            var outDir = temp.PathOf("extract_target");
            var (code, _, stderr) = RunCli("extract", arcPath, "-o", outDir);
            Assert.NotEqual(0, code);
            Assert.NotEqual(string.Empty, stderr);

            // Validation happens before extraction, so nothing partial or escaped is created
            Assert.False(Directory.Exists(outDir));
            Assert.False(File.Exists(temp.PathOf("evil.tex")));
            Assert.False(File.Exists(temp.PathOf("escape.tex")));
        }

        [Fact]
        public void Extract_RejectsDuplicatePathAndTypeEntries()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("dup.arc");
            var raw = BuildRawArc(
                (@"a\b", TexHash, Encoding.ASCII.GetBytes("first")),
                (@"a\b", TexHash, Encoding.ASCII.GetBytes("second")));
            File.WriteAllBytes(arcPath, raw);

            var outDir = temp.PathOf("out_dup");
            var (code, _, stderr) = RunCli("extract", arcPath, "-o", outDir);
            Assert.NotEqual(0, code);
            Assert.Contains("both extract to", stderr);
            Assert.False(Directory.Exists(outDir));
        }

        [Fact]
        public void Extract_RejectsCaseOnlyPathCollision()
        {
            using var temp = new TempDirectory();
            var arcPath = temp.PathOf("case.arc");
            var raw = BuildRawArc(
                (@"a\B", TexHash, Encoding.ASCII.GetBytes("upper")),
                (@"a\b", TexHash, Encoding.ASCII.GetBytes("lower")));
            File.WriteAllBytes(arcPath, raw);

            var outDir = temp.PathOf("out_case");
            var (code, _, stderr) = RunCli("extract", arcPath, "-o", outDir);
            Assert.NotEqual(0, code);
            Assert.Contains("both extract to", stderr);
            Assert.False(Directory.Exists(outDir));
        }

        [Fact]
        public void Extract_RejectsFileDirectoryClash()
        {
            using var temp = new TempDirectory();

            var cases = new[]
            {
                ("file_then_dir", new[] { (@"a", TexHash, "file"), (@"a.tex\b", TexHash, "nested") }),
                ("dir_then_file", new[] { (@"a.tex\b", TexHash, "nested"), (@"a", TexHash, "file") }),
                ("case_clash", new[] { (@"A", TexHash, "file"), (@"a.tex\b", TexHash, "nested") })
            };

            foreach (var (name, spec) in cases)
            {
                var arcPath = temp.PathOf(name + ".arc");
                var entries = spec.Select(x => (x.Item1, x.Item2, Encoding.ASCII.GetBytes(x.Item3))).ToArray();
                File.WriteAllBytes(arcPath, BuildRawArc(entries));

                var outDir = temp.PathOf("out_" + name);
                var (code, _, stderr) = RunCli("extract", arcPath, "-o", outDir);
                Assert.NotEqual(0, code);
                Assert.Contains("conflicts with a directory path", stderr);
                Assert.False(Directory.Exists(outDir));
            }
        }

        [Fact]
        public void Pack_WithBaseArchive_UnchangedIsByteIdentical_AndModifiedReusesUntouchedStreams()
        {
            using var temp = new TempDirectory();
            var srcPath = temp.PathOf("base.arc");

            // Use NoCompression in the base archive so byte equality proves streams were reused, not recompressed.
            var builder = new ArcFile.Builder { CompressionLevel = CompressionLevel.NoCompression };
            builder.Add(@"effect\dds\tx0001", TexHash, Encoding.ASCII.GetBytes("hello hello hello hello"));
            builder.Add(@"misc\custom", UnknownHash, Encoding.ASCII.GetBytes("custom payload custom payload"));
            builder.Entries[1].Flags = 0x20000000;
            builder.Add(@"model\em00", MrlHash, Encoding.ASCII.GetBytes("material material material"));
            var srcArc = builder.ToArcFile();
            var srcBytes = srcArc.Data.ToArray();
            File.WriteAllBytes(srcPath, srcBytes);

            var extractDir = temp.PathOf("unpacked");
            var (extractCode, _, extractErr) = RunCli("extract", srcPath, "-o", extractDir, "--quiet");
            Assert.Equal(0, extractCode);
            Assert.Equal(string.Empty, extractErr);

            // Unchanged extract -> pack with --base must be byte-for-byte identical.
            var identicalPath = temp.PathOf("identical.arc");
            var (packCode, packOut, packErr) = RunCli("pack", extractDir, identicalPath, "--base", srcPath, "--verify", "--json");
            Assert.Equal(0, packCode);
            Assert.Equal(string.Empty, packErr);
            using (var doc = JsonDocument.Parse(packOut))
            {
                Assert.Equal(srcPath, doc.RootElement.GetProperty("baseArchive").GetString());
                Assert.Equal(3, doc.RootElement.GetProperty("reusedStreams").GetInt32());
                Assert.True(doc.RootElement.GetProperty("verified").GetBoolean());
            }
            Assert.Equal(srcBytes, File.ReadAllBytes(identicalPath));

            // Edit one file: untouched entries keep original compressed bytes; modified entry recompresses.
            var editedPayload = Encoding.ASCII.GetBytes("modified entry content");
            File.WriteAllBytes(Path.Combine(extractDir, "misc", "custom.1234ABCD"), editedPayload);

            var modifiedPath = temp.PathOf("modified.arc");
            var (modCode, modOut, modErr) = RunCli("pack", extractDir, modifiedPath, "--base", srcPath, "--verify", "--json");
            Assert.Equal(0, modCode);
            Assert.Equal(string.Empty, modErr);
            using (var doc = JsonDocument.Parse(modOut))
            {
                Assert.Equal(2, doc.RootElement.GetProperty("reusedStreams").GetInt32());
                Assert.True(doc.RootElement.GetProperty("verified").GetBoolean());
            }

            var modifiedArc = new ArcFile(modifiedPath);
            TestArcFile.AssertLayout(modifiedArc);
            Assert.Equal(srcArc.GetCompressedData(0).ToArray(), modifiedArc.GetCompressedData(0).ToArray());
            Assert.Equal(editedPayload, modifiedArc.GetFileData(1).ToArray());
            Assert.Equal(0x20000000u, modifiedArc[1].Flags);
            Assert.Equal(srcArc.GetCompressedData(2).ToArray(), modifiedArc.GetCompressedData(2).ToArray());

            var (missingCode, _, missingErr) = RunCli("pack", extractDir, temp.PathOf("fail.arc"), "--base", temp.PathOf("nope.arc"));
            Assert.NotEqual(0, missingCode);
            Assert.Contains("Base archive not found", missingErr);
        }

        [Fact]
        public void Pack_WithoutManifest_AndIncludeUnlisted_AndCompressionLevels()
        {
            using var temp = new TempDirectory();
            var dir = temp.PathOf("loose");
            Directory.CreateDirectory(Path.Combine(dir, "arrange"));
            Directory.CreateDirectory(Path.Combine(dir, "misc"));

            var payloadA = Enumerable.Range(0, 4096).Select(i => (byte)(i % 5)).ToArray();
            var payloadB = Encoding.ASCII.GetBytes("hello world");
            File.WriteAllBytes(Path.Combine(dir, "arrange", "loctbl0000.loc2"), payloadA);
            File.WriteAllBytes(Path.Combine(dir, "misc", "blob.1234ABCD"), payloadB);

            // Pack without manifest, custom flags, compression=none
            var arcNone = temp.PathOf("loose.arc");
            var (c1, _, e1) = RunCli("pack", dir, "--flags", "0x20000000", "--compression", "none", "--verify", "--quiet");
            Assert.Equal(0, c1);
            Assert.Equal(string.Empty, e1);
            Assert.True(File.Exists(arcNone));

            var packedNone = new ArcFile(arcNone);
            TestArcFile.AssertLayout(packedNone);
            Assert.Equal(2, packedNone.Count);
            Assert.Equal(@"arrange\loctbl0000", packedNone[0].Path);
            Assert.Equal(0x20000000u, packedNone[0].Flags);
            Assert.True(packedNone[0].CompressedSize >= payloadA.Length);
            Assert.Equal(payloadA, packedNone.GetFileData(0).ToArray());
            Assert.Equal(UnknownHash, packedNone[1].TypeHash);
            Assert.Equal(payloadB, packedNone.GetFileData(1).ToArray());

            // Extract with manifest, add an unlisted file, then pack with --include-unlisted and --compression optimal
            var roundDir = temp.PathOf("round");
            var (c2, _, _) = RunCli("extract", arcNone, "-o", roundDir, "--quiet");
            Assert.Equal(0, c2);

            var payloadC = Encoding.ASCII.GetBytes("unlisted");
            File.WriteAllBytes(Path.Combine(roundDir, "misc", "extra.tex"), payloadC);

            var arcUnlisted = temp.PathOf("with_unlisted.arc");
            var (c3, _, e3) = RunCli("pack", roundDir, arcUnlisted, "--include-unlisted", "--compression", "fastest", "--verify");
            Assert.Equal(0, c3);
            Assert.Equal(string.Empty, e3);

            var withUnlisted = new ArcFile(arcUnlisted);
            Assert.Equal(3, withUnlisted.Count);
            Assert.Equal(@"misc\extra.tex", withUnlisted[2].FullPath);
            Assert.Equal(ArcEntry.DefaultFlags, withUnlisted[2].Flags);
            Assert.Equal(payloadC, withUnlisted.GetFileData(2).ToArray());

            // --no-manifest ignores .arc-manifest.json and uses --flags
            var arcNoManifest = temp.PathOf("no_manifest.arc");
            var (c4, _, e4) = RunCli("pack", roundDir, arcNoManifest, "--no-manifest", "--flags", "0x60000000", "--verify");
            Assert.Equal(0, c4);
            Assert.Equal(string.Empty, e4);
            var noManifest = new ArcFile(arcNoManifest);
            Assert.Equal(3, noManifest.Count);
            Assert.All(noManifest.Entries, entry => Assert.Equal(0x60000000u, entry.Flags));
        }

        [Fact]
        public void Pack_ManifestFallbackFieldsAndValidation()
        {
            using var temp = new TempDirectory();
            var dir = temp.PathOf("custom_manifest");
            Directory.CreateDirectory(Path.Combine(dir, "sub"));
            var bytes = Encoding.ASCII.GetBytes("data");
            File.WriteAllBytes(Path.Combine(dir, "sub", "item.tex"), bytes);

            // Minimal manifest entry deriving Path and TypeHash from File extension, inheriting --flags
            var manifestPath = temp.PathOf("external-manifest.json");
            var json = "{\"entries\":[{\"file\":\"sub/item.tex\"}]}";
            File.WriteAllText(manifestPath, json);

            var outArc = temp.PathOf("from_external.arc");
            var (c1, _, e1) = RunCli("pack", dir, outArc, "-m", manifestPath, "--flags", "0x80000000", "--verify");
            Assert.Equal(0, c1);
            Assert.Equal(string.Empty, e1);

            var arc = new ArcFile(outArc);
            Assert.Equal(1, arc.Count);
            Assert.Equal(@"sub\item", arc[0].Path);
            Assert.Equal(TexHash, arc[0].TypeHash);
            Assert.Equal(0x80000000u, arc[0].Flags);
            Assert.Equal(bytes, arc.GetFileData(0).ToArray());
        }

        [Fact]
        public void Pack_InvalidInputs_ReturnsNonZero()
        {
            using var temp = new TempDirectory();
            var validDir = temp.PathOf("dir");
            Directory.CreateDirectory(validDir);

            var (c1, _, e1) = RunCli("pack", temp.PathOf("missing_dir"), temp.PathOf("out.arc"));
            Assert.NotEqual(0, c1);
            Assert.Contains("Directory not found", e1);

            var (c2, _, e2) = RunCli("pack", validDir, temp.PathOf("out.arc"), "-m", temp.PathOf("missing.json"));
            Assert.NotEqual(0, c2);
            Assert.Contains("manifest not found", e2);

            var (c3, _, e3) = RunCli("pack", validDir, temp.PathOf("out.arc"), "--flags", "0x40000001");
            Assert.NotEqual(0, c3);
            Assert.Contains("Invalid ARC flags", e3);

            var (c4, _, e4) = RunCli("pack", validDir, temp.PathOf("out.arc"), "--compression", "lzma");
            Assert.NotEqual(0, c4);
            Assert.Contains("Unknown compression level", e4);

            File.WriteAllBytes(Path.Combine(validDir, "bad.nope"), new byte[] { 1 });
            var (c5, _, e5) = RunCli("pack", validDir, temp.PathOf("out.arc"));
            Assert.NotEqual(0, c5);
            Assert.Contains("Unknown resource extension", e5);
        }

        [Fact]
        public void DefaultPaths_AndHelpFlags_BehaveAsExpected()
        {
            Assert.Equal("loctbl", ArcTool.GetDefaultExtractDirectory(@"foo/bar/loctbl.arc"));
            Assert.Equal("my_dir.arc", ArcTool.GetDefaultPackOutputPath("my_dir/"));
            Assert.Equal("my_dir.arc", ArcTool.GetDefaultPackOutputPath(@"my_dir\"));

            var (cEmpty, outEmpty, _) = RunCli();
            Assert.Equal(1, cEmpty);
            Assert.Contains("list", outEmpty);
            Assert.Contains("extract", outEmpty);
            Assert.Contains("pack", outEmpty);

            var (cHelp, outHelp, _) = RunCli("--help");
            Assert.Equal(0, cHelp);
            Assert.Contains("list", outHelp);
            Assert.Contains("extract", outHelp);
            Assert.Contains("pack", outHelp);

            foreach (var sub in new[] { "list", "extract", "pack" })
            {
                var (cSub, outSub, _) = RunCli(sub, "--help");
                Assert.Equal(0, cSub);
                Assert.Contains(sub, outSub);
            }
        }

        private static ArcFile WriteSampleArchive(string path)
        {
            var builder = new ArcFile.Builder();
            builder.Add(@"effect\dds\tx0001", TexHash, Encoding.ASCII.GetBytes("hello"));
            builder.Add(@"misc\custom", UnknownHash, Encoding.ASCII.GetBytes("custom payload"));
            builder.Entries[1].Flags = 0x20000000;
            builder.Add(@"model\em00", MrlHash, Encoding.ASCII.GetBytes("mat12"));
            var arc = builder.ToArcFile();
            File.WriteAllBytes(path, arc.Data.ToArray());
            return arc;
        }

        private static byte[] BuildRawArc(params (string Path, uint TypeHash, byte[] Data)[] entries)
        {
            var streams = new byte[entries.Length][];
            long totalPayload = 0;
            for (var i = 0; i < entries.Length; i++)
            {
                var single = new ArcFile.Builder();
                single.Add("entry", entries[i].TypeHash, entries[i].Data);
                var singleArc = single.ToArcFile();
                streams[i] = singleArc.GetCompressedData(0).ToArray();
                totalPayload += streams[i].Length;
            }

            var tableEnd = ArcFile.HeaderSize + entries.Length * ArcFile.EntrySize;
            var dataStart = (tableEnd + ArcFile.DataAlignment - 1) / ArcFile.DataAlignment * ArcFile.DataAlignment;
            var result = new byte[dataStart + totalPayload];
            var span = result.AsSpan();
            BinaryPrimitives.WriteUInt32LittleEndian(span, ArcFile.Magic);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(4), ArcFile.DefaultVersion);
            BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(6), (ushort)entries.Length);

            var offset = dataStart;
            for (var i = 0; i < entries.Length; i++)
            {
                var e = span.Slice(ArcFile.HeaderSize + i * ArcFile.EntrySize, ArcFile.EntrySize);
                Encoding.ASCII.GetBytes(entries[i].Path).CopyTo(e.Slice(0, ArcFile.PathSize));
                BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(64), entries[i].TypeHash);
                BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(68), (uint)streams[i].Length);
                BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(72), (uint)entries[i].Data.Length | ArcEntry.DefaultFlags);
                BinaryPrimitives.WriteUInt32LittleEndian(e.Slice(76), (uint)offset);
                streams[i].CopyTo(result, offset);
                offset += streams[i].Length;
            }

            return result;
        }

        private static (int ExitCode, string StdOut, string StdErr) RunCli(params string[] args)
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            var exitCode = IntelOrca.Biohazard.Arc.Program.Run(args, stdout, stderr);
            return (exitCode, stdout.ToString(), stderr.ToString());
        }

        private static string[] SplitLines(string text)
        {
            return text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        private sealed class TempDirectory : IDisposable
        {
            public string Root { get; }

            public TempDirectory()
            {
                Root = Path.Combine(Path.GetTempPath(), "biohazard-arc-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Root);
            }

            public string PathOf(params string[] parts)
            {
                var current = Root;
                foreach (var part in parts)
                    current = Path.Combine(current, part);
                return current;
            }

            public void Dispose()
            {
                try
                {
                    if (Directory.Exists(Root))
                        Directory.Delete(Root, recursive: true);
                }
                catch
                {
                }
            }
        }
    }
}
