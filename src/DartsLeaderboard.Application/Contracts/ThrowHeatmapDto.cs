namespace DartsLeaderboard.Application.Contracts;

public sealed record ThrowHeatmapZoneDto(int? Sector, DartRingDto Ring, int Count);

public sealed record ThrowHeatmapDto(int TotalDarts, IReadOnlyList<ThrowHeatmapZoneDto> Zones);
