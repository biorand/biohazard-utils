using System;
using System.Linq;
using IntelOrca.Biohazard.Mt.Arc;
using Xunit;

namespace IntelOrca.Biohazard.Tests.Mt
{
    public class TestArcResourceTypes
    {
        [Fact]
        public void Known_HashesAndExtensionsAreUnique()
        {
            var known = ArcResourceTypes.Known;
            Assert.Equal(55, known.Count);
            Assert.Equal(known.Count, known.Select(x => x.Hash).Distinct().Count());
            Assert.Equal(known.Count, known.Select(x => x.Extension.ToLowerInvariant()).Distinct().Count());
            Assert.All(known, x => Assert.Equal(0u, x.Hash & 0x80000000));
        }

        [Theory]
        [InlineData(0x241F5DEBu, "tex")]
        [InlineData(0x58A15856u, "mod")]
        [InlineData(0x2749C8A8u, "mrl")]
        [InlineData(0x724DF879u, "xsew")]
        [InlineData(0x2282360Du, "jex")]
        public void KnownType(uint hash, string extension)
        {
            Assert.Equal(extension, ArcResourceTypes.GetExtension(hash));
            Assert.Equal(hash, ArcResourceTypes.GetHash(extension));
            Assert.Equal(hash, ArcResourceTypes.GetHash("." + extension.ToUpperInvariant()));
        }

        [Fact]
        public void UnknownType_RoundTripsAsHex()
        {
            const uint hash = 0x1234ABCD;
            Assert.Null(ArcResourceTypes.FromHash(hash));
            Assert.Equal("1234ABCD", ArcResourceTypes.GetExtension(hash));
            Assert.Equal(hash, ArcResourceTypes.GetHash("1234ABCD"));
            Assert.Equal(hash, ArcResourceTypes.GetHash("1234abcd"));
        }

        [Fact]
        public void UnknownExtension_Throws()
        {
            Assert.False(ArcResourceTypes.TryGetHash("nope", out _));
            Assert.Throws<ArgumentException>(() => ArcResourceTypes.GetHash("nope"));
        }
    }
}
