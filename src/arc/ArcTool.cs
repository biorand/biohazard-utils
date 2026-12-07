using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using IntelOrca.Biohazard.Mt.Arc;

namespace IntelOrca.Biohazard.Arc
{
    public sealed class ArcListOptions
    {
        public string? Filter { get; set; }
        public string? Type { get; set; }
        public bool Json { get; set; }
        public bool PathsOnly { get; set; }
    }

    public sealed class ArcExtractOptions
    {
        public string? OutputDirectory { get; set; }
        public string? Filter { get; set; }
        public string? Type { get; set; }
        public IReadOnlyList<string>? Entries { get; set; }
        public bool NoManifest { get; set; }
        public bool Quiet { get; set; }
        public bool Json { get; set; }
    }

    public sealed class ArcPackOptions
    {
        public string? ManifestPath { get; set; }
        public string? BaseArchivePath { get; set; }
        public bool NoManifest { get; set; }
        public bool IncludeUnlisted { get; set; }
        public uint DefaultFlags { get; set; } = ArcEntry.DefaultFlags;
        public CompressionLevel CompressionLevel { get; set; } = CompressionLevel.Optimal;
        public bool Verify { get; set; }
        public bool Quiet { get; set; }
        public bool Json { get; set; }
    }

    public static class ArcTool
    {
        private static readonly JsonSerializerOptions s_jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public static string NormalizeArcPath(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            return path.Replace('/', '\\');
        }

        public static string NormalizeRelativeDiskPath(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            return path.Replace('\\', '/');
        }

        public static string GetDefaultExtractDirectory(string archivePath)
        {
            if (string.IsNullOrWhiteSpace(archivePath))
                throw new ArgumentException("Archive path cannot be empty.", nameof(archivePath));

            var name = Path.GetFileNameWithoutExtension(archivePath);
            return string.IsNullOrWhiteSpace(name) ? "extracted" : name;
        }

        public static string GetDefaultPackOutputPath(string inputDir)
        {
            if (string.IsNullOrWhiteSpace(inputDir))
                throw new ArgumentException("Input directory cannot be empty.", nameof(inputDir));

            var trimmed = inputDir.TrimEnd('/', '\\');
            if (string.IsNullOrEmpty(trimmed))
                throw new ArgumentException($"Cannot infer output ARC path from '{inputDir}'. Specify an output path.", nameof(inputDir));
            return trimmed + ".arc";
        }

        public static string ResolveSafeExtractPath(string rootDir, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                throw new InvalidDataException("Entry path cannot be empty.");
            if (relativePath.IndexOf('\0') >= 0 || relativePath.IndexOf(':') >= 0)
                throw new InvalidDataException($"Unsafe entry path '{relativePath}'.");
            if (relativePath.StartsWith("/") || relativePath.StartsWith("\\") || Path.IsPathRooted(relativePath))
                throw new InvalidDataException($"Entry path '{relativePath}' must be relative.");

            var segments = relativePath.Split(new[] { '/', '\\' }, StringSplitOptions.None);
            if (segments.Length == 0)
                throw new InvalidDataException($"Entry path '{relativePath}' is empty.");

            var combined = rootDir;
            foreach (var segment in segments)
            {
                if (string.IsNullOrEmpty(segment) || segment == "." || segment == "..")
                    throw new InvalidDataException($"Unsafe path segment in '{relativePath}'.");
                combined = Path.Combine(combined, segment);
            }

            var rootFull = EnsureTrailingSeparator(Path.GetFullPath(rootDir));
            var destFull = Path.GetFullPath(combined);
            var comparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (!destFull.StartsWith(rootFull, comparison))
                throw new InvalidDataException($"Entry path '{relativePath}' escapes output directory.");

            return destFull;
        }

        public static string GetRelativePath(string rootDir, string fullPath)
        {
            var rootFull = EnsureTrailingSeparator(Path.GetFullPath(rootDir));
            var targetFull = Path.GetFullPath(fullPath);
            var comparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (!targetFull.StartsWith(rootFull, comparison))
                throw new InvalidOperationException($"Path '{fullPath}' is not inside '{rootDir}'.");
            return targetFull.Substring(rootFull.Length).Replace('\\', '/');
        }

        public static uint ParseHexUInt32(string value, string paramName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"Invalid {paramName}: value cannot be empty.", paramName);

