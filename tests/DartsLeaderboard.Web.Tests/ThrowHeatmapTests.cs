using Bunit;
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Web.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace DartsLeaderboard.Web.Tests;

public class ThrowHeatmapTests : BunitContext, IAsyncLifetime
{
    public ThrowHeatmapTests()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    [Fact]
    public void Empty_ShowsTextWithoutBoardOrLegend()
    {
        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, new ThrowHeatmapDto(0, [])));

        Assert.Equal("Попаданий с зонами пока нет", component.Find("[data-testid=heatmap-empty]").TextContent.Trim());
        Assert.Empty(component.FindAll("[data-testid=throw-heatmap-board]"));
        Assert.Empty(component.FindAll("[data-testid=heatmap-legend]"));
    }

    [Fact]
    public void Zones_PaintScaleAndLeaveZerosBare()
    {
        var initial = new ThrowHeatmapDto(6,
        [
            new ThrowHeatmapZoneDto(20, DartRingDto.Triple, 4),
            new ThrowHeatmapZoneDto(20, DartRingDto.Single, 2)
        ]);

        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, initial));

        var triple = component.Find("[data-zone=Triple-20]");
        var singles = component.FindAll("[data-zone=Single-20]");
        var bare = component.Find("[data-zone=Single-1]");

        Assert.Equal("rgb(255, 0, 0)", triple.GetAttribute("data-heat"));
        Assert.Equal(2, singles.Count);
        Assert.All(singles, slice => Assert.Equal("rgb(0, 0, 255)", slice.GetAttribute("data-heat")));
        Assert.Equal("", bare.GetAttribute("data-heat"));
        Assert.Equal("var(--mud-palette-background)", bare.GetAttribute("fill"));
        Assert.Equal("var(--mud-palette-text-primary)", bare.GetAttribute("stroke"));
        Assert.Contains("Трипл 20 · 4", component.Markup);
        Assert.Contains(ThrowHeatmapColor.LegendGradient, component.Find("[data-testid=heatmap-legend]").GetAttribute("style"));
    }

    [Fact]
    public void SingleCount_UsesSolidRedLegend()
    {
        var initial = new ThrowHeatmapDto(3,
        [
            new ThrowHeatmapZoneDto(20, DartRingDto.Triple, 3)
        ]);

        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, initial));

        var legend = component.Find("[data-testid=heatmap-legend]").GetAttribute("style");
        Assert.Contains("rgb(255, 0, 0)", legend, StringComparison.Ordinal);
        Assert.DoesNotContain("linear-gradient", legend, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SelectPlayer_ReportsThePlayerToThePage()
    {
        int? chosen = -1;
        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, new ThrowHeatmapDto(0, []))
            .Add(p => p.PlayerChanged, (int? playerId) =>
            {
                chosen = playerId;
                return Task.CompletedTask;
            }));

        await component.InvokeAsync(() => component.Instance.SelectPlayer(7));
        Assert.Equal(7, chosen);

        await component.InvokeAsync(() => component.Instance.SelectPlayer(0));
        Assert.Null(chosen);
    }

    [Fact]
    public async Task SelectMode_ReportsHighestTotalX01AndAll()
    {
        GameModeOption? chosen = GameModeOption.HighestTotal;
        var reported = false;
        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, new ThrowHeatmapDto(0, []))
            .Add(p => p.ModeChanged, (GameModeOption? mode) =>
            {
                chosen = mode;
                reported = true;
                return Task.CompletedTask;
            }));

        await component.InvokeAsync(() => component.Instance.SelectMode((int)GameModeOption.X01));
        Assert.Equal(GameModeOption.X01, chosen);

        await component.InvokeAsync(() => component.Instance.SelectMode((int)GameModeOption.HighestTotal));
        Assert.Equal(GameModeOption.HighestTotal, chosen);

        await component.InvokeAsync(() => component.Instance.SelectMode(0));
        Assert.True(reported);
        Assert.Null(chosen);
    }
}
