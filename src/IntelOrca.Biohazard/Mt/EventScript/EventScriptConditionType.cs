namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// Trigger condition types (<see cref="EventScriptTrigger.ConditionType"/>) indexing the 45-entry
    /// condition evaluator table in <c>re0hd.exe</c> (<c>0xD97368</c>).
    /// </summary>
    public static class EventScriptConditionType
    {
        /// <summary>
        /// Total number of condition evaluators in <c>re0hd.exe</c> (<c>0..44</c>).
        /// </summary>
        public const int Count = 45;

        public const uint ExamineZone = 2;
        public const uint EnterZone = 4;
        public const uint RoomEntry = 6;
        public const uint UseItemInZone = 8;
        public const uint ContinuousCheck = 12;
        public const uint EitherInZone = 14;
        public const uint RoomInit = 18;

        /// <summary>
        /// Fires when all enemies of entity type <see cref="EventScriptTrigger.Param1"/>
        /// (sub-id <see cref="EventScriptTrigger.Param2"/>) in the room are dead
        /// (<c>0x00D97368[25] = 0x00565DF0</c>).
        /// </summary>
        public const uint EnemyDeathTypeAll = 25;

        public const uint DirectUseItem = 30;
        public const uint DoorInteract = 31;
        public const uint CameraCut = 35;
        public const uint PostInit = 36;
        public const uint RoomTick = 37;

        /// <summary>
        /// Gets a short name for a documented condition type, or null if not yet named.
        /// </summary>
        public static string? GetName(uint conditionType)
        {
            switch (conditionType)
            {
                case ExamineZone: return "ExamineZone";
                case EnterZone: return "EnterZone";
                case RoomEntry: return "RoomEntry";
                case UseItemInZone: return "UseItemInZone";
                case ContinuousCheck: return "ContinuousCheck";
                case EitherInZone: return "EitherInZone";
                case RoomInit: return "RoomInit";
                case EnemyDeathTypeAll: return "EnemyDeathTypeAll";
                case DirectUseItem: return "DirectUseItem";
                case DoorInteract: return "DoorInteract";
                case CameraCut: return "CameraCut";
                case PostInit: return "PostInit";
                case RoomTick: return "RoomTick";
                default: return null;
            }
        }
    }
}
