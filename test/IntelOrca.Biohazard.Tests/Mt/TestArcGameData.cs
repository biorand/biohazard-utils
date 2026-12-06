using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IntelOrca.Biohazard.Mt.Arc;
using Xunit;
using Xunit.Abstractions;

namespace IntelOrca.Biohazard.Tests.Mt
{
    /// <summary>
    /// A fact that needs a Resident Evil 0 HD installation. Set the RE0_GAME_DIR environment variable
    /// to the game directory (the one containing nativePC) to run it.
    /// </summary>
    public sealed class Re0FactAttribute : FactAttribute
    {
        public const string EnvironmentVariable = "RE0_GAME_DIR";

        public Re0FactAttribute()
        {
            if (string.IsNullOrEmpty(GameDirectory))
                Skip = $"{EnvironmentVariable} is not set.";
        }

        public static string GameDirectory => Environment.GetEnvironmentVariable(EnvironmentVariable);
    }

    public class TestArcGameData
    {
        private readonly ITestOutputHelper _output;

        public TestArcGameData(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>
        /// Reads every .arc under nativePC, then rebuilds each one twice in memory: once as is (which
        /// must be byte identical) and once with every entry recompressed (which must have the same
        /// entries, flags, order and decompressed contents).
        /// </summary>
        [Re0Fact]
        public void RoundTrip_AllArcs()
        {
            var nativePC = Path.Combine(Re0FactAttribute.GameDirectory, "nativePC");
            var files = Directory.GetFiles(nativePC, "*.arc", SearchOption.AllDirectories);
            Assert.NotEmpty(files);

            var failures = new ConcurrentBag<string>();
            long entries = 0, compressedBytes = 0, decompressedBytes = 0;
            var sw = Stopwatch.StartNew();
            Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 8) }, path =>
            {
                var relative = path.Substring(nativePC.Length).TrimStart('\\', '/');
                try
                {
                    var original = new ArcFile(File.ReadAllBytes(path));
                    var decompressed = Enumerable.Range(0, original.Count).Select(original.GetFileData).ToArray();

                    var unchanged = original.ToBuilder().ToArcFile();
                    if (!unchanged.Data.Span.SequenceEqual(original.Data.Span))
                        throw new Exception("Rebuilding without changes is not byte identical.");

                    var builder = original.ToBuilder();
                    foreach (var entry in builder.Entries)
                        entry.Data = entry.Data;
                    var rebuilt = new ArcFile(builder.ToArcFile().Data);
                    TestArcFile.AssertLayout(rebuilt);

                    Assert.Equal(original.Version, rebuilt.Version);
                    Assert.Equal(original.Count, rebuilt.Count);
                    for (var i = 0; i < original.Count; i++)
                    {
                        var a = original[i];
                        var b = rebuilt[i];
                        Assert.Equal(a.Path, b.Path);
                        Assert.Equal(a.TypeHash, b.TypeHash);
                        Assert.Equal(a.Flags, b.Flags);
                        Assert.Equal(a.DecompressedSize, b.DecompressedSize);
                        if (!rebuilt.GetFileData(i).Span.SequenceEqual(decompressed[i].Span))
                            throw new Exception($"Contents of {a.FullPath} differ after recompression.");
                        if (a.ResourceType == null)
                            throw new Exception($"{a.FullPath} has an unknown type hash.");
                    }

                    Interlocked.Add(ref entries, original.Count);
                    Interlocked.Add(ref compressedBytes, original.Data.Length);
                    Interlocked.Add(ref decompressedBytes, decompressed.Sum(x => (long)x.Length));
                }
                catch (Exception ex)
                {
                    failures.Add($"{relative}: {ex.Message}");
                }
            });

            _output.WriteLine($"{files.Length} arcs, {entries} entries, {compressedBytes / 1048576} MiB read, {decompressedBytes / 1048576} MiB decompressed, {sw.Elapsed}");
            Assert.True(failures.IsEmpty, $"{failures.Count} of {files.Length} arcs failed:\n" + string.Join("\n", failures.OrderBy(x => x).Take(20)));
        }
    }
}
