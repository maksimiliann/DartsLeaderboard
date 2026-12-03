using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Web.Components.Pages;

public static class ThrowHeatmapLabel
{
    public static string For(DartRingDto ring, int? sector, int count) => ring switch
    {
        DartRingDto.OuterBull => $"25 · {count}",
        DartRingDto.InnerBull => $"50 · {count}",
        DartRingDto.Miss => $"Мимо {sector} · {count}",
        DartRingDto.Single => $"Сингл {sector} · {count}",
        DartRingDto.Double => $"Дабл {sector} · {count}",
        DartRingDto.Triple => $"Трипл {sector} · {count}",
        _ => throw new ArgumentOutOfRangeException(nameof(ring))
    };
}
