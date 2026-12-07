namespace IntelOrca.Biohazard.Mt.Xfs
{
    /// <summary>
    /// MT Framework XFS property type codes observed in Resident Evil 0 HD binary XFS v15 assets.
    /// </summary>
    public enum XfsPropertyType : byte
    {
        Undefined = 0x00,
        Class = 0x01,
        ClassRef = 0x02,
        Bool = 0x03,
        S8 = 0x04,
        S16 = 0x05,
        S32 = 0x06,
        S64 = 0x07,
        U8 = 0x08,
        U16 = 0x09,
        U32 = 0x0A,
        U64 = 0x0B,
        F32 = 0x0C,
        F64 = 0x0D,
        String = 0x0E,
        Color = 0x0F,
        Point = 0x10,
        Size = 0x11,
        Rect = 0x12,
        Matrix44 = 0x13,
        Vector3Padded = 0x14,
        Vector4 = 0x15,
        Quaternion = 0x16,
        Float2 = 0x22,
        Float3 = 0x23,
        Float4 = 0x24,
        EventCollisionTriangle = 0x32,
        Custom = 0x80,
    }
}
