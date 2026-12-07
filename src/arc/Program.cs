using System;
using System.ComponentModel;
using System.IO;
using IntelOrca.Biohazard.Mt.Arc;
using Spectre.Console;
using Spectre.Console.Cli;

namespace IntelOrca.Biohazard.Arc
{
    public sealed class ArcCliIo
    {
        public static ArcCliIo Standard => new ArcCliIo(Console.Out, Console.Error);

        public ArcCliIo(TextWriter output, TextWriter error)
        {
            Out = output ?? throw new ArgumentNullException(nameof(output));
            Error = error ?? throw new ArgumentNullException(nameof(error));
        }

        public TextWriter Out { get; }
        public TextWriter Error { get; }
    }

    public static class Program
    {
        public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

        public static int Run(string[] args, TextWriter output, TextWriter error)
        {
            var io = new ArcCliIo(output, error);
            if (args == null || args.Length == 0)
            {
                CreateApp(io).Run(new[] { "--help" });
                return 1;
            }

            try
            {
                return CreateApp(io).Run(args);
            }
            catch (Exception ex)
            {
                io.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        }

        public static CommandApp CreateApp(ArcCliIo? io = null)
        {
            io ??= ArcCliIo.Standard;

            var console = AnsiConsole.Create(new AnsiConsoleSettings
            {
                Ansi = AnsiSupport.No,
                ColorSystem = ColorSystemSupport.NoColors,
                Out = new AnsiConsoleOutput(io.Out),
                Interactive = InteractionSupport.No
            });

            var app = new CommandApp();
            app.Configure(config =>
            {
                config.SetApplicationName("arc");
                config.SetApplicationVersion("1.0.0");
                config.ConfigureConsole(console);
                config.PropagateExceptions();

                config.AddCommand<ListCommand>("list")
                    .WithData(io)
                    .WithDescription("List entries inside an MT Framework ARC v7 archive")
                    .WithExample(new[] { "list", "loctbl.arc" })
                    .WithExample(new[] { "list", "tr02.arc", "--type", "bes2", "--json" });

                config.AddCommand<ExtractCommand>("extract")
                    .WithData(io)
                    .WithDescription("Extract entries from an MT Framework ARC v7 archive")
                    .WithExample(new[] { "extract", "loctbl.arc", "-o", "loctbl" })
                    .WithExample(new[] { "extract", "tr02.arc", "-o", "out", "--filter", "*tr02*" });

                config.AddCommand<PackCommand>("pack")
                    .WithData(io)
                    .WithDescription("Pack a directory into an MT Framework ARC v7 archive")
                    .WithExample(new[] { "pack", "loctbl", "loctbl.arc" })
                    .WithExample(new[] { "pack", "loctbl", "loctbl.arc", "--base", "orig.arc", "--verify" });
            });
            return app;
        }
    }

    internal sealed class ListCommand : Command<ListCommand.Settings>
    {
        public sealed class Settings : CommandSettings
        {
            [CommandArgument(0, "<archive>")]
            [Description("Input .arc archive")]
            public string ArchivePath { get; set; } = string.Empty;

            [CommandOption("-f|--filter <pattern>")]
            [Description("Filter entries by wildcard (*, ?) or substring")]
            public string? Filter { get; set; }

            [CommandOption("-t|--type <type>")]
            [Description("Filter entries by resource extension, class name, or hex type hash")]
            public string? Type { get; set; }

            [CommandOption("--json")]
            [Description("Output listing as JSON")]
            public bool Json { get; set; }

            [CommandOption("--paths-only")]
            [Description("Output matching entry paths one per line")]
            public bool PathsOnly { get; set; }
        }

        public override int Execute(CommandContext context, Settings settings)
        {
            var io = context.Data as ArcCliIo ?? ArcCliIo.Standard;
            ArcTool.List(settings.ArchivePath, new ArcListOptions
            {
                Filter = settings.Filter,
                Type = settings.Type,
                Json = settings.Json,
                PathsOnly = settings.PathsOnly
            }, io.Out);
            return 0;
        }
    }

    internal sealed class ExtractCommand : Command<ExtractCommand.Settings>
    {
        public sealed class Settings : CommandSettings
        {
            [CommandArgument(0, "<archive>")]
            [Description("Input .arc archive")]
            public string ArchivePath { get; set; } = string.Empty;

