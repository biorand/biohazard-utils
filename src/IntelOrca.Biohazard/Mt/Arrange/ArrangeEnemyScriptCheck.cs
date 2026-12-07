using System;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// Ways a room script (<c>.bes2</c>) can hardcode an enemy entity type.
    /// </summary>
    [Flags]
    public enum ArrangeEnemyScriptCheckKind
    {
        None = 0,

        /// <summary>
        /// Opcode <c>0x0B2</c> (<c>EnemyDeathTypeAll(type, subId)</c>).
        /// </summary>
        EnemyDeathTypeAllOpcode = 1 << 0,

        /// <summary>
        /// Trigger condition <c>cond = 25</c> (<c>0x00D97368[25] = 0x00565DF0</c>, <c>param1 = type</c>, <c>param2 = subId</c>).
        /// </summary>
        EnemyDeathTypeAllTrigger = 1 << 1,

        /// <summary>
        /// Opcode <c>0x0F1</c> (<c>ObjPosSetOff(type, subId, index, x, y, z, rotY)</c>) targeting an enemy type.
        /// </summary>
        ObjPosSetOffOpcode = 1 << 2,

        Any = EnemyDeathTypeAllOpcode | EnemyDeathTypeAllTrigger | ObjPosSetOffOpcode,
    }

    /// <summary>
    /// Describes room script (<c>.bes2</c>) enemy-type couplings (<c>EnemyDeathTypeAll</c> opcode <c>0x0B2</c>,
    /// <c>cond = 25</c> trigger, and <c>ObjPosSetOff</c> opcode <c>0x0F1</c>).
    /// Swapping the checked or repositioned enemy's type without patching the script breaks the trigger or reposition.
    /// </summary>
    public sealed class ArrangeEnemyScriptCheck
    {
        public ushort RoomId { get; }
        public string RoomCode { get; }
        public ushort CanonicalRoomId { get; }
        public IReadOnlyList<byte> EnemyTypes { get; }
        public byte SubId { get; }
        public ArrangeEnemyScriptCheckKind Kinds { get; }
        public bool IsBossProgression { get; }

        public bool HasEnemyDeathTypeAllOpcode => (Kinds & ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllOpcode) != 0;
        public bool HasEnemyDeathTypeAllTrigger => (Kinds & ArrangeEnemyScriptCheckKind.EnemyDeathTypeAllTrigger) != 0;
        public bool HasObjPosSetOffOpcode => (Kinds & ArrangeEnemyScriptCheckKind.ObjPosSetOffOpcode) != 0;

        internal ArrangeEnemyScriptCheck(
            ushort roomId,
            string roomCode,
            ushort canonicalRoomId,
            byte[] enemyTypes,
            byte subId,
            ArrangeEnemyScriptCheckKind kinds,
            bool isBossProgression)
        {
            RoomId = roomId;
            RoomCode = roomCode;
            CanonicalRoomId = canonicalRoomId;
            EnemyTypes = Array.AsReadOnly(enemyTypes);
            SubId = subId;
            Kinds = kinds;
            IsBossProgression = isBossProgression;
        }

        public bool Matches(byte enemyType, byte subId = 0)
        {
            if (subId != SubId)
                return false;

            for (var i = 0; i < EnemyTypes.Count; i++)
            {
                if (EnemyTypes[i] == enemyType)
                    return true;
            }
            return false;
        }

        public bool Matches(byte enemyType, byte subId, ArrangeEnemyScriptCheckKind kinds)
        {
            return (Kinds & kinds) != 0 && Matches(enemyType, subId);
        }

        public override string ToString()
        {
            var types = new string[EnemyTypes.Count];
            for (var i = 0; i < EnemyTypes.Count; i++)
                types[i] = $"0x{EnemyTypes[i]:X2}";
            return $"{RoomCode} (0x{RoomId:X2}): [{string.Join(", ", types)}] sub {SubId} ({Kinds})";
        }
    }
}
