using IntelOrca.Biohazard.Mt;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestMtHash
    {
        [Theory]
        [InlineData("rTexture", 0x241F5DEBu)]
        [InlineData("rModel", 0x58A15856u)]
        [InlineData("rMaterial", 0x2749C8A8u)]
        [InlineData("rScheduler", 0x4C0DB839u)]
        [InlineData("rChainCol", 0x0026E7FFu)]
        public void GetTypeHash(string name, uint expected)
        {
            Assert.Equal(expected, MtHash.GetTypeHash(name));
        }

        [Fact]
        public void Crc32NoFinalXor_IsInverseOfCrc32()
        {
            // CRC-32 of "123456789" is 0xCBF43926
            var data = System.Text.Encoding.ASCII.GetBytes("123456789");
            Assert.Equal(~0xCBF43926u, MtHash.Crc32NoFinalXor(data));
        }
    }
}
