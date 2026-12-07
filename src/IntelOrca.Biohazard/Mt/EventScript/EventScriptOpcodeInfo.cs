using System;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// Metadata describing a single <see cref="EventScriptOpcode"/>.
    /// </summary>
    public sealed class EventScriptOpcodeInfo
    {
        private readonly EventScriptOperandType[] _operands;
        private readonly int[] _operandOffsets;

        public EventScriptOpcode Opcode { get; }
        public ushort Id => (ushort)Opcode;
        public string Name { get; }
        public string Signature { get; }
        public IReadOnlyList<EventScriptOperandType> Operands => _operands;
        public IReadOnlyList<int> OperandOffsets => _operandOffsets;
        public int InstructionSize { get; }

        /// <summary>
        /// Index of the branch/call/fork target offset operand, or -1 if this opcode has none.
        /// </summary>
        public int TargetOperandIndex { get; }

        public bool HasBranchTarget => TargetOperandIndex >= 0;

        /// <summary>
        /// Index of the flag id operand (<c>Fn</c>, or <c>U1</c> for <c>SetLocalFlag</c>/<c>GetLocalFlag</c>),
        /// or -1 if this opcode does not address a flag.
        /// </summary>
        public int FlagOperandIndex { get; }

        internal EventScriptOpcodeInfo(
            EventScriptOpcode opcode,
            string name,
            string signature,
            EventScriptOperandType[] operands,
            int targetOperandIndex,
            int flagOperandIndex)
        {
            Opcode = opcode;
            Name = name;
            Signature = signature;
            _operands = operands;
            _operandOffsets = new int[operands.Length];
            var offset = 2;
            for (var i = 0; i < operands.Length; i++)
            {
                _operandOffsets[i] = offset;
                offset += EventScriptOpcodes.GetOperandSize(operands[i]);
            }
            InstructionSize = offset;
            TargetOperandIndex = targetOperandIndex;
            FlagOperandIndex = flagOperandIndex;
        }

        public override string ToString() => string.IsNullOrEmpty(Signature)
            ? $"0x{Id:X3} {Name}"
            : $"0x{Id:X3} {Name} ({Signature})";
    }

    /// <summary>
    /// Opcode table for Resident Evil 0 HD (<c>.bes2</c>, 314 entries <c>0x000..0x139</c> from
    /// <c>re0hd.exe</c> at <c>0xCD57D8</c>).
    /// </summary>
    public static class EventScriptOpcodes
    {
        public const int Count = 314;

        private static readonly EventScriptOpcodeInfo[] g_entries = CreateEntries();
        private static readonly Dictionary<string, EventScriptOpcodeInfo> g_byName = CreateByName();

        public static IReadOnlyList<EventScriptOpcodeInfo> All => g_entries;

        public static EventScriptOpcodeInfo GetInfo(EventScriptOpcode opcode)
        {
            var index = (ushort)opcode;
            if (index >= g_entries.Length)
                throw new ArgumentOutOfRangeException(nameof(opcode), $"Unknown event script opcode 0x{index:X4}.");
            return g_entries[index];
        }

        public static EventScriptOpcodeInfo? TryGetInfo(ushort opcode)
        {
            return opcode < g_entries.Length ? g_entries[opcode] : null;
        }

        /// <summary>
        /// Looks up an opcode by its exact case-sensitive name, or returns null if unknown.
        /// </summary>
        public static EventScriptOpcodeInfo? FromName(string name)
        {
            if (name == null)
                throw new ArgumentNullException(nameof(name));
            return g_byName.TryGetValue(name, out var info) ? info : null;
        }

        public static int GetOperandSize(EventScriptOperandType type)
        {
            switch (type)
            {
                case EventScriptOperandType.U1:
                case EventScriptOperandType.S1:
                case EventScriptOperandType.Rn:
                    return 1;
                case EventScriptOperandType.U2:
                case EventScriptOperandType.S2:
                case EventScriptOperandType.Fn:
                    return 2;
                case EventScriptOperandType.U4:
                case EventScriptOperandType.S4:
                case EventScriptOperandType.F4:
                    return 4;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public static bool IsDoorOpcode(EventScriptOpcode opcode)
        {
            switch (opcode)
            {
                case EventScriptOpcode.door:
                case EventScriptOpcode.door_camera:
                case EventScriptOpcode.door_no_fade_out:
                case EventScriptOpcode.UpCutDoor:
                case EventScriptOpcode.UpCutDoor_Camera:
                    return true;
                default:
                    return false;
            }
        }

        public static bool HasCameraCut(EventScriptOpcode opcode)
        {
            return opcode == EventScriptOpcode.door_camera ||
                   opcode == EventScriptOpcode.UpCutDoor_Camera;
        }

        public static bool IsBranchOpcode(EventScriptOpcode opcode)
        {
            var info = TryGetInfo((ushort)opcode);
            return info != null && info.HasBranchTarget;
        }

        public static bool IsTerminatorOpcode(EventScriptOpcode opcode)
        {
            switch (opcode)
            {
                case EventScriptOpcode.jmp:
                case EventScriptOpcode.exit:
                case EventScriptOpcode.ret:
                case EventScriptOpcode.SubItemRet:
                case EventScriptOpcode.SubItemRet2:
                    return true;
                default:
                    return false;
            }
        }

        public static bool HasItemId(EventScriptOpcode opcode)
        {
            switch (opcode)
            {
                case EventScriptOpcode.item_get:
                case EventScriptOpcode.item_check:
                case EventScriptOpcode.item_getcheck:
                case EventScriptOpcode.item_sub:
                case EventScriptOpcode.key_check:
                case EventScriptOpcode.Sub_ReadyGet:
                case EventScriptOpcode.SubItem:
                case EventScriptOpcode.ItemPut:
                case EventScriptOpcode.UseKey:
                    return true;
                default:
                    return false;
            }
        }

        public static bool HasItemCount(EventScriptOpcode opcode)
        {
            switch (opcode)
            {
                case EventScriptOpcode.item_get:
                case EventScriptOpcode.item_sub:
                case EventScriptOpcode.Sub_ReadyGet:
                    return true;
                default:
                    return false;
            }
        }

        public static bool HasFlagId(EventScriptOpcode opcode)
        {
            var info = TryGetInfo((ushort)opcode);
            return info != null && info.FlagOperandIndex >= 0;
        }

        public static bool HasFlagValue(EventScriptOpcode opcode)
        {
            switch (opcode)
            {
                case EventScriptOpcode.FlagSet:
                case EventScriptOpcode.SetEnemyFlag:
                case EventScriptOpcode.SetActFlag:
                case EventScriptOpcode.SetEffectFlag:
                case EventScriptOpcode.SetEffectFlag2:
                case EventScriptOpcode.SetBGMFlag:
                case EventScriptOpcode.SetDisplayFlag:
                case EventScriptOpcode.SetLocalFlag:
                    return true;
                default:
                    return false;
            }
        }

        private static Dictionary<string, EventScriptOpcodeInfo> CreateByName()
        {
            var map = new Dictionary<string, EventScriptOpcodeInfo>(g_entries.Length, StringComparer.Ordinal);
            foreach (var entry in g_entries)
                map.Add(entry.Name, entry);
            return map;
        }

        private static EventScriptOpcodeInfo[] CreateEntries()
        {
            return new[]
            {
                new EventScriptOpcodeInfo(EventScriptOpcode.nop, "nop", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.frame, "frame", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.wait, "wait", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.wait_movie, "wait_movie", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.jmp, "jmp", "U2", new[] { EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.exit, "exit", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.je, "je", "U2", new[] { EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.jl, "jl", "U2", new[] { EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.jg, "jg", "U2", new[] { EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.loop, "loop", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.loopReg, "loopReg", "U2Rn", new[] { EventScriptOperandType.U2, EventScriptOperandType.Rn }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.call, "call", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.exec, "exec", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.gosub, "gosub", "U2", new[] { EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ret, "ret", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CmpResult, "CmpResult", "S4", new[] { EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CmpRegImm, "CmpRegImm", "RnS4", new[] { EventScriptOperandType.Rn, EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CmpLoopImm, "CmpLoopImm", "S4", new[] { EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CmpResultFloat, "CmpResultFloat", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CmpResultFlag, "CmpResultFlag", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResFlag, "ResFlag", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResFlagMB, "ResFlagMB", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResFlagF, "ResFlagF", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResReg, "ResReg", "Rn", new[] { EventScriptOperandType.Rn }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResLoop, "ResLoop", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResRand, "ResRand", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResParam, "ResParam", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RegRes, "RegRes", "Rn", new[] { EventScriptOperandType.Rn }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RegImm, "RegImm", "RnF4", new[] { EventScriptOperandType.Rn, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RegFlag, "RegFlag", "RnFn", new[] { EventScriptOperandType.Rn, EventScriptOperandType.Fn }, -1, 1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RegFlagMB, "RegFlagMB", "RnFnU1", new[] { EventScriptOperandType.Rn, EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ParamFlagMB, "ParamFlagMB", "U2FnU1", new[] { EventScriptOperandType.U2, EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FlagParamMB, "FlagParamMB", "U2FnU1", new[] { EventScriptOperandType.U2, EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RegFlagF, "RegFlagF", "RnFn", new[] { EventScriptOperandType.Rn, EventScriptOperandType.Fn }, -1, 1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResSurfFront, "ResSurfFront", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResSurfFoot, "ResSurfFoot", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FlagSet, "FlagSet", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.FlagSetMB, "FlagSetMB", "FnU1U2", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1, EventScriptOperandType.U2 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.FlagSetF, "FlagSetF", "FnF4", new[] { EventScriptOperandType.Fn, EventScriptOperandType.F4 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetEnemyFlag, "SetEnemyFlag", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.GetEnemyFlag, "GetEnemyFlag", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetActFlag, "SetActFlag", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.ActFlagCheck, "ActFlagCheck", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetEffectFlag, "SetEffectFlag", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetEffectFlag2, "SetEffectFlag2", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetBGMFlag, "SetBGMFlag", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.GetBGMFlag, "GetBGMFlag", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetLocalFlag, "SetLocalFlag", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.GetLocalFlag, "GetLocalFlag", "U1", new[] { EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.mes, "mes", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mesSel, "mesSel", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mes_common, "mes_common", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mesSE, "mesSE", "U1U1U2", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mes_commonSE, "mes_commonSE", "U1U1U2", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.nomes, "nomes", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.nomesEnd, "nomesEnd", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.door, "door", "U2U1U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.door_camera, "door_camera", "U2U1U2U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.rumble, "rumble", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.rumb_stop, "rumb_stop", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.item_get, "item_get", "U2S2", new[] { EventScriptOperandType.U2, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.item_check, "item_check", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.item_getcheck, "item_getcheck", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.item_sub, "item_sub", "U2S2", new[] { EventScriptOperandType.U2, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.key_check, "key_check", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubItemJp, "SubItemJp", "U2", new[] { EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubItemRet, "SubItemRet", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_set, "anim_set", "U2U2U2F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_settype, "anim_settype", "U1U1U2U2F4F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_settype2, "anim_settype2", "U1U1U2U2F4F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_settypeend, "anim_settypeend", "U1U1U2U2F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_settypeoff, "anim_settypeoff", "U1U1S4U2U2F4F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.S4, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_settypeoffsetend, "anim_settypeoffsetend", "U1U1S4U2U2F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.S4, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_checktype, "anim_checktype", "U1U1U2", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_speed, "anim_speed", "U2F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_WaitType, "anim_WaitType", "U4U1", new[] { EventScriptOperandType.U4, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_stop, "anim_stop", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_continue, "anim_continue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.obj_move, "obj_move", "U1U1F4F4F4F4F4F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.se, "se", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.sewait, "sewait", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.save_point, "save_point", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.cinein, "cinein", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.cinein2, "cinein2", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.cineout, "cineout", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.cineout2, "cineout2", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutStart, "UpCutStart", "U1U1S2U2", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.S2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEnd, "UpCutEnd", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutProc, "UpCutProc", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutWorkSet, "UpCutWorkSet", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResUpCutWork, "ResUpCutWork", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutWorkAdd, "UpCutWorkAdd", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutWorkAddR, "UpCutWorkAddR", "RnU2", new[] { EventScriptOperandType.Rn, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutWorkSub, "UpCutWorkSub", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutWorkSubR, "UpCutWorkSubR", "RnU2", new[] { EventScriptOperandType.Rn, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UCWorkLim, "UCWorkLim", "U2U2U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEndWait, "UpCutEndWait", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutDoor, "UpCutDoor", "U2U1U2U2U1S2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutDoor_Camera, "UpCutDoor_Camera", "U2U1U2U2U1S2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.S2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutAnimSet, "UpCutAnimSet", "U2U2U2F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutAnimSetEnd, "UpCutAnimSetEnd", "U2U2U2F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutAnimSpeed, "UpCutAnimSpeed", "U2F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutWaitOff, "UpCutWaitOff", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutChange, "UpCutChange", "U1S2", new[] { EventScriptOperandType.U1, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjSet, "UpCutObjSet", "U2U2F4F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjPut, "UpCutObjPut", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjPutChg, "UpCutObjPutChg", "S2S2S2S2", new[] { EventScriptOperandType.S2, EventScriptOperandType.S2, EventScriptOperandType.S2, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjRot, "UpCutObjRot", "U2F4F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutModelClr, "UpCutModelClr", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjScale, "UpCutObjScale", "U2F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjInvisible, "UpCutObjInvisible", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutObjVisible, "UpCutObjVisible", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEffectLoad, "UpCutEffectLoad", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEffectStart, "UpCutEffectStart", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEffectEnd, "UpCutEffectEnd", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub, "Sub", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub_ReadyGet, "Sub_ReadyGet", "U2S2", new[] { EventScriptOperandType.U2, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub_ReadyGetParam, "Sub_ReadyGetParam", "U2S2", new[] { EventScriptOperandType.U2, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub_ReadySelect, "Sub_ReadySelect", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub_ReadyTemp, "Sub_ReadyTemp", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub_GetResult, "Sub_GetResult", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Sub_GetItem, "Sub_GetItem", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubCall, "SubCall", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutNoReload, "UpCutNoReload", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubItem, "SubItem", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CheckBgChange, "CheckBgChange", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharChange, "CharChange", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharChangeNC, "CharChangeNC", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharChange2, "CharChange2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerCheck, "PlayerCheck", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubCheck, "SubCheck", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubAreaCheck, "SubAreaCheck", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.TraceOff, "TraceOff", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.TraceOn, "TraceOn", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.TraceCheck, "TraceCheck", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CamChange, "CamChange", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CamChange2, "CamChange2", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CamChangeNS, "CamChangeNS", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventParamSet, "EventParamSet", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FadeIn, "FadeIn", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FadeIn_Wait, "FadeIn_Wait", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FadeOut, "FadeOut", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FadeOut_Wait, "FadeOut_Wait", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FadeColor, "FadeColor", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.TimeAttack, "TimeAttack", "S4S4", new[] { EventScriptOperandType.S4, EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.TimeAttackEnd, "TimeAttackEnd", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventProc, "EventProc", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventProcWait, "EventProcWait", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubMove, "SubMove", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharPoint, "CharPoint", "U4U4U4U4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4, EventScriptOperandType.U4, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharPointY, "CharPointY", "U4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharAddY, "CharAddY", "U4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ChPosSet, "ChPosSet", "U4F4F4F4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerClimb, "PlayerClimb", "U4S4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.S4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerClimb_Pos, "PlayerClimb_Pos", "U4S4F4F4F4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.S4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerEventStart, "PlayerEventStart", "S4", new[] { EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CamChangeArea, "CamChangeArea", "S4U1", new[] { EventScriptOperandType.S4, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerEquip, "PlayerEquip", "U4S4", new[] { EventScriptOperandType.U4, EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerPause, "PlayerPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerContinue, "PlayerContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharPause, "CharPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CharContinue, "CharContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CheckCamera, "CheckCamera", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventTrigPause, "EventTrigPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventTrigCont, "EventTrigCont", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventPhaseIn, "EventPhaseIn", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventPhaseOut, "EventPhaseOut", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Player_AnimSet, "Player_AnimSet", "U4U4U2U4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4, EventScriptOperandType.U2, EventScriptOperandType.U4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Player_AnimSet2, "Player_AnimSet2", "U4U4U2U4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4, EventScriptOperandType.U2, EventScriptOperandType.U4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Player_Reset, "Player_Reset", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Player_Reset2, "Player_Reset2", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Player_Anim_SetSpeed, "Player_Anim_SetSpeed", "U4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SpcSoundVolSet, "SpcSoundVolSet", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.NeckRotation, "NeckRotation", "U4F4F4F4U2", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerAddChild, "PlayerAddChild", "U4U1U1S2", new[] { EventScriptOperandType.U4, EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjectAddChild, "ObjectAddChild", "U1U1U1U1S2", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ClimbAddChild, "ClimbAddChild", "U4U1U1S2", new[] { EventScriptOperandType.U4, EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EnemyDeath, "EnemyDeath", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EnemyDeathTypeAll, "EnemyDeathTypeAll", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.GoReset, "GoReset", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ComingSoon, "ComingSoon", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FadeDispOrder, "FadeDispOrder", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.NotOnSomeBody, "NotOnSomeBody", "U4U4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayMovie, "PlayMovie", "U2U1", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.BGMStop, "BGMStop", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.InRoomCheck, "InRoomCheck", "U4U4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.NotOnSomebody, "NotOnSomebody", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.DmyDemoStart, "DmyDemoStart", "S4", new[] { EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FenceRot, "FenceRot", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SePush, "SePush", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SePop, "SePop", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ItemPut, "ItemPut", "U2U2F4F4F4F4F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.GameOver, "GameOver", "U4S4S4", new[] { EventScriptOperandType.U4, EventScriptOperandType.S4, EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.YPosCheck, "YPosCheck", "U4F4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjInvisible, "ObjInvisible", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjVisible, "ObjVisible", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjInvisibleType, "ObjInvisibleType", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjVisibleType, "ObjVisibleType", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjInvisibleTypeNo, "ObjInvisibleTypeNo", "U1U1U4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjVisibleTypeNo, "ObjVisibleTypeNo", "U1U1U4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.MTHPPause, "MTHPPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.MTHPContinue, "MTHPContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.TimerSet, "TimerSet", "S2", new[] { EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.scene_disp_off, "scene_disp_off", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.scene_disp_on, "scene_disp_on", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.door_no_fade_out, "door_no_fade_out", "U2U1U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1, EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubDelete, "SubDelete", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.GetEffectFlag, "GetEffectFlag", "Fn", new[] { EventScriptOperandType.Fn }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.CamChkTypeReset, "CamChkTypeReset", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CorrectPos, "CorrectPos", "U4F4F4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.OnCameraBit, "OnCameraBit", "U4U4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SceneCheck, "SceneCheck", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjPosSet, "ObjPosSet", "U2U2F4F4F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mes_blend, "mes_blend", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.obj_rotate, "obj_rotate", "U1U1F4F4F4", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutSetkirari, "UpCutSetkirari", "U2F4F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResSurfFootType, "ResSurfFootType", "U4U2", new[] { EventScriptOperandType.U4, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.seloop, "seloop", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.seloopstop, "seloopstop", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.seloopcheck, "seloopcheck", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.GetEffectFlagMB, "GetEffectFlagMB", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventExec, "EventExec", "U4", new[] { EventScriptOperandType.U4 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayBGMSE, "PlayBGMSE", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.StopBGMSE, "StopBGMSE", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.DiskChange, "DiskChange", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetDisplayFlag, "SetDisplayFlag", "FnU1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.Demo_EntryPos, "Demo_EntryPos", "U4U4", new[] { EventScriptOperandType.U4, EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Demo_Start, "Demo_Start", "S2", new[] { EventScriptOperandType.S2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SoundLoad, "SoundLoad", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEndDoff, "UpCutEndDoff", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerDisp, "PlayerDisp", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerAnimPause, "PlayerAnimPause", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetEffectColor, "SetEffectColor", "FnU1U1U1U1", new[] { EventScriptOperandType.Fn, EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, 0),
                new EventScriptOpcodeInfo(EventScriptOpcode.AfterDemo, "AfterDemo", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UpCutEnd_unreset, "UpCutEnd_unreset", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ChgSubCamera, "ChgSubCamera", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.AfterDemo2, "AfterDemo2", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.OmakeEnd, "OmakeEnd", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.GetCostume, "GetCostume", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetCostume, "SetCostume", "U4U1", new[] { EventScriptOperandType.U4, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ChangeCostume, "ChangeCostume", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjPosSetOff, "ObjPosSetOff", "U2U2S4F4F4F4F4", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2, EventScriptOperandType.S4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.BgSePause, "BgSePause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.BgSeContinue, "BgSeContinue", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FenceRotCheck, "FenceRotCheck", "U2", new[] { EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.player_check_animno, "player_check_animno", "U4U2", new[] { EventScriptOperandType.U4, EventScriptOperandType.U2 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerDamage, "PlayerDamage", "U4F4S4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EnablePad, "EnablePad", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.DisablePad, "DisablePad", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mesEnd, "mesEnd", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.wait_cancel, "wait_cancel", "U2U2", new[] { EventScriptOperandType.U2, EventScriptOperandType.U2 }, 0, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SE_StopAll, "SE_StopAll", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.NotOnBoth, "NotOnBoth", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.FenceInit, "FenceInit", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RumbleStop, "RumbleStop", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.OmakeStart, "OmakeStart", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.cineinW, "cineinW", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.cineoutW, "cineoutW", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjAddY, "ObjAddY", "U4F4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SceneCheck2, "SceneCheck2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.seloop_volume, "seloop_volume", "U2U1", new[] { EventScriptOperandType.U2, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResetAccessary, "ResetAccessary", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.AllObjInvisible, "AllObjInvisible", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.AllObjVisible, "AllObjVisible", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CutChangePause, "CutChangePause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CutChangeContinue, "CutChangeContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.DispWeapon, "DispWeapon", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.HideWeapon, "HideWeapon", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.AllAreaObjInvisible, "AllAreaObjInvisible", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.AllAreaObjVisible, "AllAreaObjVisible", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.AfterDemoNC, "AfterDemoNC", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ObjDeleteType, "ObjDeleteType", "U1U1", new[] { EventScriptOperandType.U1, EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubItemRet2, "SubItemRet2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EventCamCheck, "EventCamCheck", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SceneEvalPause, "SceneEvalPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SceneEvalContinue, "SceneEvalContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CorrectPos2, "CorrectPos2", "U4F4F4F4", new[] { EventScriptOperandType.U4, EventScriptOperandType.F4, EventScriptOperandType.F4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ControlPause, "ControlPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ControlContinue, "ControlContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerMutekiSet, "PlayerMutekiSet", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerMutekiReset, "PlayerMutekiReset", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.MemoryWeapon, "MemoryWeapon", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CompWeapon, "CompWeapon", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.Alone, "Alone", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ForceBGMCall, "ForceBGMCall", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerPause2, "PlayerPause2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayerContinue2, "PlayerContinue2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_stop2, "anim_stop2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_continue2, "anim_continue2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubPause, "SubPause", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SubContinue, "SubContinue", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_stopSub, "anim_stopSub", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_continueSub, "anim_continueSub", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.eff_prog, "eff_prog", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ResSurfFootFront, "ResSurfFootFront", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_stopSub2, "anim_stopSub2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.anim_continueSub2, "anim_continueSub2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EnvBgmSet, "EnvBgmSet", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.DeathCheck, "DeathCheck", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.DoorCancel, "DoorCancel", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ChunkCheck, "ChunkCheck", "S4", new[] { EventScriptOperandType.S4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.RequestAchievement, "RequestAchievement", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.mes_dialog, "mes_dialog", "S4U4U4F4", new[] { EventScriptOperandType.S4, EventScriptOperandType.U4, EventScriptOperandType.U4, EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.PlayMovieOldBG, "PlayMovieOldBG", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.UseKey, "UseKey", "U4", new[] { EventScriptOperandType.U4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.InvalidStartPause, "InvalidStartPause", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ShowNotInstalled, "ShowNotInstalled", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.ReleaseScrManagerResouce, "ReleaseScrManagerResouce", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.StartCutChangeFilter, "StartCutChangeFilter", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.NoChangeCutChangeFilter, "NoChangeCutChangeFilter", "U1", new[] { EventScriptOperandType.U1 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.EndCutChangeFilter, "EndCutChangeFilter", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CheckBgChange2, "CheckBgChange2", "", Array.Empty<EventScriptOperandType>(), -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.SetDeltaTimer, "SetDeltaTimer", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
                new EventScriptOpcodeInfo(EventScriptOpcode.CheckDeltaTimer, "CheckDeltaTimer", "F4", new[] { EventScriptOperandType.F4 }, -1, -1),
            };
        }
    }
}
