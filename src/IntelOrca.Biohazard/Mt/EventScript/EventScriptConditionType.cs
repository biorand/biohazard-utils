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

        public const uint ActionInZone = 1;
        public const uint ExamineZone = 2;
        public const uint EnterZone = 4;
        public const uint LeaveZone = 5;
        public const uint RoomEntry = 6;
        public const uint UseItemInZone = 8;
        public const uint ItemPickupFlag = 10;
        public const uint StoryFlagRange = 11;
        public const uint ContinuousCheck = 12;
        public const uint EitherInZone = 14;
        public const uint EitherLeaveZone = 15;
        public const uint ItemPickupEvent = 17;
        public const uint RoomInit = 18;

        /// <summary>
        /// Fires when all enemies of entity type <see cref="EventScriptTrigger.Param1"/>
        /// (sub-id <see cref="EventScriptTrigger.Param2"/>) in the room are dead
        /// (<c>0x00D97368[25] = 0x00565DF0</c>).
        /// </summary>
        public const uint EnemyDeathTypeAll = 25;

        public const uint ObjectEnterZone = 26;
        public const uint ObjectLeaveZone = 27;
        public const uint DirectUseItem = 30;
        public const uint DoorInteract = 31;
        public const uint PuzzleObjectEnterZone = 34;
        public const uint CameraCut = 35;
        public const uint PostInit = 36;
        public const uint RoomTick = 37;
        public const uint PuzzleObjectLeaveZone = 40;

        /// <summary>
        /// Gets a short name for a documented condition type, or null if not yet named.
        /// </summary>
        public static string? GetName(uint conditionType)
        {
            switch (conditionType)
            {
                case ActionInZone: return "ActionInZone";
                case ExamineZone: return "ExamineZone";
                case EnterZone: return "EnterZone";
                case LeaveZone: return "LeaveZone";
                case RoomEntry: return "RoomEntry";
                case UseItemInZone: return "UseItemInZone";
                case ItemPickupFlag: return "ItemPickupFlag";
                case StoryFlagRange: return "StoryFlagRange";
                case ContinuousCheck: return "ContinuousCheck";
                case EitherInZone: return "EitherInZone";
                case EitherLeaveZone: return "EitherLeaveZone";
                case ItemPickupEvent: return "ItemPickupEvent";
                case RoomInit: return "RoomInit";
                case EnemyDeathTypeAll: return "EnemyDeathTypeAll";
                case ObjectEnterZone: return "ObjectEnterZone";
                case ObjectLeaveZone: return "ObjectLeaveZone";
                case DirectUseItem: return "DirectUseItem";
                case DoorInteract: return "DoorInteract";
                case PuzzleObjectEnterZone: return "PuzzleObjectEnterZone";
                case CameraCut: return "CameraCut";
                case PostInit: return "PostInit";
                case RoomTick: return "RoomTick";
                case PuzzleObjectLeaveZone: return "PuzzleObjectLeaveZone";
                default: return null;
            }
        }

        /// <summary>
        /// True when <see cref="EventScriptTrigger.Param1"/> indexes a zone in <c>*b.evc2</c>
        /// (or <c>0xFFFFFFFF</c> for anywhere in the room on <see cref="UseItemInZone"/>).
        /// </summary>
        public static bool UsesEventZone(uint conditionType)
        {
            switch (conditionType)
            {
                case ActionInZone:
                case ExamineZone:
                case EnterZone:
                case LeaveZone:
                case UseItemInZone:
                case EitherInZone:
                case EitherLeaveZone:
                case ObjectEnterZone:
                case ObjectLeaveZone:
                case DoorInteract:
                case PuzzleObjectEnterZone:
                case PuzzleObjectLeaveZone:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// True when <see cref="EventScriptTrigger.Param1"/> indexes a zone in <c>*c.evc2</c>
        /// (verified in <c>re0hd.exe</c> <c>0x566600</c> calling <c>0x53FAA0(scene, pos, 1)</c>).
        /// </summary>
        public static bool UsesCameraZone(uint conditionType)
        {
            return conditionType == DirectUseItem;
        }

        /// <summary>
        /// True when <see cref="EventScriptTrigger.Param1"/> is a bitmask of active camera indices
        /// (<c>1 &lt;&lt; cameraIndex</c>).
        /// </summary>
        public static bool UsesCameraMask(uint conditionType)
        {
            return conditionType == CameraCut;
        }

        /// <summary>
        /// True when <see cref="EventScriptTrigger.Param1"/> is an <c>mEntry</c> spawn index in the room's <c>.bscn</c>.
        /// </summary>
        public static bool UsesRoomEntry(uint conditionType)
        {
            return conditionType == RoomEntry;
        }

        /// <summary>
        /// True when <see cref="EventScriptTrigger.Param2"/> specifies an inventory item ID.
        /// </summary>
        public static bool UsesItemParam2(uint conditionType)
        {
            return conditionType == UseItemInZone || conditionType == DirectUseItem;
        }
    }
}