            var trimmed = value.Trim();
            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                trimmed = trimmed.Substring(2);

            if (trimmed.Length == 0 || !uint.TryParse(trimmed, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
                throw new ArgumentException($"Invalid {paramName} hex value '{value}'.", paramName);

            return result;
        }

        public static uint ResolveTypeHash(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec))
                throw new ArgumentException("Resource type cannot be empty.", nameof(spec));

            var trimmed = spec.Trim();
            if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return ParseHexUInt32(trimmed, nameof(spec));

            if (trimmed.StartsWith("."))
                trimmed = trimmed.Substring(1);

            if (ArcResourceTypes.TryGetHash(trimmed, out var hash))
                return hash;

            foreach (var known in ArcResourceTypes.Known)
            {
                if (string.Equals(known.ClassName, trimmed, StringComparison.OrdinalIgnoreCase))
                    return known.Hash;
            }

            throw new ArgumentException($"Unknown resource type '{spec}'.", nameof(spec));
        }

        public static CompressionLevel ParseCompressionLevel(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return CompressionLevel.Optimal;

            switch (value!.Trim().ToLowerInvariant())
            {
                case "optimal":
                    return CompressionLevel.Optimal;
                case "fastest":
                    return CompressionLevel.Fastest;
                case "none":
                    return CompressionLevel.NoCompression;
                default:
                    throw new ArgumentException($"Unknown compression level '{value}'. Expected optimal, fastest, or none.", nameof(value));
            }
        }

        public static bool MatchesWildcard(string text, string pattern)
        {
            int ti = 0;
            int pi = 0;
            int starIdx = -1;
            int matchIdx = 0;

            while (ti < text.Length)
            {
                if (pi < pattern.Length &&
                    (pattern[pi] == '?' || char.ToUpperInvariant(pattern[pi]) == char.ToUpperInvariant(text[ti])))
                {
                    ti++;
                    pi++;
                }
                else if (pi < pattern.Length && pattern[pi] == '*')
                {
                    starIdx = pi;
                    matchIdx = ti;
                    pi++;
                }
                else if (starIdx != -1)
                {
                    pi = starIdx + 1;
                    matchIdx++;
                    ti = matchIdx;
                }
                else
                {
                    return false;
                }
            }

            while (pi < pattern.Length && pattern[pi] == '*')
                pi++;

            return pi == pattern.Length;
        }

