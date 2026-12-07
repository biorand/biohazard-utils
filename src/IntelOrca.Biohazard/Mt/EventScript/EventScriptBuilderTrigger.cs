using System.Diagnostics;

namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// An editable trigger entry of an <see cref="EventScriptFile.Builder"/>.
    /// </summary>
    [DebuggerDisplay("{ToString(),nq}")]
    public sealed class EventScriptBuilderTrigger
    {
        private EventScriptBuilderInstruction? _target;
        private uint _rawCodeOffset;

        public uint ConditionType { get; set; }

        /// <summary>
        /// Target instruction in <see cref="EventScriptFile.Builder.Instructions"/>. Setting this clears
        /// <see cref="RawCodeOffset"/>. When <see cref="Target"/> is null and <see cref="RawCodeOffset"/>
        /// is 0, the trigger is written disabled (<c>codeOffset = 0</c>).
        /// </summary>
        public EventScriptBuilderInstruction? Target
        {
            get => _target;
            set
            {
                _target = value;
                _rawCodeOffset = 0;
            }
        }

        /// <summary>
        /// Explicit file offset written when <see cref="Target"/> is null. Setting this clears
        /// <see cref="Target"/>.
        /// </summary>
        public uint RawCodeOffset
        {
            get => _rawCodeOffset;
            set
            {
                _rawCodeOffset = value;
                _target = null;
            }
        }

        public uint Param1 { get; set; }
        public uint Param2 { get; set; }

        public bool IsDisabled => _target == null && _rawCodeOffset == 0;

        public EventScriptBuilderTrigger()
        {
        }

        public EventScriptBuilderTrigger(
            uint conditionType,
            EventScriptBuilderInstruction? target,
            uint param1 = 0,
            uint param2 = 0)
        {
            ConditionType = conditionType;
            _target = target;
            Param1 = param1;
            Param2 = param2;
        }

        public EventScriptBuilderTrigger(EventScriptTrigger trigger, EventScriptBuilderInstruction? target = null)
        {
            ConditionType = trigger.ConditionType;
            Param1 = trigger.Param1;
            Param2 = trigger.Param2;
            if (target != null)
                _target = target;
            else
                _rawCodeOffset = trigger.CodeOffset;
        }

        public void Disable()
        {
            _target = null;
            _rawCodeOffset = 0;
        }

        public EventScriptBuilderTrigger Clone()
        {
            var clone = new EventScriptBuilderTrigger
            {
                ConditionType = ConditionType,
                Param1 = Param1,
                Param2 = Param2,
            };
            if (_target != null)
                clone._target = _target;
            else
                clone._rawCodeOffset = _rawCodeOffset;
            return clone;
        }

        public override string ToString()
        {
            if (_target != null)
            {
                var name = EventScriptConditionType.GetName(ConditionType);
                var condStr = name != null ? $"{name} ({ConditionType})" : $"cond {ConditionType}";
                return $"{condStr} -> [{_target.Info.Name}] (p1={Param1}, p2={Param2})";
            }
            return EventScriptTrigger.Describe(ConditionType, _rawCodeOffset, Param1, Param2);
        }
    }
}
