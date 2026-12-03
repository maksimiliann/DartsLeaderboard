using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Application.Abstractions;

public interface IThrowHeatmapQueries
{
    Task<ThrowHeatmapDto> GetAsync(int? playerId, CancellationToken cancellationToken);
}
