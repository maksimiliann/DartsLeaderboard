using DartsLeaderboard.Web.Components.Pages;

namespace DartsLeaderboard.Web.Tests;

public class ThrowHeatmapColorTests
{
    [Fact]
    public void Zero_IsUncolored()
    {
        Assert.Null(ThrowHeatmapColor.For(0, min: 1, max: 5));
    }

    [Fact]
    public void Min_IsBlue()
    {
        Assert.Equal("rgb(0, 0, 255)", ThrowHeatmapColor.For(2, min: 2, max: 6));
    }

    [Fact]
    public void Midpoint_IsGreen()
    {
        Assert.Equal("rgb(0, 255, 0)", ThrowHeatmapColor.For(4, min: 2, max: 6));
    }

    [Fact]
    public void Max_IsRed()
    {
        Assert.Equal("rgb(255, 0, 0)", ThrowHeatmapColor.For(6, min: 2, max: 6));
    }

    [Fact]
    public void EqualRange_IsRed()
    {
        Assert.Equal("rgb(255, 0, 0)", ThrowHeatmapColor.For(3, min: 3, max: 3));
    }
}
