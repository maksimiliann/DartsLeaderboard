namespace DartsLeaderboard.Domain.Matches;

public sealed class Throw
{
    private readonly List<ThrowDart> _darts = [];

    private Throw() { }

    internal Throw(
        int participantId,
        int roundNumber,
        int points,
        DateTimeOffset recordedAt,
        IReadOnlyList<VisitDart> darts)
    {
        ParticipantId = participantId;
        RoundNumber = roundNumber;
        Points = points;
        RecordedAt = recordedAt;

        for (var index = 0; index < darts.Count; index++)
        {
            if (darts[index].Zone is { } zone)
            {
                _darts.Add(new ThrowDart(index + 1, zone));
            }
        }
    }

    public const int MaxPoints = 180;

    public int Id { get; private set; }
    public int MatchId { get; private set; }
    public int ParticipantId { get; private set; }
    public int RoundNumber { get; private set; }
    public int Points { get; private set; }
    public DateTimeOffset RecordedAt { get; private set; }
    public IReadOnlyCollection<ThrowDart> Darts => _darts;
}
