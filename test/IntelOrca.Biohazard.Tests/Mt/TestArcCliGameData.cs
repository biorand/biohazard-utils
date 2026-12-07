using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using IntelOrca.Biohazard.Mt.Arc;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArcCliGameData
    {
        [Re0Fact]
        public void LoctblArc_ListExtractPack_RoundTripsContent()
        {
            var loctblPath = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "arrange", "loctbl.arc");
            Assert.True(File.Exists(loctblPath), $"Missing game archive: {loctblPath}");
            var original = new ArcFile(File.ReadAllBytes(loctblPath));

            // 1. list (tabular + JSON)
            var (listCode, listOut, listErr) = RunCli("list", loctblPath);
            Assert.Equal(0, listCode);
            Assert.Equal(string.Empty, listErr);
            Assert.Contains("rArrange", listOut);
            Assert.Contains(@"arrange\loctbl0000.loc2", listOut);

            var (jsonCode, jsonOut, jsonErr) = RunCli("list", loctblPath, "--json");
            Assert.Equal(0, jsonCode);
            Assert.Equal(string.Empty, jsonErr);
            using (var doc = JsonDocument.Parse(jsonOut))
            {
                var root = doc.RootElement;
                Assert.Equal(original.Count, root.GetProperty("count").GetInt32());
                var entries = root.GetProperty("entries");
                Assert.Equal(14, entries.GetArrayLength());
                Assert.Equal(@"arrange\loctbl0000.loc2", entries[0].GetProperty("fullPath").GetString());
                Assert.Equal(@"arrange\locfix03.loc2", entries[13].GetProperty("fullPath").GetString());
                for (var i = 0; i < entries.GetArrayLength(); i++)
                    Assert.Equal("loc2", entries[i].GetProperty("extension").GetString());
            }

            // 2. extract
            using var temp = new TempDirectory();
            var extractDir = Path.Combine(temp.Root, "loctbl");
            var (extractCode, _, extractErr) = RunCli("extract", loctblPath, "-o", extractDir);
            Assert.Equal(0, extractCode);
            Assert.Equal(string.Empty, extractErr);

            for (var i = 0; i < original.Count; i++)
            {
                var extractedFile = Path.Combine(extractDir, original[i].FullPath.Replace('\\', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(extractedFile), $"Missing extracted file: {extractedFile}");
                Assert.Equal(original.GetFileData(i).ToArray(), File.ReadAllBytes(extractedFile));
            }

            // 3. pack + --verify
            var repackedPath = Path.Combine(temp.Root, "loctbl_repacked.arc");
            var (packCode, packOut, packErr) = RunCli("pack", extractDir, repackedPath, "--verify");
            Assert.Equal(0, packCode);
            Assert.Equal(string.Empty, packErr);
            Assert.Contains("verified", packOut);

            var repacked = new ArcFile(File.ReadAllBytes(repackedPath));
            TestArcFile.AssertLayout(repacked);
            AssertRoundTripMatches(original, repacked);
        }

        [Re0Fact]
        public void SceneAndMixedCaseArcs_ExtractPack_RoundTripsContent()
        {
            var relativeArchives = new[]
            {
                Path.Combine("nativePC", "arc", "scene", "tr02.arc"),
                Path.Combine("nativePC", "sa", "DX9", "RoomSh04.arc")
            };

            using var temp = new TempDirectory();
            for (var n = 0; n < relativeArchives.Length; n++)
            {
                var arcPath = Path.Combine(Re0FactAttribute.GameDirectory, relativeArchives[n]);
                Assert.True(File.Exists(arcPath), $"Missing game archive: {arcPath}");

                var original = new ArcFile(File.ReadAllBytes(arcPath));
                var extractDir = Path.Combine(temp.Root, $"extract_{n}");
                var repackedPath = Path.Combine(temp.Root, $"repacked_{n}.arc");

                var (extractCode, _, extractErr) = RunCli("extract", arcPath, "-o", extractDir, "--quiet");
                Assert.Equal(0, extractCode);
                Assert.Equal(string.Empty, extractErr);

                var (packCode, _, packErr) = RunCli("pack", extractDir, repackedPath, "--verify", "--quiet");
                Assert.Equal(0, packCode);
                Assert.Equal(string.Empty, packErr);

                var repacked = new ArcFile(File.ReadAllBytes(repackedPath));
                TestArcFile.AssertLayout(repacked);
                AssertRoundTripMatches(original, repacked);
            }
        }

        [Re0Fact]
        public void LoctblArc_ExtractPackWithBase_IsByteIdentical()
        {
            var loctblPath = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "arrange", "loctbl.arc");
            var originalBytes = File.ReadAllBytes(loctblPath);
            var original = new ArcFile(originalBytes);

            using var temp = new TempDirectory();
            var extractDir = Path.Combine(temp.Root, "loctbl_base");
            var (extractCode, _, extractErr) = RunCli("extract", loctblPath, "-o", extractDir, "--quiet");
            Assert.Equal(0, extractCode);
            Assert.Equal(string.Empty, extractErr);

            var repackedPath = Path.Combine(temp.Root, "loctbl_identical.arc");
            var (packCode, packOut, packErr) = RunCli("pack", extractDir, repackedPath, "--base", loctblPath, "--verify", "--json");
            Assert.Equal(0, packCode);
            Assert.Equal(string.Empty, packErr);
            using (var doc = JsonDocument.Parse(packOut))
            {
                Assert.Equal(original.Count, doc.RootElement.GetProperty("reusedStreams").GetInt32());
                Assert.True(doc.RootElement.GetProperty("verified").GetBoolean());
            }

            Assert.Equal(originalBytes, File.ReadAllBytes(repackedPath));

            // Modify one extracted entry and verify untouched entries keep original zlib streams.
            var entry0Path = Path.Combine(extractDir, original[0].FullPath.Replace('\\', Path.DirectorySeparatorChar));
            var editedData = File.ReadAllBytes(entry0Path);
            editedData[editedData.Length - 1] ^= 0xFF;
            File.WriteAllBytes(entry0Path, editedData);

            var patchedPath = Path.Combine(temp.Root, "loctbl_patched.arc");
            var (patchCode, patchOut, patchErr) = RunCli("pack", extractDir, patchedPath, "--base", loctblPath, "--verify", "--json");
            Assert.Equal(0, patchCode);
            Assert.Equal(string.Empty, patchErr);
            using (var doc = JsonDocument.Parse(patchOut))
            {
                Assert.Equal(original.Count - 1, doc.RootElement.GetProperty("reusedStreams").GetInt32());
                Assert.True(doc.RootElement.GetProperty("verified").GetBoolean());
            }

            var patched = new ArcFile(File.ReadAllBytes(patchedPath));
            TestArcFile.AssertLayout(patched);
            Assert.Equal(original.Count, patched.Count);
            Assert.Equal(editedData, patched.GetFileData(0).ToArray());
            for (var i = 1; i < original.Count; i++)
                Assert.Equal(original.GetCompressedData(i).ToArray(), patched.GetCompressedData(i).ToArray());
        }

        [Re0Fact]
        public void LoctblArc_ProcessEndToEnd_ListExtractPack()
        {
            var loctblPath = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC", "arc", "arrange", "loctbl.arc");
            var original = new ArcFile(File.ReadAllBytes(loctblPath));

            using var temp = new TempDirectory();
            var extractDir = Path.Combine(temp.Root, "loctbl_proc");
            var repackedPath = Path.Combine(temp.Root, "loctbl_proc.arc");

            var (listCode, listOut, listErr) = RunProcess("list", loctblPath, "--json");
            Assert.Equal(0, listCode);
            Assert.Equal(string.Empty, listErr);
            using (var doc = JsonDocument.Parse(listOut))
                Assert.Equal(original.Count, doc.RootElement.GetProperty("count").GetInt32());

            var (extractCode, _, extractErr) = RunProcess("extract", loctblPath, "-o", extractDir);
            Assert.Equal(0, extractCode);
            Assert.Equal(string.Empty, extractErr);

            var (packCode, packOut, packErr) = RunProcess("pack", extractDir, repackedPath, "--verify");
            Assert.Equal(0, packCode);
            Assert.Equal(string.Empty, packErr);
            Assert.Contains("verified", packOut);

            var repacked = new ArcFile(File.ReadAllBytes(repackedPath));
            TestArcFile.AssertLayout(repacked);
            AssertRoundTripMatches(original, repacked);
        }

        private static void AssertRoundTripMatches(ArcFile original, ArcFile repacked)
        {
            Assert.Equal(original.Version, repacked.Version);
            Assert.Equal(original.Count, repacked.Count);
            for (var i = 0; i < original.Count; i++)
            {
                Assert.Equal(original[i].Path, repacked[i].Path);
                Assert.Equal(original[i].TypeHash, repacked[i].TypeHash);
                Assert.Equal(original[i].Flags, repacked[i].Flags);
                Assert.Equal(original[i].DecompressedSize, repacked[i].DecompressedSize);
                Assert.Equal(original.GetFileData(i).ToArray(), repacked.GetFileData(i).ToArray());
            }
        }

        private static (int ExitCode, string StdOut, string StdErr) RunCli(params string[] args)
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            var exitCode = IntelOrca.Biohazard.Arc.Program.Run(args, stdout, stderr);
            return (exitCode, stdout.ToString(), stderr.ToString());
        }

        private static (int ExitCode, string StdOut, string StdErr) RunProcess(params string[] args)
        {
            var assemblyPath = typeof(IntelOrca.Biohazard.Arc.Program).Assembly.Location;
            string fileName;
            string argumentString;
            if (assemblyPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            {
                var dotnetHost = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
                fileName = string.IsNullOrEmpty(dotnetHost) ? "dotnet" : dotnetHost!;
                var quoted = new string[args.Length + 2];
                quoted[0] = "exec";
                quoted[1] = QuoteArgument(assemblyPath);
                for (var i = 0; i < args.Length; i++)
                    quoted[i + 2] = QuoteArgument(args[i]);
                argumentString = string.Join(" ", quoted);
            }
            else
            {
                fileName = assemblyPath;
                var quoted = new string[args.Length];
                for (var i = 0; i < args.Length; i++)
                    quoted[i] = QuoteArgument(args[i]);
                argumentString = string.Join(" ", quoted);
            }

            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = argumentString,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);
            Assert.NotNull(process);
            var stdoutTask = process!.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            return (process.ExitCode, stdoutTask.GetAwaiter().GetResult(), stderrTask.GetAwaiter().GetResult());
        }

        private static string QuoteArgument(string arg)
        {
            if (arg.Length == 0)
                return "\"\"";

            var sb = new StringBuilder();
            sb.Append('"');
            var backslashes = 0;
            for (var i = 0; i < arg.Length; i++)
            {
                var c = arg[i];
                if (c == '\\')
                {
                    backslashes++;
                }
                else if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0)
                    {
                        sb.Append('\\', backslashes);
                        backslashes = 0;
                    }
                    sb.Append(c);
                }
            }
            if (backslashes > 0)
                sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        private sealed class TempDirectory : IDisposable
        {
            public string Root { get; }

            public TempDirectory()
            {
                Root = Path.Combine(Path.GetTempPath(), "biohazard-arc-game-test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Root);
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
