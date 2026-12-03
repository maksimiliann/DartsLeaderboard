using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Web.Components.Match;

namespace DartsLeaderboard.Web.Tests;

public class DartZoneIdsTests
{
    [Theory]
    [InlineData("x1i-20", DartRingDto.Single, 20)]
    [InlineData("x1o-20", DartRingDto.Single, 20)]
    [InlineData("x2-16", DartRingDto.Double, 16)]
    [InlineData("x3-20", DartRingDto.Triple, 20)]
    [InlineData("miss-5", DartRingDto.Miss, 5)]
    public void NumberedZone_ParsesRingAndSector(string zoneId, DartRingDto ring, int sector)
    {
        var dto = DartZoneIds.ToDto(points: 0, isDouble: false, zoneId);

        Assert.Equal(ring, dto.Zone!.Value.Ring);
        Assert.Equal(sector, dto.Zone.Value.Sector);
    }

    [Fact]
    public void Bulls_HaveNoSector()
    {
        var outer = DartZoneIds.ToDto(25, false, "25");
        var inner = DartZoneIds.ToDto(50, true, "50");

        Assert.Equal(DartRingDto.OuterBull, outer.Zone!.Value.Ring);
        Assert.Null(outer.Zone.Value.Sector);
        Assert.Equal(DartRingDto.InnerBull, inner.Zone!.Value.Ring);
        Assert.Null(inner.Zone.Value.Sector);
    }
}
