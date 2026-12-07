using System;
using System.Collections.Generic;
using IntelOrca.Biohazard.Mt.EventCollision;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    public enum EventScriptTriggerKind
    {
        Door,
        Examine,
        UseItem,
        Enter,
        EitherEnter,
        Hookshot,
        Entry,
        Camera,
        Pickup,
        Other,
    }

    public static class EventScriptTriggerKinds
    {
        public static string GetName(EventScriptTriggerKind kind)
        {
            switch (kind)
            {
                case EventScriptTriggerKind.Door: return "door";
                case EventScriptTriggerKind.Examine: return "examine";
                case EventScriptTriggerKind.UseItem: return "use-item";
                case EventScriptTriggerKind.Enter: return "enter";
                case EventScriptTriggerKind.EitherEnter: return "either-enter";
                case EventScriptTriggerKind.Hookshot: return "hookshot";
                case EventScriptTriggerKind.Entry: return "entry";
                case EventScriptTriggerKind.Camera: return "camera";
                case EventScriptTriggerKind.Pickup: return "pickup";
                case EventScriptTriggerKind.Other: return "other";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown trigger kind.");
            }
        }
    }

    public enum EventScriptFlagFamily
    {
        Story,
        Enemy,
        Act,
        Effect,
        Bgm,
        Display,
        Local,
    }

    public readonly struct EventScriptFlagAccess
    {
        public EventScriptFlagFamily Family { get; }
        public ushort FlagId { get; }
        public byte BitCount { get; }
        public bool IsWrite { get; }
        public byte? ConstantValue { get; }
        public EventScriptOpcode Opcode { get; }
        public int InstructionOffset { get; }

        public EventScriptFlagAccess(
            EventScriptFlagFamily family,
            ushort flagId,
            byte bitCount,
            bool isWrite,
            byte? constantValue,
            EventScriptOpcode opcode,
            int instructionOffset)
        {
            Family = family;
            FlagId = flagId;
            BitCount = bitCount;
            IsWrite = isWrite;
            ConstantValue = constantValue;
            Opcode = opcode;
            InstructionOffset = instructionOffset;
        }

        public override string ToString()
        {
            var verb = IsWrite ? "write" : "read";
            var val = ConstantValue.HasValue ? $"={ConstantValue.Value}" : string.Empty;
            var bits = BitCount > 1 ? $"[{BitCount}]" : string.Empty;
            return $"{Family} {verb} {FlagId}{bits}{val} ({Opcode} @ 0x{InstructionOffset:X4})";
        }
    }

    public readonly struct EventScriptItemTransfer
    {
        public ushort ItemId { get; }
        public short Count { get; }
        public EventScriptOpcode Opcode { get; }
        public int InstructionOffset { get; }

        public EventScriptItemTransfer(
            ushort itemId,
            short count,
            EventScriptOpcode opcode,
            int instructionOffset)
        {
            ItemId = itemId;
            Count = count;
            Opcode = opcode;
            InstructionOffset = instructionOffset;
        }

        public override string ToString() => $"{Opcode}({ItemId}, {Count}) @ 0x{InstructionOffset:X4}";
    }

    [Flags]
    public enum EventScriptCharacterChecks
    {
        None = 0,
        PlayerCheck = 1 << 0,
        SubCheck = 1 << 1,
        SubAreaCheck = 1 << 2,
        InRoomCheck = 1 << 3,
        NotOnSomeBody = 1 << 4,
        NotOnSomebody = 1 << 5,
        NotOnBoth = 1 << 6,
        Alone = 1 << 7,
        TraceOff = 1 << 8,
        TraceOn = 1 << 9,
        CharChange = 1 << 10,
        SubDelete = 1 << 11,
    }

    public enum EventScriptCharacterRequirement
    {
        Any,
        Rebecca,
        Billy,
        Both,
        Conditional,
    }

    public static class EventScriptCharacterRequirements
    {
        public static string GetName(EventScriptCharacterRequirement requirement)
        {
            switch (requirement)
            {
                case EventScriptCharacterRequirement.Any: return "any";
                case EventScriptCharacterRequirement.Rebecca: return "rebecca";
                case EventScriptCharacterRequirement.Billy: return "billy";
                case EventScriptCharacterRequirement.Both: return "both";
                case EventScriptCharacterRequirement.Conditional: return "conditional";
                default:
                    throw new ArgumentOutOfRangeException(nameof(requirement), requirement, "Unknown character requirement.");
            }
        }
    }

    /// <summary>
    /// Static CFG analysis of one <see cref="EventScriptTrigger"/> entry in an <see cref="EventScriptFile"/>,
    /// walking all reachable instructions from <see cref="EventScriptTrigger.CodeOffset"/> across
    /// branches, <c>gosub</c>, <c>wait_movie</c>, <c>wait_cancel</c>, <c>SubItemJp</c>, and <c>EventExec</c>.
    /// </summary>
    public sealed class EventScriptTriggerAnalysis
    {
        public int TriggerIndex { get; }
        public EventScriptTrigger Trigger { get; }
        public uint ConditionType => Trigger.ConditionType;
        public uint Param1 => Trigger.Param1;
        public uint Param2 => Trigger.Param2;
        public bool IsDisabled => Trigger.IsDisabled;

        public EventScriptTriggerKind Kind { get; }
        public bool IsDoorTrigger => Doors.Count > 0;
        public bool IsSavePoint => SavePointId.HasValue;
        public byte? SavePointId { get; }

        public EventCollisionLayer? ZoneLayer { get; }
        public int? ZoneIndex { get; }
        public bool IsWildcardZone { get; }
        public uint? CameraMask { get; }
        public int? EntryIndex { get; }
        public ushort? TriggerItemId { get; }

        public IReadOnlyList<int> ReachableInstructionIndices { get; }
        public IReadOnlyList<EventScriptDoorInfo> Doors { get; }
        public IReadOnlyList<ushort> KeyChecks { get; }
        public IReadOnlyList<ushort> ItemChecks { get; }
        public IReadOnlyList<EventScriptItemTransfer> ItemGives { get; }
        public IReadOnlyList<EventScriptItemTransfer> ItemRemoves { get; }
        public IReadOnlyList<ushort> FlagsRead { get; }
        public IReadOnlyList<ushort> FlagsSet { get; }
        public IReadOnlyList<EventScriptFlagAccess> FlagAccesses { get; }
        public EventScriptCharacterChecks CharacterChecks { get; }
        public EventScriptCharacterRequirement CharacterRequirement { get; }

        private EventScriptTriggerAnalysis(
            int triggerIndex,
            EventScriptTrigger trigger,
            EventScriptTriggerKind kind,
            byte? savePointId,
            EventCollisionLayer? zoneLayer,
            int? zoneIndex,
            bool isWildcardZone,
            uint? cameraMask,
            int? entryIndex,
            ushort? triggerItemId,
            int[] reachableInstructionIndices,
            EventScriptDoorInfo[] doors,
            ushort[] keyChecks,
            ushort[] itemChecks,
            EventScriptItemTransfer[] itemGives,
            EventScriptItemTransfer[] itemRemoves,
            ushort[] flagsRead,
            ushort[] flagsSet,
            EventScriptFlagAccess[] flagAccesses,
            EventScriptCharacterChecks characterChecks,
            EventScriptCharacterRequirement characterRequirement)
        {
            TriggerIndex = triggerIndex;
            Trigger = trigger;
            Kind = kind;
            SavePointId = savePointId;
            ZoneLayer = zoneLayer;
            ZoneIndex = zoneIndex;
            IsWildcardZone = isWildcardZone;
            CameraMask = cameraMask;
            EntryIndex = entryIndex;
            TriggerItemId = triggerItemId;
            ReachableInstructionIndices = reachableInstructionIndices;
            Doors = doors;
            KeyChecks = keyChecks;
            ItemChecks = itemChecks;
            ItemGives = itemGives;
            ItemRemoves = itemRemoves;
            FlagsRead = flagsRead;
            FlagsSet = flagsSet;
            FlagAccesses = flagAccesses;
            CharacterChecks = characterChecks;
            CharacterRequirement = characterRequirement;
        }

        internal static EventScriptTriggerAnalysis Analyze(
            EventScriptFile script,
            int triggerIndex,
            IReadOnlyDictionary<int, int[]>? doorTriggersByInstruction)
        {
            var trigger = script.Triggers[triggerIndex];
            var cond = trigger.ConditionType;

            EventCollisionLayer? zoneLayer = null;
            int? zoneIndex = null;
            var isWildcardZone = false;
            if (EventScriptConditionType.UsesEventZone(cond))
            {
                zoneLayer = EventCollisionLayer.Event;
                if (trigger.Param1 == uint.MaxValue)
                    isWildcardZone = true;
                else if (trigger.Param1 <= int.MaxValue)
                    zoneIndex = (int)trigger.Param1;
            }
            else if (EventScriptConditionType.UsesCameraZone(cond))
            {
                zoneLayer = EventCollisionLayer.Camera;
                if (trigger.Param1 == uint.MaxValue)
                    isWildcardZone = true;
                else if (trigger.Param1 <= int.MaxValue)
                    zoneIndex = (int)trigger.Param1;
            }

            uint? cameraMask = EventScriptConditionType.UsesCameraMask(cond) ? trigger.Param1 : null;
            int? entryIndex = EventScriptConditionType.UsesRoomEntry(cond) && trigger.Param1 <= int.MaxValue
                ? (int)trigger.Param1
                : null;
            ushort? triggerItemId = EventScriptConditionType.UsesItemParam2(cond) && trigger.Param2 <= ushort.MaxValue
                ? (ushort)trigger.Param2
                : null;

            var instructions = script.Instructions;
            var visited = new bool[instructions.Count];
            var reachable = Array.Empty<int>();
            if (!trigger.IsDisabled && trigger.CodeOffset <= int.MaxValue)
            {
                var startIndex = script.IndexOfInstructionAtOffset((int)trigger.CodeOffset);
                if (startIndex != -1)
                {
                    var stack = new Stack<int>();
                    script.CollectReachableInstructionIndices(startIndex, visited, stack);
                    var list = new List<int>();
                    for (var i = 0; i < visited.Length; i++)
                    {
                        if (visited[i])
                            list.Add(i);
                    }
                    reachable = list.ToArray();
                }
            }

            var doors = new List<EventScriptDoorInfo>();
            var keyChecks = new SortedSet<ushort>();
            var itemChecks = new SortedSet<ushort>();
            if (triggerItemId.HasValue)
                itemChecks.Add(triggerItemId.Value);

            var itemGives = new List<EventScriptItemTransfer>();
            var itemRemoves = new List<EventScriptItemTransfer>();
            var flagsRead = new SortedSet<ushort>();
            var flagsSet = new SortedSet<ushort>();
            var flagAccesses = new List<EventScriptFlagAccess>();
            var charChecks = EventScriptCharacterChecks.None;
            byte? savePointId = null;
            var playerCheckIndices = new List<int>();

            for (var r = 0; r < reachable.Length; r++)
            {
                var idx = reachable[r];
                var insn = instructions[idx];
                switch (insn.Opcode)
                {
                    case EventScriptOpcode.door:
                    case EventScriptOpcode.door_camera:
                    case EventScriptOpcode.door_no_fade_out:
                    case EventScriptOpcode.UpCutDoor:
                    case EventScriptOpcode.UpCutDoor_Camera:
                    {
                        int[] triggers;
                        if (doorTriggersByInstruction != null &&
                            doorTriggersByInstruction.TryGetValue(idx, out var shared))
                        {
                            triggers = shared;
                        }
                        else
                        {
                            triggers = new[] { triggerIndex };
                        }
                        doors.Add(new EventScriptDoorInfo(idx, insn, triggers));
                        break;
                    }
                    case EventScriptOpcode.save_point:
                        if (!savePointId.HasValue)
                            savePointId = insn.GetByte(0);
                        break;
                    case EventScriptOpcode.key_check:
                    {
                        var itemId = insn.GetUInt16(0);
                        keyChecks.Add(itemId);
                        itemChecks.Add(itemId);
                        break;
                    }
                    case EventScriptOpcode.item_check:
                    case EventScriptOpcode.item_getcheck:
                        itemChecks.Add(insn.GetUInt16(0));
                        break;
                    case EventScriptOpcode.UseKey:
                    {
                        var rawItemId = insn.GetUInt32(0);
                        if (rawItemId <= ushort.MaxValue)
                            itemChecks.Add((ushort)rawItemId);
                        break;
                    }
                    case EventScriptOpcode.item_get:
                    case EventScriptOpcode.Sub_ReadyGet:
                        itemGives.Add(new EventScriptItemTransfer(
                            insn.GetUInt16(0),
                            insn.GetInt16(1),
                            insn.Opcode,
                            insn.Offset));
                        break;
                    case EventScriptOpcode.item_sub:
                        itemRemoves.Add(new EventScriptItemTransfer(
                            insn.GetUInt16(0),
                            insn.GetInt16(1),
                            insn.Opcode,
                            insn.Offset));
                        break;
                    case EventScriptOpcode.ResFlag:
                    case EventScriptOpcode.ResFlagF:
                    case EventScriptOpcode.CmpResultFlag:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(0),
                            1,
                            isWrite: false,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.ResFlagMB:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(0),
                            insn.GetByte(1),
                            isWrite: false,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.RegFlag:
                    case EventScriptOpcode.RegFlagF:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(1),
                            1,
                            isWrite: false,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.RegFlagMB:
                    case EventScriptOpcode.FlagParamMB:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(1),
                            insn.GetByte(2),
                            isWrite: false,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.FlagSet:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(0),
                            1,
                            isWrite: true,
                            constantValue: insn.GetByte(1),
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.FlagSetMB:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(0),
                            insn.GetByte(1),
                            isWrite: true,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.FlagSetF:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(0),
                            1,
                            isWrite: true,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.ParamFlagMB:
                        AddFlagAccess(
                            EventScriptFlagFamily.Story,
                            insn.GetUInt16(1),
                            insn.GetByte(2),
                            isWrite: true,
                            constantValue: null,
                            insn,
                            flagAccesses,
                            flagsRead,
                            flagsSet);
                        break;
                    case EventScriptOpcode.GetEnemyFlag:
                        AddFlagAccess(EventScriptFlagFamily.Enemy, insn.GetUInt16(0), 1, isWrite: false, null, insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.SetEnemyFlag:
                        AddFlagAccess(EventScriptFlagFamily.Enemy, insn.GetUInt16(0), 1, isWrite: true, insn.GetByte(1), insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.ActFlagCheck:
                        AddFlagAccess(EventScriptFlagFamily.Act, insn.GetUInt16(0), 1, isWrite: false, null, insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.SetActFlag:
                        AddFlagAccess(EventScriptFlagFamily.Act, insn.GetUInt16(0), 1, isWrite: true, insn.GetByte(1), insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.GetEffectFlag:
                        AddFlagAccess(EventScriptFlagFamily.Effect, insn.GetUInt16(0), 1, isWrite: false, null, insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.GetEffectFlagMB:
                        AddFlagAccess(EventScriptFlagFamily.Effect, insn.GetUInt16(0), insn.GetByte(1), isWrite: false, null, insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.SetEffectFlag:
                    case EventScriptOpcode.SetEffectFlag2:
                        AddFlagAccess(EventScriptFlagFamily.Effect, insn.GetUInt16(0), 1, isWrite: true, insn.GetByte(1), insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.GetBGMFlag:
                        AddFlagAccess(EventScriptFlagFamily.Bgm, insn.GetUInt16(0), 1, isWrite: false, null, insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.SetBGMFlag:
                        AddFlagAccess(EventScriptFlagFamily.Bgm, insn.GetUInt16(0), 1, isWrite: true, insn.GetByte(1), insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.SetDisplayFlag:
                        AddFlagAccess(EventScriptFlagFamily.Display, insn.GetUInt16(0), 1, isWrite: true, insn.GetByte(1), insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.GetLocalFlag:
                        AddFlagAccess(EventScriptFlagFamily.Local, insn.GetByte(0), 1, isWrite: false, null, insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.SetLocalFlag:
                        AddFlagAccess(EventScriptFlagFamily.Local, insn.GetByte(0), 1, isWrite: true, insn.GetByte(1), insn, flagAccesses, flagsRead, flagsSet);
                        break;
                    case EventScriptOpcode.PlayerCheck:
                        charChecks |= EventScriptCharacterChecks.PlayerCheck;
                        playerCheckIndices.Add(idx);
                        break;
                    case EventScriptOpcode.SubCheck:
                        charChecks |= EventScriptCharacterChecks.SubCheck;
                        break;
                    case EventScriptOpcode.SubAreaCheck:
                        charChecks |= EventScriptCharacterChecks.SubAreaCheck;
                        break;
                    case EventScriptOpcode.InRoomCheck:
                        charChecks |= EventScriptCharacterChecks.InRoomCheck;
                        break;
                    case EventScriptOpcode.NotOnSomeBody:
                        charChecks |= EventScriptCharacterChecks.NotOnSomeBody;
                        break;
                    case EventScriptOpcode.NotOnSomebody:
                        charChecks |= EventScriptCharacterChecks.NotOnSomebody;
                        break;
                    case EventScriptOpcode.NotOnBoth:
                        charChecks |= EventScriptCharacterChecks.NotOnBoth;
                        break;
                    case EventScriptOpcode.Alone:
                        charChecks |= EventScriptCharacterChecks.Alone;
                        break;
                    case EventScriptOpcode.TraceOff:
                        charChecks |= EventScriptCharacterChecks.TraceOff;
                        break;
                    case EventScriptOpcode.TraceOn:
                        charChecks |= EventScriptCharacterChecks.TraceOn;
                        break;
                    case EventScriptOpcode.CharChange:
                    case EventScriptOpcode.CharChangeNC:
                    case EventScriptOpcode.CharChange2:
                        charChecks |= EventScriptCharacterChecks.CharChange;
                        break;
                    case EventScriptOpcode.SubDelete:
                        charChecks |= EventScriptCharacterChecks.SubDelete;
                        break;
                }
            }

            var kind = DeriveKind(cond, doors.Count, itemGives.Count, savePointId.HasValue);
            var charReq = DeriveCharacterRequirement(script, charChecks, playerCheckIndices);

            return new EventScriptTriggerAnalysis(
                triggerIndex,
                trigger,
                kind,
                savePointId,
                zoneLayer,
                zoneIndex,
                isWildcardZone,
                cameraMask,
                entryIndex,
                triggerItemId,
                reachable,
                doors.ToArray(),
                ToArray(keyChecks),
                ToArray(itemChecks),
                itemGives.ToArray(),
                itemRemoves.ToArray(),
                ToArray(flagsRead),
                ToArray(flagsSet),
                flagAccesses.ToArray(),
                charChecks,
                charReq);
        }

        private static void AddFlagAccess(
            EventScriptFlagFamily family,
            ushort flagId,
            byte bitCount,
            bool isWrite,
            byte? constantValue,
            EventScriptInstruction instruction,
            List<EventScriptFlagAccess> accesses,
            SortedSet<ushort> storyRead,
            SortedSet<ushort> storyWrite)
        {
            accesses.Add(new EventScriptFlagAccess(
                family,
                flagId,
                bitCount,
                isWrite,
                constantValue,
                instruction.Opcode,
                instruction.Offset));

            if (family != EventScriptFlagFamily.Story)
                return;

            var target = isWrite ? storyWrite : storyRead;
            var count = bitCount == 0 ? 1 : bitCount;
            for (var b = 0; b < count && flagId + b <= ushort.MaxValue; b++)
                target.Add((ushort)(flagId + b));
        }

        private static EventScriptTriggerKind DeriveKind(
            uint conditionType,
            int doorCount,
            int itemGiveCount,
            bool isSavePoint)
        {
            if (conditionType == EventScriptConditionType.DirectUseItem)
                return EventScriptTriggerKind.Hookshot;
            if (doorCount > 0)
                return EventScriptTriggerKind.Door;
            if (conditionType == EventScriptConditionType.ExamineZone && itemGiveCount > 0 && !isSavePoint)
                return EventScriptTriggerKind.Pickup;
            if (conditionType == EventScriptConditionType.DoorInteract)
                return EventScriptTriggerKind.Door;
            if (conditionType == EventScriptConditionType.ExamineZone || conditionType == EventScriptConditionType.ActionInZone)
                return EventScriptTriggerKind.Examine;
            if (conditionType == EventScriptConditionType.UseItemInZone)
                return EventScriptTriggerKind.UseItem;
            if (conditionType == EventScriptConditionType.EnterZone || conditionType == EventScriptConditionType.LeaveZone)
                return EventScriptTriggerKind.Enter;
            if (conditionType == EventScriptConditionType.EitherInZone || conditionType == EventScriptConditionType.EitherLeaveZone)
                return EventScriptTriggerKind.EitherEnter;
            if (conditionType == EventScriptConditionType.RoomEntry)
                return EventScriptTriggerKind.Entry;
            if (conditionType == EventScriptConditionType.CameraCut)
                return EventScriptTriggerKind.Camera;
            return EventScriptTriggerKind.Other;
        }

        private static EventScriptCharacterRequirement DeriveCharacterRequirement(
            EventScriptFile script,
            EventScriptCharacterChecks checks,
            List<int> playerCheckIndices)
        {
            const EventScriptCharacterChecks bothMask =
                EventScriptCharacterChecks.SubAreaCheck |
                EventScriptCharacterChecks.NotOnBoth |
                EventScriptCharacterChecks.SubDelete;

            if ((checks & bothMask) != 0)
                return EventScriptCharacterRequirement.Both;

            if ((checks & EventScriptCharacterChecks.PlayerCheck) != 0)
            {
                var canRebecca = true;
                var canBilly = true;
                var anyRestrictive = false;
                for (var i = 0; i < playerCheckIndices.Count; i++)
                {
                    if (TryEvaluatePlayerCheck(script, playerCheckIndices[i], out var allowRebecca, out var allowBilly) &&
                        allowRebecca != allowBilly)
                    {
                        anyRestrictive = true;
                        canRebecca &= allowRebecca;
                        canBilly &= allowBilly;
                    }
                }

                if (anyRestrictive)
                {
                    if (canRebecca && !canBilly)
                        return EventScriptCharacterRequirement.Rebecca;
                    if (canBilly && !canRebecca)
                        return EventScriptCharacterRequirement.Billy;
                }

                return EventScriptCharacterRequirement.Conditional;
            }

            const EventScriptCharacterChecks conditionalMask =
                EventScriptCharacterChecks.InRoomCheck |
                EventScriptCharacterChecks.SubCheck |
                EventScriptCharacterChecks.NotOnSomeBody |
                EventScriptCharacterChecks.NotOnSomebody |
                EventScriptCharacterChecks.Alone;

            if ((checks & conditionalMask) != 0)
                return EventScriptCharacterRequirement.Conditional;

            return EventScriptCharacterRequirement.Any;
        }

        private static bool TryEvaluatePlayerCheck(
            EventScriptFile script,
            int playerCheckIndex,
            out bool allowRebecca,
            out bool allowBilly)
        {
            allowRebecca = false;
            allowBilly = false;

            var instructions = script.Instructions;
            var cur = playerCheckIndex + 1;
            if (cur < instructions.Count && instructions[cur].Opcode == EventScriptOpcode.jmp)
            {
                var target = instructions[cur].BranchTargetOffset!.Value;
                if (target == 0 || target > int.MaxValue)
                    return false;
                cur = script.IndexOfInstructionAtOffset((int)target);
                if (cur == -1)
                    return false;
            }

            if (cur >= instructions.Count || instructions[cur].Opcode != EventScriptOpcode.RegRes)
                return false;

            var reg = instructions[cur].GetByte(0);
            var p = cur + 1;
            var case0Index = -1;
            var case1Index = -1;

            while (p + 1 < instructions.Count &&
                   instructions[p].Opcode == EventScriptOpcode.CmpRegImm &&
                   instructions[p].GetByte(0) == reg &&
                   instructions[p + 1].Opcode == EventScriptOpcode.je)
            {
                var cmpVal = instructions[p].GetInt32(1);
                var jeTarget = instructions[p + 1].BranchTargetOffset!.Value;
                if (jeTarget != 0 && jeTarget <= int.MaxValue)
                {
                    var targetIdx = script.IndexOfInstructionAtOffset((int)jeTarget);
                    if (targetIdx != -1)
                    {
                        if (cmpVal == 0)
                            case0Index = targetIdx;
                        else if (cmpVal == 1)
                            case1Index = targetIdx;
                    }
                }
                p += 2;
            }

            if (case0Index == -1 && case1Index == -1)
                return false;

            var visited = new bool[instructions.Count];
            var stack = new Stack<int>();

            allowRebecca = case0Index != -1
                ? BranchHasAction(script, case0Index, visited, stack)
                : (p < instructions.Count && BranchHasAction(script, p, visited, stack));
            allowBilly = case1Index != -1
                ? BranchHasAction(script, case1Index, visited, stack)
                : (p < instructions.Count && BranchHasAction(script, p, visited, stack));
            return true;
        }

        private static bool BranchHasAction(
            EventScriptFile script,
            int startIndex,
            bool[] visited,
            Stack<int> stack)
        {
            Array.Clear(visited, 0, visited.Length);
            stack.Clear();
            script.CollectReachableInstructionIndices(startIndex, visited, stack);

            var instructions = script.Instructions;
            for (var i = 0; i < visited.Length; i++)
            {
                if (visited[i] && IsActionOpcode(instructions[i].Opcode))
                    return true;
            }
            return false;
        }

        private static bool IsActionOpcode(EventScriptOpcode opcode)
        {
            switch (opcode)
            {
                case EventScriptOpcode.door:
                case EventScriptOpcode.door_camera:
                case EventScriptOpcode.door_no_fade_out:
                case EventScriptOpcode.UpCutDoor:
                case EventScriptOpcode.UpCutDoor_Camera:
                case EventScriptOpcode.FlagSet:
                case EventScriptOpcode.FlagSetMB:
                case EventScriptOpcode.FlagSetF:
                case EventScriptOpcode.SetEnemyFlag:
                case EventScriptOpcode.SetActFlag:
                case EventScriptOpcode.SetEffectFlag:
                case EventScriptOpcode.SetEffectFlag2:
                case EventScriptOpcode.SetBGMFlag:
                case EventScriptOpcode.SetDisplayFlag:
                case EventScriptOpcode.SetLocalFlag:
                case EventScriptOpcode.item_get:
                case EventScriptOpcode.Sub_ReadyGet:
                case EventScriptOpcode.item_sub:
                case EventScriptOpcode.UseKey:
                case EventScriptOpcode.save_point:
                case EventScriptOpcode.EventProc:
                case EventScriptOpcode.EventProcWait:
                case EventScriptOpcode.EventPhaseIn:
                case EventScriptOpcode.Demo_Start:
                case EventScriptOpcode.DmyDemoStart:
                case EventScriptOpcode.CharChange:
                case EventScriptOpcode.CharChangeNC:
                case EventScriptOpcode.CharChange2:
                    return true;
                default:
                    return false;
            }
        }

        private static ushort[] ToArray(SortedSet<ushort> set)
        {
            if (set.Count == 0)
                return Array.Empty<ushort>();
            var arr = new ushort[set.Count];
            set.CopyTo(arr);
            return arr;
        }

        public override string ToString()
        {
            var zonePart = IsWildcardZone
                ? "zone=any"
                : ZoneIndex.HasValue
                    ? $"zone={EventCollisionLayers.GetSuffix(ZoneLayer ?? EventCollisionLayer.Event)}[{ZoneIndex.Value}]"
                    : ZoneLayer.HasValue
                        ? $"zone={EventCollisionLayers.GetSuffix(ZoneLayer.Value)}[oob]"
                        : string.Empty;

            return string.IsNullOrEmpty(zonePart)
                ? $"T{TriggerIndex:D2} ({EventScriptTriggerKinds.GetName(Kind)}, cond={ConditionType})"
                : $"T{TriggerIndex:D2} ({EventScriptTriggerKinds.GetName(Kind)}, {zonePart}, cond={ConditionType})";
        }
    }
}
