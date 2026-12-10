using DartsLeaderboard.Application.Abstractions;
using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Application.Reports;

public sealed class GetThrowHeatmapService(IThrowHeatmapQueries queries)
{
    public Task<ThrowHeatmapDto> ExecuteAsync(
        int? playerId,
        GameModeOption? mode,
        CancellationToken cancellationToken = default) =>
        queries.GetAsync(playerId, mode, cancellationToken);
}
