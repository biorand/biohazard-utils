using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IntelOrca.Biohazard.Mt.Arc;

namespace IntelOrca.Biohazard.Arc
{
    public sealed class ArcManifest
    {
        public const string DefaultFileName = ".arc-manifest.json";
        public const string ExpectedFormat = "biohazard-arc-manifest";
        public const int CurrentFormatVersion = 1;

        private static readonly JsonSerializerOptions s_writeOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private static readonly JsonSerializerOptions s_readOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        public string Format { get; set; } = ExpectedFormat;
        public int FormatVersion { get; set; } = CurrentFormatVersion;
        public ushort Version { get; set; } = ArcFile.DefaultVersion;
        public List<ArcManifestEntry> Entries { get; set; } = new List<ArcManifestEntry>();

        public static ArcManifest FromEntries(ushort version, IEnumerable<(ArcEntry Entry, string RelativeFile)> entries)
        {
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));

            var manifest = new ArcManifest
            {
                Format = ExpectedFormat,
                FormatVersion = CurrentFormatVersion,
                Version = version
            };

            foreach (var item in entries)
            {
                var entry = item.Entry;
                manifest.Entries.Add(new ArcManifestEntry
                {
                    Path = entry.Path,
                    TypeHash = $"0x{entry.TypeHash:X8}",
                    Extension = entry.Extension,
                    Flags = $"0x{entry.Flags:X8}",
                    File = item.RelativeFile.Replace('\\', '/')
                });
            }

            return manifest;
        }

        public void Save(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));

            var json = JsonSerializer.Serialize(this, s_writeOptions);
            File.WriteAllText(path, json + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        public static ArcManifest Load(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));

            var json = File.ReadAllText(path);
            var manifest = JsonSerializer.Deserialize<ArcManifest>(json, s_readOptions);
            if (manifest == null)
                throw new InvalidDataException($"ARC manifest '{path}' is empty or invalid.");

            if (!string.IsNullOrEmpty(manifest.Format) &&
                !string.Equals(manifest.Format, ExpectedFormat, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Unsupported ARC manifest format '{manifest.Format}'.");
            }

            if (manifest.FormatVersion != 0 && manifest.FormatVersion != CurrentFormatVersion)
                throw new InvalidDataException($"Unsupported ARC manifest formatVersion {manifest.FormatVersion}.");

            if (manifest.Version == 0)
                manifest.Version = ArcFile.DefaultVersion;
            else if (manifest.Version != ArcFile.DefaultVersion)
                throw new NotSupportedException($"ARC version {manifest.Version} is not supported.");

            if (manifest.Entries == null)
                throw new InvalidDataException($"ARC manifest '{path}' does not contain an entries array.");

            return manifest;
        }
    }

    public sealed class ArcManifestEntry
    {
        public string? Path { get; set; }
        public string? TypeHash { get; set; }
        public string? Extension { get; set; }
        public string? Flags { get; set; }
        public string? File { get; set; }
    }
}