        public static bool MatchesFilter(
            ArcEntry entry,
            string? filterPattern,
            uint? typeHashFilter,
            IReadOnlyList<string>? explicitEntries)
        {
            if (typeHashFilter.HasValue && entry.TypeHash != typeHashFilter.Value)
                return false;

            var fullPath = NormalizeArcPath(entry.FullPath);
            var rawPath = NormalizeArcPath(entry.Path);

            if (!string.IsNullOrEmpty(filterPattern))
            {
                var normFilter = NormalizeArcPath(filterPattern!);
                if (normFilter.IndexOf('*') >= 0 || normFilter.IndexOf('?') >= 0)
                {
                    if (!MatchesWildcard(fullPath, normFilter))
                        return false;
                }
                else if (fullPath.IndexOf(normFilter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            if (explicitEntries != null && explicitEntries.Count > 0)
            {
                var anyMatched = false;
                for (var i = 0; i < explicitEntries.Count; i++)
                {
                    var selector = explicitEntries[i];
                    if (string.IsNullOrEmpty(selector))
                        continue;

                    var normSelector = NormalizeArcPath(selector);
                    if (normSelector.IndexOf('*') >= 0 || normSelector.IndexOf('?') >= 0)
                    {
                        if (MatchesWildcard(fullPath, normSelector))
                        {
                            anyMatched = true;
                            break;
                        }
                    }
                    else if (string.Equals(fullPath, normSelector, StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(rawPath, normSelector, StringComparison.OrdinalIgnoreCase))
                    {
                        anyMatched = true;
                        break;
                    }
                }

                if (!anyMatched)
                    return false;
            }

            return true;
        }

        public static void List(string archivePath, ArcListOptions options, TextWriter output)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (output == null)
                throw new ArgumentNullException(nameof(output));
            if (!File.Exists(archivePath))
                throw new FileNotFoundException($"Archive not found: '{archivePath}'.", archivePath);
            if (options.Json && options.PathsOnly)
                throw new ArgumentException("--json and --paths-only cannot be used together.");

            uint? typeHashFilter = string.IsNullOrWhiteSpace(options.Type)
                ? (uint?)null
                : ResolveTypeHash(options.Type!);

            var arc = new ArcFile(archivePath);
            var matched = new List<IndexedArcEntry>();
            for (var i = 0; i < arc.Count; i++)
            {
                var entry = arc[i];
                if (MatchesFilter(entry, options.Filter, typeHashFilter, null))
                    matched.Add(new IndexedArcEntry(i, entry));
            }

            if (options.Json)
            {
                var dto = new ListOutputDto
                {
                    Archive = archivePath,
                    Version = arc.Version,
                    Count = arc.Count,
                    Matched = matched.Count,
                    Entries = new List<ListEntryDto>(matched.Count)
                };
                foreach (var item in matched)
                {
                    var e = item.Entry;
                    dto.Entries.Add(new ListEntryDto
                    {
                        Index = item.Index,
                        Path = e.Path,
                        Extension = e.Extension,
                        FullPath = e.FullPath,
                        TypeHash = $"0x{e.TypeHash:X8}",
                        TypeName = e.ResourceType?.ClassName,
                        CompressedSize = e.CompressedSize,
                        DecompressedSize = e.DecompressedSize,
                        Flags = $"0x{e.Flags:X8}",
                        Offset = e.Offset
                    });
                }

                output.WriteLine(JsonSerializer.Serialize(dto, s_jsonOptions));
                return;
            }

            if (options.PathsOnly)
            {
                foreach (var item in matched)
                    output.WriteLine(item.Entry.FullPath);
                return;
            }

            WriteListTable(arc, matched, options.Filter != null || typeHashFilter.HasValue, output);
        }

        public static void Extract(string archivePath, ArcExtractOptions options, TextWriter output)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (output == null)
                throw new ArgumentNullException(nameof(output));
            if (!File.Exists(archivePath))
                throw new FileNotFoundException($"Archive not found: '{archivePath}'.", archivePath);

            uint? typeHashFilter = string.IsNullOrWhiteSpace(options.Type)
                ? (uint?)null
                : ResolveTypeHash(options.Type!);

            var outputDir = string.IsNullOrWhiteSpace(options.OutputDirectory)
                ? GetDefaultExtractDirectory(archivePath)
                : options.OutputDirectory!;

            var arc = new ArcFile(archivePath);
            var hasSelection = !string.IsNullOrEmpty(options.Filter) ||
                               typeHashFilter.HasValue ||
                               (options.Entries != null && options.Entries.Count > 0);

            var fullRoot = EnsureTrailingSeparator(Path.GetFullPath(outputDir));
            var comparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var selected = new List<PlannedExtractEntry>();
            for (var i = 0; i < arc.Count; i++)
            {
                var entry = arc[i];
                if (!MatchesFilter(entry, options.Filter, typeHashFilter, options.Entries))
                    continue;

                var relativeFile = NormalizeRelativeDiskPath(entry.FullPath);
                var destinationPath = ResolveSafeExtractPath(outputDir, relativeFile);
                if (seen.TryGetValue(destinationPath, out var prev))
                    throw new InvalidDataException($"Entries {prev} and {i} both extract to '{relativeFile}'.");

                seen.Add(destinationPath, i);
                for (var d = Path.GetDirectoryName(destinationPath);
                     !string.IsNullOrEmpty(d) && d!.Length >= fullRoot.Length && !string.Equals(EnsureTrailingSeparator(d), fullRoot, comparison);
                     d = Path.GetDirectoryName(d))
                {
                    dirs.Add(d);
                }

                selected.Add(new PlannedExtractEntry(i, entry, relativeFile, destinationPath));
            }

            foreach (var item in selected)
            {
                if (dirs.Contains(item.DestinationPath))
                    throw new InvalidDataException($"Entry {item.Index} ('{item.RelativeFile}') conflicts with a directory path of another entry.");
            }

            if (hasSelection && selected.Count == 0)
                throw new InvalidOperationException("No entries matched the specified filter/selection.");

            Directory.CreateDirectory(outputDir);

            long totalDecompressed = 0;
            var manifestEntries = new List<(ArcEntry Entry, string RelativeFile)>(selected.Count);
            var jsonEntries = options.Json ? new List<ExtractEntryDto>(selected.Count) : null;

            foreach (var item in selected)
            {
                var parent = Path.GetDirectoryName(item.DestinationPath);
                if (!string.IsNullOrEmpty(parent))
                    Directory.CreateDirectory(parent);

                var data = arc.GetFileData(item.Index).ToArray();
                File.WriteAllBytes(item.DestinationPath, data);
                totalDecompressed += data.Length;

                manifestEntries.Add((item.Entry, item.RelativeFile));
                if (jsonEntries != null)
                {
                    jsonEntries.Add(new ExtractEntryDto
                    {
                        Index = item.Index,
                        Path = item.Entry.Path,
                        FullPath = item.Entry.FullPath,
                        File = item.RelativeFile,
                        Size = data.Length,
                        TypeHash = $"0x{item.Entry.TypeHash:X8}",
                        Flags = $"0x{item.Entry.Flags:X8}"
                    });
                }
            }

            string? manifestOutPath = null;
            if (!options.NoManifest)
            {
                manifestOutPath = Path.Combine(outputDir, ArcManifest.DefaultFileName);
                var manifest = ArcManifest.FromEntries(arc.Version, manifestEntries);
                manifest.Save(manifestOutPath);
            }

            if (options.Json)
            {
                var dto = new ExtractOutputDto
                {
                    Archive = archivePath,
                    OutputDirectory = outputDir,
                    Extracted = selected.Count,
                    TotalEntries = arc.Count,
                    DecompressedBytes = totalDecompressed,
                    Manifest = manifestOutPath,
                    Entries = jsonEntries
                };
                output.WriteLine(JsonSerializer.Serialize(dto, s_jsonOptions));
            }
            else if (!options.Quiet)
            {
                output.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Extracted {0} {1} ({2} bytes) to {3}",
                    selected.Count,
                    selected.Count == 1 ? "entry" : "entries",
                    totalDecompressed,
                    outputDir));
            }
        }

