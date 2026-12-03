using DartsLeaderboard.Application.Abstractions;
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Domain.Matches;
using Microsoft.EntityFrameworkCore;

namespace DartsLeaderboard.Infrastructure.Persistence.Queries;

public sealed class ThrowHeatmapQueries(DartsDbContext context) : IThrowHeatmapQueries
{
    public async Task<ThrowHeatmapDto> GetAsync(int? playerId, CancellationToken cancellationToken)
    {
        var rows = await (
            from dart in context.Set<ThrowDart>()
            join visit in context.Set<Throw>() on dart.ThrowId equals visit.Id
            join participant in context.Set<MatchParticipant>() on visit.ParticipantId equals participant.Id
            where playerId == null || participant.PlayerId == playerId
            group dart by new { dart.Sector, dart.Ring } into zone
            select new { zone.Key.Sector, zone.Key.Ring, Count = zone.Count() }
        ).ToListAsync(cancellationToken);

        var zones = rows
            .Select(row => new ThrowHeatmapZoneDto(row.Sector, ToDto(row.Ring), row.Count))
            .ToList();
        return new ThrowHeatmapDto(zones.Sum(zone => zone.Count), zones);
    }

    private static DartRingDto ToDto(DartRing ring) => ring switch
    {
        DartRing.Single => DartRingDto.Single,
        DartRing.Double => DartRingDto.Double,
        DartRing.Triple => DartRingDto.Triple,
        DartRing.Miss => DartRingDto.Miss,
        DartRing.OuterBull => DartRingDto.OuterBull,
        DartRing.InnerBull => DartRingDto.InnerBull,
        _ => throw new ArgumentOutOfRangeException(nameof(ring))
    };
}
