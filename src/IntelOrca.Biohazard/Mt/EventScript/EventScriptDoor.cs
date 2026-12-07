using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using IntelOrca.Biohazard.Mt.Arc;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// A destination `(roomId, entry)` pair targeted by a <c>.bes2</c> door opcode.
    /// </summary>
    public readonly struct EventScriptDoorTarget : IEquatable<EventScriptDoorTarget>
    {
        public ushort RoomId { get; }
        public byte Entry { get; }

        public EventScriptDoorTarget(ushort roomId, byte entry)
        {
            RoomId = roomId;
            Entry = entry;
        }

        public bool Equals(EventScriptDoorTarget other)
        {
            return RoomId == other.RoomId && Entry == other.Entry;
        }

        public override bool Equals(object? obj)
        {
            return obj is EventScriptDoorTarget other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (RoomId << 8) | Entry;
        }

        public static bool operator ==(EventScriptDoorTarget left, EventScriptDoorTarget right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(EventScriptDoorTarget left, EventScriptDoorTarget right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "room={0}, entry={1}", RoomId, Entry);
        }
    }

    /// <summary>
    /// Parameters for patching a door instruction, including optional per-target overrides for
    /// door model, direction, or camera cut conversion (<c>door</c> &lt;-&gt; <c>door_camera</c>).
    /// </summary>
    public readonly struct EventScriptDoorPatch : IEquatable<EventScriptDoorPatch>
    {
        public EventScriptDoorTarget Target { get; }
        public ushort? DoorModelId { get; }
        public ushort? DoorDirection { get; }
        public ushort? CameraCut { get; }
        public bool ClearCameraCut { get; }

        /// <summary>
        /// Optional expected current <see cref="EventScriptDoorTarget"/> of the door instruction being patched.
        /// When set, patching fails with <see cref="InvalidOperationException"/> before mutating any instruction
        /// if the target at the resolved door does not match.
        /// </summary>
        public EventScriptDoorTarget? ExpectedTarget { get; }

        public EventScriptDoorPatch(
            EventScriptDoorTarget target,
            ushort? doorModelId = null,
            ushort? doorDirection = null,
            ushort? cameraCut = null,
            bool clearCameraCut = false,
            EventScriptDoorTarget? expectedTarget = null)
        {
            if (cameraCut.HasValue && clearCameraCut)
                throw new ArgumentException("Cannot specify both cameraCut and clearCameraCut.", nameof(clearCameraCut));

            Target = target;
            DoorModelId = doorModelId;
            DoorDirection = doorDirection;
            CameraCut = cameraCut;
            ClearCameraCut = clearCameraCut;
            ExpectedTarget = expectedTarget;
        }

        public EventScriptDoorPatch(
            ushort targetRoomId,
            byte targetEntry,
            ushort? doorModelId = null,
            ushort? doorDirection = null,
            ushort? cameraCut = null,
            bool clearCameraCut = false,
            EventScriptDoorTarget? expectedTarget = null)
            : this(new EventScriptDoorTarget(targetRoomId, targetEntry), doorModelId, doorDirection, cameraCut, clearCameraCut, expectedTarget)
        {
        }

        public bool Equals(EventScriptDoorPatch other)
        {
            return Target.Equals(other.Target) &&
                   DoorModelId == other.DoorModelId &&
                   DoorDirection == other.DoorDirection &&
                   CameraCut == other.CameraCut &&
                   ClearCameraCut == other.ClearCameraCut &&
                   Nullable.Equals(ExpectedTarget, other.ExpectedTarget);
        }

        public override bool Equals(object? obj)
        {
            return obj is EventScriptDoorPatch other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = Target.GetHashCode();
                hash = (hash * 397) ^ DoorModelId.GetHashCode();
                hash = (hash * 397) ^ DoorDirection.GetHashCode();
                hash = (hash * 397) ^ CameraCut.GetHashCode();
                hash = (hash * 397) ^ ClearCameraCut.GetHashCode();
                hash = (hash * 397) ^ ExpectedTarget.GetHashCode();
                return hash;
            }
        }

        public static bool operator ==(EventScriptDoorPatch left, EventScriptDoorPatch right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(EventScriptDoorPatch left, EventScriptDoorPatch right)
        {
            return !left.Equals(right);
        }

        public override string ToString()
        {
            var text = Target.ToString();
            if (DoorModelId.HasValue)
                text += string.Format(CultureInfo.InvariantCulture, ", model={0}", DoorModelId.Value);
            if (DoorDirection.HasValue)
                text += string.Format(CultureInfo.InvariantCulture, ", dir={0}", DoorDirection.Value);
            if (ClearCameraCut)
                text += ", clearCameraCut=true";
            else if (CameraCut.HasValue)
                text += string.Format(CultureInfo.InvariantCulture, ", cut={0}", CameraCut.Value);
            if (ExpectedTarget.HasValue)
                text += string.Format(CultureInfo.InvariantCulture, ", expected=({0})", ExpectedTarget.Value);
            return text;
        }
    }

    /// <summary>
    /// Summary of a door instruction inside an <see cref="EventScriptFile"/> together with
    /// all trigger indices whose control-flow graph reaches it.
    /// </summary>
    public readonly struct EventScriptDoorInfo
    {
        public int InstructionIndex { get; }
        public int Offset { get; }
        public EventScriptOpcode Opcode { get; }
        public EventScriptDoorTarget Target { get; }
        public ushort TargetRoomId => Target.RoomId;
        public byte TargetEntry => Target.Entry;
        public ushort DoorModelId { get; }
        public ushort DoorDirection { get; }
        public ushort? CameraCut { get; }
        public IReadOnlyList<int> TriggerIndices { get; }

        internal EventScriptDoorInfo(int instructionIndex, EventScriptInstruction instruction, int[] triggerIndices)
        {
            InstructionIndex = instructionIndex;
            Offset = instruction.Offset;
            Opcode = instruction.Opcode;
            Target = instruction.DoorTarget;
            DoorModelId = instruction.DoorModelId;
            DoorDirection = instruction.DoorDirection;
            CameraCut = instruction.HasCameraCut ? (ushort?)instruction.CameraCut : null;
            TriggerIndices = triggerIndices;
        }

        public override string ToString()
        {
            var baseText = string.Format(
                CultureInfo.InvariantCulture,
                "0x{0:X4} {1} room={2}, entry={3}, model={4}, dir={5}",
                Offset,
                Opcode,
                TargetRoomId,
                TargetEntry,
                DoorModelId,
                DoorDirection);
            return CameraCut.HasValue
                ? string.Format(CultureInfo.InvariantCulture, "{0}, cut={1}", baseText, CameraCut.Value)
                : baseText;
        }
    }

    /// <summary>
    /// A rebuilt scene archive paired with its source path after patching a shared <c>.bes2</c> script.
    /// </summary>
    public readonly struct EventScriptPatchedSceneArc
    {
        public string SourcePath { get; }
        public string FileName { get; }
        public ArcFile Archive { get; }

        public EventScriptPatchedSceneArc(string sourcePath, ArcFile archive)
        {
            SourcePath = sourcePath ?? throw new ArgumentNullException(nameof(sourcePath));
            Archive = archive ?? throw new ArgumentNullException(nameof(archive));
            FileName = Path.GetFileName(sourcePath) ?? sourcePath;
        }
    }

    /// <summary>
    /// Helpers for locating, reading, and patching <c>.bes2</c> scripts packed inside
    /// <c>nativePC/arc/scene/*.arc</c> archives (including <c>bgchange.bct2</c> variant archives).
    /// </summary>
    public static class EventScriptSceneArc
    {
        public static uint EventScriptTypeHash { get; } = ArcResourceTypes.GetHash("bes2");

        public static string GetArchiveScriptPath(string scriptStem)
        {
            var stem = NormalizeScriptStem(scriptStem);
            return $"event\\{stem}.bes2";
        }

        public static string GetArchiveEntryPath(string scriptStem)
        {
            var stem = NormalizeScriptStem(scriptStem);
            return $"event\\{stem}";
        }

        public static bool ContainsScript(ArcFile arc, string scriptStem)
        {
            if (arc == null)
                throw new ArgumentNullException(nameof(arc));
            return arc.IndexOf(GetArchiveEntryPath(scriptStem), EventScriptTypeHash) != -1;
        }

        public static bool TryReadScript(ArcFile arc, string scriptStem, out EventScriptFile? script)
        {
            if (arc == null)
                throw new ArgumentNullException(nameof(arc));

            var index = arc.IndexOf(GetArchiveEntryPath(scriptStem), EventScriptTypeHash);
            if (index == -1)
            {
                script = null;
                return false;
            }

            script = new EventScriptFile(arc.GetFileData(index));
            return true;
        }

        public static EventScriptFile ReadScript(ArcFile arc, string scriptStem)
        {
            if (!TryReadScript(arc, scriptStem, out var script) || script == null)
                throw new ArgumentException($"Script '{GetArchiveScriptPath(scriptStem)}' not found in archive.", nameof(scriptStem));
            return script;
        }

        public static ArcFile ReplaceScript(ArcFile arc, string scriptStem, EventScriptFile script)
        {
            if (arc == null)
                throw new ArgumentNullException(nameof(arc));
            if (script == null)
                throw new ArgumentNullException(nameof(script));

            var index = arc.IndexOf(GetArchiveEntryPath(scriptStem), EventScriptTypeHash);
            if (index == -1)
                throw new ArgumentException($"Script '{GetArchiveScriptPath(scriptStem)}' not found in archive.", nameof(scriptStem));

            var builder = arc.ToBuilder();
            builder.Replace(index, script.Data);
            return builder.ToArcFile();
        }

        /// <summary>
        /// Returns all scene <c>.arc</c> paths under <paramref name="sceneArcDirectory"/> that pack
        /// <c>event\&lt;scriptStem&gt;.bes2</c> (the base room archive plus any <c>bgchange.bct2</c> variant archives).
        /// </summary>
        public static IReadOnlyList<string> FindSceneArcsContainingScript(string sceneArcDirectory, string scriptStem)
        {
            if (sceneArcDirectory == null)
                throw new ArgumentNullException(nameof(sceneArcDirectory));
            if (!Directory.Exists(sceneArcDirectory))
                throw new DirectoryNotFoundException($"Scene archive directory not found: '{sceneArcDirectory}'.");

            var entryPath = GetArchiveEntryPath(scriptStem);
            var arcFiles = Directory.GetFiles(sceneArcDirectory, "*.arc");
            Array.Sort(arcFiles, StringComparer.OrdinalIgnoreCase);

            var matches = new List<string>();
            foreach (var arcPath in arcFiles)
            {
                var arc = new ArcFile(arcPath);
                if (arc.IndexOf(entryPath, EventScriptTypeHash) != -1)
                    matches.Add(arcPath);
            }
            return matches;
        }

        /// <summary>
        /// Patches <c>event\&lt;scriptStem&gt;.bes2</c> inside a single scene <see cref="ArcFile"/>.
        /// </summary>
        /// <remarks>
        /// Many RE0 rooms share one canonical <c>.bes2</c> script across multiple <c>bgchange.bct2</c>
        /// variant archives. Prefer <see cref="PatchScriptInAllSceneArcs(string, string, Action{EventScriptFile.Builder})"/>
        /// or <see cref="PatchScriptInAllSceneArcs(string, string, string, Action{EventScriptFile.Builder})"/>
        /// when deploying patched scene archives so no variant archive is left stale.
        /// </remarks>
        public static ArcFile PatchDoorsInSceneArc(ArcFile arc, string scriptStem, Action<EventScriptFile.Builder> patchAction)
        {
            if (arc == null)
                throw new ArgumentNullException(nameof(arc));
            if (patchAction == null)
                throw new ArgumentNullException(nameof(patchAction));

            var script = ReadScript(arc, scriptStem);
            var builder = script.ToBuilder();
            patchAction(builder);
            return ReplaceScript(arc, scriptStem, builder.ToEventScriptFile());
        }

        /// <summary>
        /// Locates every scene <c>.arc</c> under <paramref name="sceneArcDirectory"/> containing
        /// <c>event\&lt;scriptStem&gt;.bes2</c> (including <c>bgchange.bct2</c> variant archives),
        /// verifies that all copies are byte-identical, applies <paramref name="patchAction"/> once,
        /// and replaces the script in every sharing archive while preserving all untouched compressed streams.
        /// </summary>
        public static IReadOnlyList<EventScriptPatchedSceneArc> PatchScriptInAllSceneArcs(
            string sceneArcDirectory,
            string scriptStem,
            Action<EventScriptFile.Builder> patchAction)
        {
            if (sceneArcDirectory == null)
                throw new ArgumentNullException(nameof(sceneArcDirectory));
            if (!Directory.Exists(sceneArcDirectory))
                throw new DirectoryNotFoundException($"Scene archive directory not found: '{sceneArcDirectory}'.");
            if (patchAction == null)
                throw new ArgumentNullException(nameof(patchAction));

            var entryPath = GetArchiveEntryPath(scriptStem);
            var arcFiles = Directory.GetFiles(sceneArcDirectory, "*.arc");
            Array.Sort(arcFiles, StringComparer.OrdinalIgnoreCase);

            var matched = new List<MatchedSceneArc>();
            foreach (var arcPath in arcFiles)
            {
                var arc = new ArcFile(arcPath);
                var entryIndex = arc.IndexOf(entryPath, EventScriptTypeHash);
                if (entryIndex != -1)
                    matched.Add(new MatchedSceneArc(arcPath, arc, entryIndex));
            }

            if (matched.Count == 0)
                throw new FileNotFoundException($"No scene archive in '{sceneArcDirectory}' contains script '{GetArchiveScriptPath(scriptStem)}'.");

            var baselineData = matched[0].Archive.GetFileData(matched[0].EntryIndex);
            for (var i = 1; i < matched.Count; i++)
            {
                var copyData = matched[i].Archive.GetFileData(matched[i].EntryIndex);
                if (!baselineData.Span.SequenceEqual(copyData.Span))
                {
                    throw new InvalidDataException(
                        $"Script '{GetArchiveScriptPath(scriptStem)}' differs between '{Path.GetFileName(matched[0].Path)}' ({baselineData.Length} bytes) and '{Path.GetFileName(matched[i].Path)}' ({copyData.Length} bytes).");
                }
            }

            var script = new EventScriptFile(baselineData);
            var builder = script.ToBuilder();
            patchAction(builder);
            var patchedScript = builder.ToEventScriptFile();

            var result = new List<EventScriptPatchedSceneArc>(matched.Count);
            foreach (var item in matched)
            {
                var arcBuilder = item.Archive.ToBuilder();
                arcBuilder.Replace(item.EntryIndex, patchedScript.Data);
                result.Add(new EventScriptPatchedSceneArc(item.Path, arcBuilder.ToArcFile()));
            }
            return result;
        }

        /// <summary>
        /// Locates every scene <c>.arc</c> under <paramref name="sceneArcDirectory"/> containing
        /// <c>event\&lt;scriptStem&gt;.bes2</c>, verifies all copies are byte-identical, applies
        /// <paramref name="patchAction"/> once, and writes every rebuilt archive into
        /// <paramref name="outputDirectory"/>.
        /// </summary>
        /// <remarks>
        /// <paramref name="outputDirectory"/> must refer to a different directory from
        /// <paramref name="sceneArcDirectory"/> so vanilla archives are never overwritten in place.
        /// Each archive is written to a temporary file inside <paramref name="outputDirectory"/>
        /// and moved into place after all archives have been written.
        /// </remarks>
        public static IReadOnlyList<string> PatchScriptInAllSceneArcs(
            string sceneArcDirectory,
            string scriptStem,
            string outputDirectory,
            Action<EventScriptFile.Builder> patchAction)
        {
            if (sceneArcDirectory == null)
                throw new ArgumentNullException(nameof(sceneArcDirectory));
            if (outputDirectory == null)
                throw new ArgumentNullException(nameof(outputDirectory));
            if (string.IsNullOrWhiteSpace(outputDirectory))
                throw new ArgumentException("Output directory cannot be whitespace.", nameof(outputDirectory));
            if (!string.IsNullOrWhiteSpace(sceneArcDirectory) && AreSameDirectory(sceneArcDirectory, outputDirectory))
                throw new ArgumentException("Output directory cannot be the same as the scene archive directory.", nameof(outputDirectory));

            var patchedArcs = PatchScriptInAllSceneArcs(sceneArcDirectory, scriptStem, patchAction);
            Directory.CreateDirectory(outputDirectory);

            var staged = new List<StagedArchiveWrite>(patchedArcs.Count);
            try
            {
                foreach (var patched in patchedArcs)
                {
                    var finalPath = Path.Combine(outputDirectory, patched.FileName);
                    var tempPath = Path.Combine(outputDirectory, $".{patched.FileName}.{Guid.NewGuid():N}.tmp");
                    staged.Add(new StagedArchiveWrite(tempPath, finalPath));
                    File.WriteAllBytes(tempPath, patched.Archive.Data.ToArray());
                }

                var writtenPaths = new List<string>(staged.Count);
                for (var i = 0; i < staged.Count; i++)
                {
                    var item = staged[i];
                    if (File.Exists(item.FinalPath))
                        File.Replace(item.TempPath, item.FinalPath, null);
                    else
                        File.Move(item.TempPath, item.FinalPath);
                    writtenPaths.Add(item.FinalPath);
                }
                return writtenPaths;
            }
            catch
            {
                for (var i = 0; i < staged.Count; i++)
                {
                    try
                    {
                        if (File.Exists(staged[i].TempPath))
                            File.Delete(staged[i].TempPath);
                    }
                    catch
                    {
                    }
                }
                throw;
            }
        }

        private static string NormalizeDirectoryPath(string path)
        {
            var fullPath = Path.GetFullPath(path);
            var root = Path.GetPathRoot(fullPath);
            var minLength = string.IsNullOrEmpty(root) ? 0 : root.Length;
            var end = fullPath.Length;
            while (end > minLength &&
                   (fullPath[end - 1] == Path.DirectorySeparatorChar || fullPath[end - 1] == Path.AltDirectorySeparatorChar))
            {
                end--;
            }
            return end == fullPath.Length ? fullPath : fullPath.Substring(0, end);
        }

        private static bool AreSameDirectory(string pathA, string pathB)
        {
            var normalizedA = NormalizeDirectoryPath(pathA);
            var normalizedB = NormalizeDirectoryPath(pathB);
            var comparison = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            return string.Equals(normalizedA, normalizedB, comparison);
        }

        private readonly struct StagedArchiveWrite
        {
            public string TempPath { get; }
            public string FinalPath { get; }

            public StagedArchiveWrite(string tempPath, string finalPath)
            {
                TempPath = tempPath;
                FinalPath = finalPath;
            }
        }

        private readonly struct MatchedSceneArc
        {
            public string Path { get; }
            public ArcFile Archive { get; }
            public int EntryIndex { get; }

            public MatchedSceneArc(string path, ArcFile archive, int entryIndex)
            {
                Path = path;
                Archive = archive;
                EntryIndex = entryIndex;
            }
        }

        private static string NormalizeScriptStem(string scriptStem)
        {
            if (string.IsNullOrWhiteSpace(scriptStem))
                throw new ArgumentException("Script stem cannot be null or whitespace.", nameof(scriptStem));

            var normalized = scriptStem.Trim().Replace('/', '\\');
            while (normalized.StartsWith("\\", StringComparison.Ordinal))
                normalized = normalized.Substring(1);

            if (normalized.StartsWith("event\\", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring("event\\".Length);

            if (normalized.EndsWith(".bes2", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(0, normalized.Length - ".bes2".Length);

            if (string.IsNullOrWhiteSpace(normalized))
                throw new ArgumentException($"Invalid script stem '{scriptStem}'.", nameof(scriptStem));

            return normalized;
        }
    }
}