        public static void Pack(string inputDir, string? outputPath, ArcPackOptions options, TextWriter output)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (output == null)
                throw new ArgumentNullException(nameof(output));
            if (!Directory.Exists(inputDir))
                throw new DirectoryNotFoundException($"Directory not found: '{inputDir}'.");
            if ((options.DefaultFlags & ~ArcEntry.FlagsMask) != 0)
                throw new ArgumentException($"Invalid ARC flags 0x{options.DefaultFlags:X8}; only the top 3 bits (0xE0000000) may be set.");

            var resolvedOutputPath = string.IsNullOrWhiteSpace(outputPath)
                ? GetDefaultPackOutputPath(inputDir)
                : outputPath!;

            string? manifestPath = null;
            if (!options.NoManifest)
            {
                if (!string.IsNullOrWhiteSpace(options.ManifestPath))
                {
                    if (!File.Exists(options.ManifestPath))
                        throw new FileNotFoundException($"ARC manifest not found: '{options.ManifestPath}'.", options.ManifestPath);
                    manifestPath = options.ManifestPath;
                }
                else
                {
                    var candidate = Path.Combine(inputDir, ArcManifest.DefaultFileName);
                    if (File.Exists(candidate))
                        manifestPath = candidate;
                }
            }

            ArcFile? baseArc = null;
            ArcFile.Builder? baseBuilder = null;
            if (!string.IsNullOrWhiteSpace(options.BaseArchivePath))
            {
                if (!File.Exists(options.BaseArchivePath))
                    throw new FileNotFoundException($"Base archive not found: '{options.BaseArchivePath}'.", options.BaseArchivePath);

                baseArc = new ArcFile(options.BaseArchivePath!);
                baseBuilder = baseArc.ToBuilder();
            }

            var builder = new ArcFile.Builder
            {
                CompressionLevel = options.CompressionLevel
            };
            if (baseArc != null)
                builder.Version = baseArc.Version;

            var reusedStreams = 0;
            var expected = new List<ExpectedArcEntry>();
            if (manifestPath != null)
            {
                PackFromManifest(inputDir, manifestPath, builder, expected, options, baseArc, baseBuilder, ref reusedStreams);
            }
            else
            {
                AddDirectoryEntries(inputDir, builder, expected, options.DefaultFlags, null, null, baseArc, baseBuilder, ref reusedStreams);
            }

