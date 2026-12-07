namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// Operand encoding tokens used by Resident Evil 0 HD (<c>.bes2</c>) bytecode instructions.
    /// All multi-byte operands are big-endian.
    /// </summary>
    public enum EventScriptOperandType : byte
    {
        /// <summary>Unsigned 8-bit integer (<c>U1</c>, 1 byte).</summary>
        U1,

        /// <summary>Signed 8-bit integer (<c>S1</c>, 1 byte).</summary>
        S1,

        /// <summary>Script register index (<c>Rn</c>, 1 byte).</summary>
        Rn,

        /// <summary>Unsigned 16-bit integer (<c>U2</c>, 2 bytes, also used for branch/call file offsets).</summary>
        U2,

        /// <summary>Signed 16-bit integer (<c>S2</c>, 2 bytes).</summary>
        S2,

        /// <summary>Flag index relative to the opcode's flag family base (<c>Fn</c>, 2 bytes).</summary>
        Fn,

        /// <summary>Unsigned 32-bit integer (<c>U4</c>, 4 bytes, also used for <c>EventExec</c> fork offset).</summary>
        U4,

        /// <summary>Signed 32-bit integer (<c>S4</c>, 4 bytes).</summary>
        S4,

        /// <summary>IEEE-754 big-endian 32-bit floating point value (<c>F4</c>, 4 bytes).</summary>
        F4,
    }
}
