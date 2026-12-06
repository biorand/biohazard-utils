using System;
using System.Text;

namespace IntelOrca.Biohazard.Mt
{
    /// <summary>
    /// Hash functions used by the MT Framework engine.
    /// </summary>
    public static class MtHash
    {
        private static readonly uint[] g_crcTable = CreateCrcTable();

        private static uint[] CreateCrcTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                var c = i;
                for (var k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                table[i] = c;
            }
            return table;
        }

        /// <summary>
        /// CRC-32 (IEEE 802.3 polynomial, reflected, initial value 0xFFFFFFFF) without the final
        /// inversion. This is sometimes called JAMCRC and equals the bitwise NOT of the standard CRC-32.
        /// </summary>
        public static uint Crc32NoFinalXor(ReadOnlySpan<byte> data)
        {
            var crc = 0xFFFFFFFF;
            foreach (var b in data)
                crc = g_crcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc;
        }

        /// <summary>
        /// Gets the hash of a type name as used by the MT Framework run-time type information (DTI),
        /// e.g. the type hash of a resource in an ARC file. For example "rTexture" hashes to 0x241F5DEB.
        /// </summary>
        public static uint GetTypeHash(string typeName)
        {
            if (typeName == null)
                throw new ArgumentNullException(nameof(typeName));
            return Crc32NoFinalXor(Encoding.ASCII.GetBytes(typeName)) & 0x7FFFFFFF;
        }
    }
}
