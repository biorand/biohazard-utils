using System;
using System.Collections.Generic;

namespace IntelOrca.Biohazard.Mt.Arrange
{
    /// <summary>
    /// Describes a room script (<c>.bes2</c>) <c>EnemyDeathTypeAll(type, subId)</c> opcode check.
    /// Swapping the checked enemy's type without patching the script prevents the check from ever succeeding.
    /// </summary>
    public sealed class ArrangeEnemyScriptCheck
    {
        public ushort RoomId { get; }
        public string RoomCode { get; }
        public ushort CanonicalRoomId { get; }
        public IReadOnlyList<byte> EnemyTypes { get; }
        public byte SubId { get; }
        public bool IsBossProgression { get; }

        internal ArrangeEnemyScriptCheck(
            ushort roomId,
            string roomCode,
            ushort canonicalRoomId,
            byte[] enemyTypes,
            byte subId,
            bool isBossProgression)
        {
            RoomId = roomId;
            RoomCode = roomCode;
            CanonicalRoomId = canonicalRoomId;
            EnemyTypes = Array.AsReadOnly(enemyTypes);
            SubId = subId;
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

        public override string ToString()
        {
            var types = new string[EnemyTypes.Count];
            for (var i = 0; i < EnemyTypes.Count; i++)
                types[i] = $"0x{EnemyTypes[i]:X2}";
            return $"{RoomCode} (0x{RoomId:X2}): [{string.Join(", ", types)}] sub {SubId}";
        }
    }
}
