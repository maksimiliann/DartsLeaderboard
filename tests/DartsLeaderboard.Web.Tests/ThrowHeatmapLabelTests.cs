using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Web.Components.Pages;

namespace DartsLeaderboard.Web.Tests;

public class ThrowHeatmapLabelTests
{
    [Theory]
    [InlineData(DartRingDto.Triple, 20, 14, "Трипл 20 · 14")]
    [InlineData(DartRingDto.Miss, 5, 2, "Мимо 5 · 2")]
    [InlineData(DartRingDto.Single, 18, 1, "Сингл 18 · 1")]
    [InlineData(DartRingDto.Double, 16, 3, "Дабл 16 · 3")]
    public void NumberedZone_UsesRingName(DartRingDto ring, int sector, int count, string expected)
    {
        Assert.Equal(expected, ThrowHeatmapLabel.For(ring, sector, count));
    }

    [Fact]
    public void Bulls_UseTheirScores()
    {
        Assert.Equal("25 · 3", ThrowHeatmapLabel.For(DartRingDto.OuterBull, null, 3));
        Assert.Equal("50 · 1", ThrowHeatmapLabel.For(DartRingDto.InnerBull, null, 1));
    }
}
