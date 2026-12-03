using DartsLeaderboard.Application.Abstractions;
using DartsLeaderboard.Application.Common;
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Domain.Common;
using DartsLeaderboard.Domain.Matches;

namespace DartsLeaderboard.Application.Matches;

public sealed class RecordThrowService(IMatchRepository matches, IClock clock, IMatchNotifier notifier)
{
    public Task<OperationResult<MatchStateDto>> ExecuteAsync(
        int matchId,
        int points,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(matchId, [new ThrowDartDto(points, false)], cancellationToken);

    public async Task<OperationResult<MatchStateDto>> ExecuteAsync(
        int matchId,
        IReadOnlyList<ThrowDartDto> darts,
        CancellationToken cancellationToken = default)
    {
        var match = await matches.GetAsync(matchId, cancellationToken);
        if (match is null)
        {
            return OperationResult<MatchStateDto>.Fail(DomainErrorCode.MatchNotFound);
        }

        var visit = darts.Select(dart => new VisitDart(dart.Points, dart.IsDouble, ToZone(dart.Zone))).ToList();
        var recorded = match.RecordThrow(visit, clock.UtcNow);
        if (!recorded.IsSuccess)
        {
            return OperationResult<MatchStateDto>.Fail(recorded.Error!.Value);
        }

        try
        {
            await matches.SaveChangesAsync(cancellationToken);
        }
        catch (MatchConflictException)
        {
            return OperationResult<MatchStateDto>.Fail(DomainErrorCode.RoundAlreadyRecorded);
        }

        var state = MatchStateMapper.ToDto(match);
        notifier.NotifyChanged(matchId, state);
        return OperationResult<MatchStateDto>.Success(state);
    }

    private static DartZone? ToZone(DartZoneDto? zone) =>
        zone is { } value ? new DartZone(value.Sector, ToRing(value.Ring)) : null;

    private static DartRing ToRing(DartRingDto ring) => ring switch
    {
        DartRingDto.Single => DartRing.Single,
        DartRingDto.Double => DartRing.Double,
        DartRingDto.Triple => DartRing.Triple,
        DartRingDto.Miss => DartRing.Miss,
        DartRingDto.OuterBull => DartRing.OuterBull,
        DartRingDto.InnerBull => DartRing.InnerBull,
        _ => throw new ArgumentOutOfRangeException(nameof(ring))
    };
}
