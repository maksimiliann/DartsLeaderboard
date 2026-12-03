using DartsLeaderboard.Domain.Common;
using DartsLeaderboard.Domain.Matches.Rules;

namespace DartsLeaderboard.Domain.Matches;

public sealed class Match
{
    public const int MinParticipants = 2;

    private readonly List<MatchParticipant> _participants = new();
    private readonly List<Throw> _throws = new();

    private Match() { }

    public int Id { get; private set; }
    public GameMode Mode { get; private set; }
    public int? StartingScore { get; private set; }
    public int? RoundLimit { get; private set; }
    public MatchStatus Status { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? FinishedAt { get; private set; }
    public int? WinnerParticipantId { get; private set; }

    public IReadOnlyList<MatchParticipant> Participants =>
        _participants.OrderBy(p => p.SeatOrder).ToList();

    public IReadOnlyList<Throw> Throws =>
        _throws.OrderBy(t => t.RoundNumber).ThenBy(t => SeatOf(t.ParticipantId)).ToList();

    /// <summary>Навигация для EF Core: содержимое приватного списка без сортировки.</summary>
    public IReadOnlyCollection<MatchParticipant> AllParticipants => _participants;

    /// <summary>Навигация для EF Core: содержимое приватного списка без сортировки.</summary>
    public IReadOnlyCollection<Throw> AllThrows => _throws;

    public int CurrentRoundNumber => _throws.Count / _participants.Count + 1;

    public MatchParticipant? CurrentParticipant =>
        Status == MatchStatus.InProgress
            ? Participants[_throws.Count % _participants.Count]
            : null;

    public IGameRules Rules => GameRules.For(this);

    public int CompletedRoundCount => _throws.Count == 0 ? 0 : _throws.Max(t => t.RoundNumber);

    public Result<Throw> RecordThrow(int points, DateTimeOffset now) =>
        RecordThrow([new VisitDart(points, false)], now);

    public Result<Throw> RecordThrow(IReadOnlyList<VisitDart> darts, DateTimeOffset now)
    {
        if (Status != MatchStatus.InProgress)
        {
            return Result<Throw>.Failure(DomainErrorCode.MatchNotInProgress);
        }

        if (RejectZones(darts) is { } zoneError)
        {
            return zoneError;
        }

        var points = darts.Count == 0 ? 0 : darts.Sum(dart => dart.Points);
        if (points < 0 || points > Throw.MaxPoints || darts.Any(dart => dart.Points < 0 || dart.Points > Throw.MaxPoints))
        {
            return Result<Throw>.Failure(DomainErrorCode.PointsOutOfRange);
        }

        var participant = CurrentParticipant!;
        var rules = Rules;

        var validation = rules.ValidateThrow(this, participant, points);
        if (!validation.IsSuccess)
        {
            return Result<Throw>.Failure(validation.Error!.Value);
        }

        var recorded = new Throw(
            participant.Id,
            CurrentRoundNumber,
            rules.NormalizeVisit(this, participant, darts),
            now,
            darts);
        _throws.Add(recorded);

        var outcome = rules.Evaluate(this);
        if (outcome.IsFinished)
        {
            Status = MatchStatus.Finished;
            FinishedAt = now;
            WinnerParticipantId = outcome.WinnerParticipantId;
        }

        return Result<Throw>.Success(recorded);
    }

    private static Result<Throw>? RejectZones(IReadOnlyList<VisitDart> darts)
    {
        if (darts.Count > 3)
        {
            return Result<Throw>.Failure(DomainErrorCode.InvalidDartZone);
        }

        var zoned = darts.Count(dart => dart.Zone is not null);
        if (zoned != 0 && zoned != darts.Count)
        {
            return Result<Throw>.Failure(DomainErrorCode.InvalidDartZone);
        }

        if (zoned > 0 && darts.Any(dart => !ZoneMatches(dart)))
        {
            return Result<Throw>.Failure(DomainErrorCode.InvalidDartZone);
        }

        return null;
    }

    private static bool ZoneMatches(VisitDart dart)
    {
        var zone = dart.Zone!.Value;
        var sector = zone.Sector;
        return zone.Ring switch
        {
            DartRing.Single => sector is >= 1 and <= 20 && dart.Points == sector && !dart.IsDouble,
            DartRing.Double => sector is >= 1 and <= 20 && dart.Points == sector * 2 && dart.IsDouble,
            DartRing.Triple => sector is >= 1 and <= 20 && dart.Points == sector * 3 && !dart.IsDouble,
            DartRing.Miss => sector is >= 1 and <= 20 && dart.Points == 0 && !dart.IsDouble,
            DartRing.OuterBull => sector is null && dart.Points == 25 && !dart.IsDouble,
            DartRing.InnerBull => sector is null && dart.Points == 50 && dart.IsDouble,
            _ => false
        };
    }

    public Result UndoLastThrow()
    {
        if (Status == MatchStatus.Abandoned)
        {
            return Result.Failure(DomainErrorCode.MatchNotInProgress);
        }

        if (_throws.Count == 0)
        {
            return Result.Failure(DomainErrorCode.NoThrowsToUndo);
        }

        // Throws returns a sorted copy; remove the last recorded entry from _throws by identity.
        var last = _throws[^1];
        _throws.Remove(last);

        Status = MatchStatus.InProgress;
        FinishedAt = null;
        WinnerParticipantId = null;

        return Result.Success();
    }

    public Result Abandon(DateTimeOffset now)
    {
        if (Status != MatchStatus.InProgress)
        {
            return Result.Failure(DomainErrorCode.MatchNotInProgress);
        }

        Status = MatchStatus.Abandoned;
        FinishedAt = now;
        return Result.Success();
    }

    public static Result<Match> Start(MatchSettings settings, IReadOnlyList<int> playerIds, DateTimeOffset now)
    {
        var validation = settings.Validate();
        if (!validation.IsSuccess)
        {
            return Result<Match>.Failure(validation.Error!.Value);
        }

        if (playerIds.Count < MinParticipants)
        {
            return Result<Match>.Failure(DomainErrorCode.TooFewParticipants);
        }

        if (playerIds.Distinct().Count() != playerIds.Count)
        {
            return Result<Match>.Failure(DomainErrorCode.DuplicateParticipant);
        }

        var match = new Match
        {
            Mode = settings.Mode,
            StartingScore = settings.StartingScore,
            RoundLimit = settings.RoundLimit,
            Status = MatchStatus.InProgress,
            StartedAt = now
        };

        for (var seat = 0; seat < playerIds.Count; seat++)
        {
            match._participants.Add(new MatchParticipant(playerIds[seat], seat));
        }

        return Result<Match>.Success(match);
    }

    public int PointsOf(int participantId) =>
        _throws.Where(t => t.ParticipantId == participantId).Sum(t => t.Points);

    public int RoundCountOf(int participantId) =>
        _throws.Count(t => t.ParticipantId == participantId);

    internal int SeatOf(int participantId) =>
        _participants.FirstOrDefault(p => p.Id == participantId)?.SeatOrder ?? int.MaxValue;
}
