using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