            var arc = builder.ToArcFile();

            var outDir = Path.GetDirectoryName(resolvedOutputPath);
            if (!string.IsNullOrEmpty(outDir))
                Directory.CreateDirectory(outDir);

            File.WriteAllBytes(resolvedOutputPath, arc.Data.ToArray());

            if (options.Verify)
                VerifyPackedArchive(resolvedOutputPath, builder.Version, expected);

            if (options.Json)
            {
                var dto = new PackOutputDto
                {
                    InputDirectory = inputDir,
                    OutputArchive = resolvedOutputPath,
                    Version = arc.Version,
                    Entries = arc.Count,
                    ArchiveBytes = arc.Data.Length,
                    Manifest = manifestPath,
                    BaseArchive = string.IsNullOrWhiteSpace(options.BaseArchivePath) ? null : options.BaseArchivePath,
                    ReusedStreams = reusedStreams,
                    Verified = options.Verify
                };
                output.WriteLine(JsonSerializer.Serialize(dto, s_jsonOptions));
            }
            else if (!options.Quiet)
            {
                var details = new List<string>(3)
                {
                    string.Format(CultureInfo.InvariantCulture, "{0} bytes", arc.Data.Length)
                };
                if (baseArc != null)
                    details.Add(string.Format(CultureInfo.InvariantCulture, "{0} reused from base", reusedStreams));
                if (options.Verify)
                    details.Add("verified");

                output.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "Packed {0} {1} ({2}) to {3}",
                    arc.Count,
                    arc.Count == 1 ? "entry" : "entries",
                    string.Join(", ", details),
                    resolvedOutputPath));
            }
        }

        private static void PackFromManifest(
            string inputDir,
            string manifestPath,
            ArcFile.Builder builder,
            List<ExpectedArcEntry> expected,
            ArcPackOptions options,
            ArcFile? baseArc,
            ArcFile.Builder? baseBuilder,
            ref int reusedStreams)
        {
            var manifest = ArcManifest.Load(manifestPath);
            builder.Version = manifest.Version;

            var pathComparer = Path.DirectorySeparatorChar == '\\'
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;
            var seenFiles = new HashSet<string>(pathComparer);

            for (var i = 0; i < manifest.Entries.Count; i++)
            {
                var entry = manifest.Entries[i];
                if (entry == null)
                    throw new InvalidDataException($"ARC manifest entry {i} is null.");

                var typeHash = ResolveManifestTypeHash(entry, i);
                var flags = !string.IsNullOrWhiteSpace(entry.Flags)
                    ? ParseHexUInt32(entry.Flags!, $"entries[{i}].flags")
                    : options.DefaultFlags;
                if ((flags & ~ArcEntry.FlagsMask) != 0)
                    throw new InvalidDataException($"ARC manifest entry {i} has invalid flags 0x{flags:X8}.");

                string arcPath;
                if (!string.IsNullOrWhiteSpace(entry.Path))
                {
                    arcPath = NormalizeArcPath(entry.Path!);
                }
                else if (!string.IsNullOrWhiteSpace(entry.File))
                {
                    if (!TrySplitExtension(entry.File!, out var stem, out _))
                        throw new InvalidDataException($"ARC manifest entry {i} has no path and file '{entry.File}' has no extension.");
                    arcPath = NormalizeArcPath(stem);
                }
                else
                {
                    throw new InvalidDataException($"ARC manifest entry {i} must specify 'path' or 'file'.");
                }

                var relFile = !string.IsNullOrWhiteSpace(entry.File)
                    ? NormalizeRelativeDiskPath(entry.File!)
                    : $"{arcPath.Replace('\\', '/')}.{ArcResourceTypes.GetExtension(typeHash)}";

                var fullDiskPath = ResolveSafeExtractPath(inputDir, relFile);
                if (!File.Exists(fullDiskPath))
                    throw new FileNotFoundException($"Manifest entry file not found: '{fullDiskPath}'.", fullDiskPath);

                seenFiles.Add(fullDiskPath);
                var bytes = File.ReadAllBytes(fullDiskPath);
                AddOrReuseEntry(builder, expected, arcPath, typeHash, flags, bytes, baseArc, baseBuilder, ref reusedStreams);
            }

            if (options.IncludeUnlisted)
            {
                AddDirectoryEntries(
                    inputDir,
                    builder,
                    expected,
                    options.DefaultFlags,
                    seenFiles,
                    Path.GetFullPath(manifestPath),
                    baseArc,
                    baseBuilder,
                    ref reusedStreams);
            }
        }

        private static uint ResolveManifestTypeHash(ArcManifestEntry entry, int index)
        {
            if (!string.IsNullOrWhiteSpace(entry.TypeHash))
                return ParseHexUInt32(entry.TypeHash!, $"entries[{index}].typeHash");

            if (!string.IsNullOrWhiteSpace(entry.Extension))
                return ArcResourceTypes.GetHash(entry.Extension!);

            if (!string.IsNullOrWhiteSpace(entry.File) && TrySplitExtension(entry.File!, out _, out var ext))
                return ArcResourceTypes.GetHash(ext);

            throw new InvalidDataException($"ARC manifest entry {index} must specify 'typeHash', 'extension', or a typed 'file' extension.");
        }

        private static void AddDirectoryEntries(
            string inputDir,
            ArcFile.Builder builder,
            List<ExpectedArcEntry> expected,
            uint defaultFlags,
            HashSet<string>? alreadyIncludedFullPaths,
            string? explicitManifestFullPath,
            ArcFile? baseArc,
            ArcFile.Builder? baseBuilder,
            ref int reusedStreams)
        {
            var allFiles = Directory.GetFiles(inputDir, "*", SearchOption.AllDirectories);
            var candidates = new List<(string FullPath, string RelativePath)>();

            var pathComparer = Path.DirectorySeparatorChar == '\\'
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;

            for (var i = 0; i < allFiles.Length; i++)
            {
                var fullPath = Path.GetFullPath(allFiles[i]);
                if (explicitManifestFullPath != null && pathComparer.Equals(fullPath, explicitManifestFullPath))
                    continue;
                if (alreadyIncludedFullPaths != null && alreadyIncludedFullPaths.Contains(fullPath))
                    continue;

                var relPath = GetRelativePath(inputDir, fullPath);
                if (string.Equals(relPath, ArcManifest.DefaultFileName, StringComparison.OrdinalIgnoreCase))
                    continue;

                candidates.Add((fullPath, relPath));
            }

            candidates.Sort((a, b) =>
            {
                var cmp = StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath);
                return cmp != 0 ? cmp : StringComparer.Ordinal.Compare(a.RelativePath, b.RelativePath);
            });

            foreach (var item in candidates)
            {
                if (!TrySplitExtension(item.RelativePath, out var stem, out var ext))
                    throw new InvalidDataException($"Cannot determine ARC resource type for '{item.RelativePath}' (missing extension).");

                if (!ArcResourceTypes.TryGetHash(ext, out var typeHash))
                    throw new InvalidDataException($"Unknown resource extension '.{ext}' for '{item.RelativePath}'.");

                var arcPath = NormalizeArcPath(stem);
                var bytes = File.ReadAllBytes(item.FullPath);
                AddOrReuseEntry(builder, expected, arcPath, typeHash, defaultFlags, bytes, baseArc, baseBuilder, ref reusedStreams);
            }
        }

        private static void AddOrReuseEntry(
            ArcFile.Builder builder,
            List<ExpectedArcEntry> expected,
            string arcPath,
            uint typeHash,
            uint flags,
            byte[] bytes,
            ArcFile? baseArc,
            ArcFile.Builder? baseBuilder,
            ref int reusedStreams)
        {
            if (baseArc != null && baseBuilder != null)
            {
                var baseIdx = baseArc.IndexOf(arcPath, typeHash);
                if (baseIdx != -1 &&
                    baseArc[baseIdx].DecompressedSize == bytes.Length &&
                    bytes.AsSpan().SequenceEqual(baseArc.GetFileData(baseIdx).Span))
                {
                    var reused = baseBuilder.Entries[baseIdx];
                    reused.Path = arcPath;
                    reused.Flags = flags;
                    builder.Entries.Add(reused);
                    reusedStreams++;
                    expected.Add(new ExpectedArcEntry(arcPath, typeHash, flags, bytes));
                    return;
                }
            }

            var added = builder.Add(arcPath, typeHash, bytes);
            added.Flags = flags;
            expected.Add(new ExpectedArcEntry(arcPath, typeHash, flags, bytes));
        }

        private static void VerifyPackedArchive(
            string outputPath,
            ushort expectedVersion,
            IReadOnlyList<ExpectedArcEntry> expected)
        {
            var reloaded = new ArcFile(outputPath);
            if (reloaded.Version != expectedVersion)
                throw new InvalidDataException($"Verification failed: expected ARC version {expectedVersion}, got {reloaded.Version}.");
            if (reloaded.Count != expected.Count)
                throw new InvalidDataException($"Verification failed: expected {expected.Count} entries, got {reloaded.Count}.");

            for (var i = 0; i < expected.Count; i++)
            {
                var exp = expected[i];
                var act = reloaded[i];
                if (!string.Equals(act.Path, exp.Path, StringComparison.Ordinal))
                    throw new InvalidDataException($"Verification failed at entry {i}: expected path '{exp.Path}', got '{act.Path}'.");
                if (act.TypeHash != exp.TypeHash)
                    throw new InvalidDataException($"Verification failed at entry {i} ({act.FullPath}): expected typeHash 0x{exp.TypeHash:X8}, got 0x{act.TypeHash:X8}.");
                if (act.Flags != exp.Flags)
                    throw new InvalidDataException($"Verification failed at entry {i} ({act.FullPath}): expected flags 0x{exp.Flags:X8}, got 0x{act.Flags:X8}.");
                if (act.DecompressedSize != exp.Data.Length)
                    throw new InvalidDataException($"Verification failed at entry {i} ({act.FullPath}): expected size {exp.Data.Length}, got {act.DecompressedSize}.");

                var actualData = reloaded.GetFileData(i);
                if (!actualData.Span.SequenceEqual(exp.Data))
                    throw new InvalidDataException($"Verification failed at entry {i} ({act.FullPath}): decompressed contents differ.");
            }
        }

        private static void WriteListTable(
            ArcFile arc,
            IReadOnlyList<IndexedArcEntry> matched,
            bool isFiltered,
            TextWriter output)
        {
            var idxWidth = "Index".Length;
            var cmpWidth = "Compressed".Length;
            var decWidth = "Decompressed".Length;
            var typeWidth = "Type".Length;

            long totalCompressed = 0;
            long totalDecompressed = 0;

            var rows = new List<(string Index, string Offset, string Compressed, string Decompressed, string Flags, string TypeHash, string TypeName, string Path)>(matched.Count);
            foreach (var item in matched)
            {
                var e = item.Entry;
                var idxStr = item.Index.ToString(CultureInfo.InvariantCulture);
                var offStr = $"0x{e.Offset:X8}";
                var cmpStr = e.CompressedSize.ToString(CultureInfo.InvariantCulture);
                var decStr = e.DecompressedSize.ToString(CultureInfo.InvariantCulture);
                var flgStr = $"0x{e.Flags:X8}";
                var hashStr = $"0x{e.TypeHash:X8}";
                var typeStr = e.ResourceType?.ClassName ?? "(unknown)";

                idxWidth = Math.Max(idxWidth, idxStr.Length);
                cmpWidth = Math.Max(cmpWidth, cmpStr.Length);
                decWidth = Math.Max(decWidth, decStr.Length);
                typeWidth = Math.Max(typeWidth, typeStr.Length);

                totalCompressed += e.CompressedSize;
                totalDecompressed += e.DecompressedSize;

                rows.Add((idxStr, offStr, cmpStr, decStr, flgStr, hashStr, typeStr, e.FullPath));
            }

            var header = string.Format(
                CultureInfo.InvariantCulture,
                "{0}  {1,-10}  {2}  {3}  {4,-10}  {5,-10}  {6}  {7}",
                "Index".PadLeft(idxWidth),
                "Offset",
                "Compressed".PadLeft(cmpWidth),
                "Decompressed".PadLeft(decWidth),
                "Flags",
                "TypeHash",
                "Type".PadRight(typeWidth),
                "Path");
            output.WriteLine(header);
            output.WriteLine(new string('-', header.Length));

            foreach (var r in rows)
            {
                output.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}  {1,-10}  {2}  {3}  {4,-10}  {5,-10}  {6}  {7}",
                    r.Index.PadLeft(idxWidth),
                    r.Offset,
                    r.Compressed.PadLeft(cmpWidth),
                    r.Decompressed.PadLeft(decWidth),
                    r.Flags,
                    r.TypeHash,
                    r.TypeName.PadRight(typeWidth),
                    r.Path));
            }

            if (isFiltered)
            {
                output.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} of {1} {2} ({3} compressed / {4} decompressed bytes), ARC v{5}",
                    matched.Count,
                    arc.Count,
                    arc.Count == 1 ? "entry" : "entries",
                    totalCompressed,
                    totalDecompressed,
                    arc.Version));
            }
            else
            {
                output.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1} ({2} compressed / {3} decompressed bytes), ARC v{4}",
                    arc.Count,
                    arc.Count == 1 ? "entry" : "entries",
                    totalCompressed,
                    totalDecompressed,
                    arc.Version));
            }
        }

        private static bool TrySplitExtension(string path, out string stem, out string extension)
        {
            var dot = path.LastIndexOf('.');
            var sep = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            if (dot == -1 || dot < sep || dot == path.Length - 1)
            {
                stem = path;
                extension = string.Empty;
                return false;
            }

            stem = path.Substring(0, dot);
            extension = path.Substring(dot + 1);
            return true;
        }

        private static string EnsureTrailingSeparator(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            var last = path[path.Length - 1];
            if (last == Path.DirectorySeparatorChar || last == Path.AltDirectorySeparatorChar)
                return path;

            return path + Path.DirectorySeparatorChar;
        }

        private readonly struct IndexedArcEntry
        {
            public int Index { get; }
            public ArcEntry Entry { get; }

            public IndexedArcEntry(int index, ArcEntry entry)
            {
                Index = index;
                Entry = entry;
            }
        }

        private readonly struct PlannedExtractEntry
        {
            public int Index { get; }
            public ArcEntry Entry { get; }
            public string RelativeFile { get; }
            public string DestinationPath { get; }

            public PlannedExtractEntry(int index, ArcEntry entry, string relativeFile, string destinationPath)
            {
                Index = index;
                Entry = entry;
                RelativeFile = relativeFile;
                DestinationPath = destinationPath;
            }
        }

        private readonly struct ExpectedArcEntry
        {
            public string Path { get; }
            public uint TypeHash { get; }
            public uint Flags { get; }
            public byte[] Data { get; }

            public ExpectedArcEntry(string path, uint typeHash, uint flags, byte[] data)
            {
                Path = path;
                TypeHash = typeHash;
                Flags = flags;
                Data = data;
            }
        }

        private sealed class ListOutputDto
        {
            public string? Archive { get; set; }
            public ushort Version { get; set; }
            public int Count { get; set; }
            public int Matched { get; set; }
            public List<ListEntryDto>? Entries { get; set; }
        }

        private sealed class ListEntryDto
        {
            public int Index { get; set; }
            public string? Path { get; set; }
            public string? Extension { get; set; }
            public string? FullPath { get; set; }
            public string? TypeHash { get; set; }
            public string? TypeName { get; set; }
            public int CompressedSize { get; set; }
            public int DecompressedSize { get; set; }
            public string? Flags { get; set; }
            public int Offset { get; set; }
        }

        private sealed class ExtractOutputDto
        {
            public string? Archive { get; set; }
            public string? OutputDirectory { get; set; }
            public int Extracted { get; set; }
            public int TotalEntries { get; set; }
            public long DecompressedBytes { get; set; }
            public string? Manifest { get; set; }
            public List<ExtractEntryDto>? Entries { get; set; }
        }

        private sealed class ExtractEntryDto
        {
            public int Index { get; set; }
            public string? Path { get; set; }
            public string? FullPath { get; set; }
            public string? File { get; set; }
            public int Size { get; set; }
            public string? TypeHash { get; set; }
            public string? Flags { get; set; }
        }

        private sealed class PackOutputDto
        {
            public string? InputDirectory { get; set; }
            public string? OutputArchive { get; set; }
            public ushort Version { get; set; }
            public int Entries { get; set; }
            public int ArchiveBytes { get; set; }
            public string? Manifest { get; set; }
            public string? BaseArchive { get; set; }
            public int ReusedStreams { get; set; }
            public bool Verified { get; set; }
        }
    }
}
