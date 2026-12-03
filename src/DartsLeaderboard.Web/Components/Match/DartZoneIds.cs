using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Web.Components.Match;

public static class DartZoneIds
{
    public static ThrowDartDto ToDto(int points, bool isDouble, string? zoneId)
    {
        if (string.IsNullOrWhiteSpace(zoneId))
        {
            throw new ArgumentException("У дротика нет зоны.", nameof(zoneId));
        }

        if (zoneId == "25")
        {
            return new ThrowDartDto(points, isDouble, new DartZoneDto(null, DartRingDto.OuterBull));
        }

        if (zoneId == "50")
        {
            return new ThrowDartDto(points, isDouble, new DartZoneDto(null, DartRingDto.InnerBull));
        }

        var separator = zoneId.LastIndexOf('-');
        if (separator <= 0 || separator == zoneId.Length - 1)
        {
            throw new ArgumentException($"Неизвестная зона {zoneId}.", nameof(zoneId));
        }

        var ring = zoneId[..separator] switch
        {
            "x1i" or "x1o" => DartRingDto.Single,
            "x2" => DartRingDto.Double,
            "x3" => DartRingDto.Triple,
            "miss" => DartRingDto.Miss,
            _ => throw new ArgumentException($"Неизвестная зона {zoneId}.", nameof(zoneId))
        };
        var sector = int.Parse(zoneId[(separator + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        return new ThrowDartDto(points, isDouble, new DartZoneDto(sector, ring));
    }
}