            [CommandArgument(1, "[entries]")]
            [Description("Optional entry paths or wildcard patterns to extract")]
            public string[]? Entries { get; set; }

            [CommandOption("-o|--output <dir>")]
            [Description("Output directory (defaults to archive stem in working directory)")]
            public string? OutputDirectory { get; set; }

            [CommandOption("-f|--filter <pattern>")]
            [Description("Filter entries by wildcard (*, ?) or substring")]
            public string? Filter { get; set; }

            [CommandOption("-t|--type <type>")]
            [Description("Filter entries by resource extension, class name, or hex type hash")]
            public string? Type { get; set; }

            [CommandOption("--no-manifest")]
            [Description("Do not write .arc-manifest.json in the output directory")]
            public bool NoManifest { get; set; }

            [CommandOption("-q|--quiet")]
            [Description("Suppress summary output")]
            public bool Quiet { get; set; }

            [CommandOption("--json")]
            [Description("Output extraction summary as JSON")]
            public bool Json { get; set; }
        }

        public override int Execute(CommandContext context, Settings settings)
        {
            var io = context.Data as ArcCliIo ?? ArcCliIo.Standard;
            ArcTool.Extract(settings.ArchivePath, new ArcExtractOptions
            {
                OutputDirectory = settings.OutputDirectory,
                Filter = settings.Filter,
                Type = settings.Type,
                Entries = settings.Entries,
                NoManifest = settings.NoManifest,
                Quiet = settings.Quiet,
                Json = settings.Json
            }, io.Out);
            return 0;
        }
    }

    internal sealed class PackCommand : Command<PackCommand.Settings>
    {
        public sealed class Settings : CommandSettings
        {
            [CommandArgument(0, "<dir>")]
            [Description("Input directory to pack")]
            public string InputDirectory { get; set; } = string.Empty;

            [CommandArgument(1, "[output]")]
            [Description("Output .arc archive path (defaults to <dir>.arc)")]
            public string? OutputPath { get; set; }

            [CommandOption("-m|--manifest <path>")]
            [Description("Path to an ARC manifest JSON file")]
            public string? ManifestPath { get; set; }

            [CommandOption("--base <archive>")]
            [Description("Original .arc archive to reuse unchanged compressed streams from (enables byte-identical repack)")]
            public string? BaseArchivePath { get; set; }

            [CommandOption("--no-manifest")]
            [Description("Ignore .arc-manifest.json even if present in the input directory")]
            public bool NoManifest { get; set; }

            [CommandOption("--include-unlisted")]
            [Description("Also include directory files not listed in the manifest")]
            public bool IncludeUnlisted { get; set; }

            [CommandOption("--flags <hex>")]
            [Description("Default entry flags in hex (top 3 bits, default 0x40000000)")]
            public string? Flags { get; set; }

            [CommandOption("--compression <level>")]
            [Description("Zlib compression level: optimal, fastest, or none")]
            public string? Compression { get; set; }

            [CommandOption("--verify")]
            [Description("Re-read the output archive and verify every entry matches byte-for-byte")]
            public bool Verify { get; set; }

            [CommandOption("-q|--quiet")]
            [Description("Suppress summary output")]
            public bool Quiet { get; set; }

            [CommandOption("--json")]
            [Description("Output pack summary as JSON")]
            public bool Json { get; set; }
        }

        public override int Execute(CommandContext context, Settings settings)
        {
            var io = context.Data as ArcCliIo ?? ArcCliIo.Standard;
            var defaultFlags = string.IsNullOrWhiteSpace(settings.Flags)
                ? ArcEntry.DefaultFlags
                : ArcTool.ParseHexUInt32(settings.Flags!, "flags");
            var compressionLevel = ArcTool.ParseCompressionLevel(settings.Compression);

            ArcTool.Pack(settings.InputDirectory, settings.OutputPath, new ArcPackOptions
            {
                ManifestPath = settings.ManifestPath,
                BaseArchivePath = settings.BaseArchivePath,
                NoManifest = settings.NoManifest,
                IncludeUnlisted = settings.IncludeUnlisted,
                DefaultFlags = defaultFlags,
                CompressionLevel = compressionLevel,
                Verify = settings.Verify,
                Quiet = settings.Quiet,
                Json = settings.Json
            }, io.Out);
            return 0;
        }
    }
}
