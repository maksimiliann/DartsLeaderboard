namespace DartsLeaderboard.Domain.Matches;

public readonly record struct VisitDart(int Points, bool IsDouble, DartZone? Zone = null);
