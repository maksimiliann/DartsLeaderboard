using DartsLeaderboard.Domain.Common;
using DartsLeaderboard.Domain.Matches;

namespace DartsLeaderboard.Domain.Tests;

public class MatchThrowTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 18, 20, 0, 0, TimeSpan.Zero);

    private static Match X01(int startingScore = 301, int participants = 2) =>
        MatchTestFactory.Create(MatchSettings.X01(startingScore), participants);

    [Fact]
    public void RecordThrow_AssignsRoundAndParticipantInTurnOrder()
    {
        var match = X01();

        var first = match.RecordThrow(60, Now).Value!;
        var second = match.RecordThrow(45, Now).Value!;
        var third = match.RecordThrow(20, Now).Value!;

        Assert.Equal(match.Participants[0].Id, first.ParticipantId);
        Assert.Equal(1, first.RoundNumber);
        Assert.Equal(match.Participants[1].Id, second.ParticipantId);
        Assert.Equal(1, second.RoundNumber);
        Assert.Equal(match.Participants[0].Id, third.ParticipantId);
        Assert.Equal(2, third.RoundNumber);
        Assert.Equal(2, match.CurrentRoundNumber);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(181)]
    public void RecordThrow_RejectsPointsOutOfRange(int points)
    {
        var result = X01().RecordThrow(points, Now);

        Assert.Equal(DomainErrorCode.PointsOutOfRange, result.Error);
    }

    [Fact]
    public void RecordThrow_ZeroIsAllowed()
    {
        var match = X01();

        Assert.True(match.RecordThrow(0, Now).IsSuccess);
        Assert.Equal(301, match.Rules.RunningValueAfterRound(match, match.Participants[0], 1));
    }

    [Fact]
    public void RecordThrow_BustRecordsZeroAndPassesTurn()
    {
        var match = X01(50);

        var result = match.RecordThrow(60, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value!.Points);
        Assert.Equal(50, match.Rules.RunningValueAfterRound(match, match.Participants[0], 1));
        Assert.Equal(match.Participants[1].Id, match.CurrentParticipant!.Id);
    }

    [Fact]
    public void RecordThrow_LeaveOneRecordsZeroAndPassesTurn()
    {
        var match = X01(50);

        var result = match.RecordThrow(49, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value!.Points);
        Assert.Equal(50, match.Rules.RunningValueAfterRound(match, match.Participants[0], 1));
        Assert.Equal(match.Participants[1].Id, match.CurrentParticipant!.Id);
    }

    [Fact]
    public void RecordThrow_NonDoubleCheckoutRecordsZeroAndPassesTurn()
    {
        var match = X01(40);

        var result = match.RecordThrow(40, Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value!.Points);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Equal(match.Participants[1].Id, match.CurrentParticipant!.Id);
    }

    [Fact]
    public void RecordThrow_DoubleOnFirstDartFinishesMatch()
    {
        var match = X01(40);
        var result = match.RecordThrow([new VisitDart(40, true)], Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(40, result.Value!.Points);
        Assert.Equal(MatchStatus.Finished, match.Status);
        Assert.Equal(Now, match.FinishedAt);
        Assert.Equal(match.Participants[0].Id, match.WinnerParticipantId);
        Assert.Null(match.CurrentParticipant);
    }

    [Fact]
    public void RecordThrow_DoubleOnSecondDartFinishesMatch()
    {
        var match = X01(40);
        var result = match.RecordThrow(
            [new VisitDart(20, false), new VisitDart(20, true)],
            Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(40, result.Value!.Points);
        Assert.Equal(MatchStatus.Finished, match.Status);
    }

    [Fact]
    public void RecordThrow_RejectedAfterMatchFinished()
    {
        var match = X01(40);
        match.RecordThrow([new VisitDart(40, true)], Now);

        var result = match.RecordThrow(20, Now);

        Assert.Equal(DomainErrorCode.MatchNotInProgress, result.Error);
    }

    [Fact]
    public void UndoLastThrow_RemovesThrowAndReopensMatch()
    {
        var match = X01(40);
        match.RecordThrow([new VisitDart(40, true)], Now);

        var result = match.UndoLastThrow();

        Assert.True(result.IsSuccess);
        Assert.Empty(match.Throws);
        Assert.Equal(MatchStatus.InProgress, match.Status);
        Assert.Null(match.FinishedAt);
        Assert.Null(match.WinnerParticipantId);
        Assert.Equal(match.Participants[0].Id, match.CurrentParticipant!.Id);
    }

    [Fact]
    public void UndoLastThrow_FailsWhenNoThrows()
    {
        Assert.Equal(DomainErrorCode.NoThrowsToUndo, X01().UndoLastThrow().Error);
    }

    [Fact]
    public void Abandon_MarksMatchAbandoned()
    {
        var match = X01();

        var result = match.Abandon(Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(MatchStatus.Abandoned, match.Status);
        Assert.Equal(Now, match.FinishedAt);
        Assert.Equal(DomainErrorCode.MatchNotInProgress, match.RecordThrow(20, Now).Error);
    }

    [Fact]
    public void CompletedRoundCount_CountsRecordedRounds()
    {
        var match = X01().WithThrows(60, 40, 20);

        Assert.Equal(2, match.CompletedRoundCount);
    }

    [Fact]
    public void RecordThrow_StoresEachDartZone()
    {
        var match = X01();

        var result = match.RecordThrow(
            [
                new VisitDart(20, false, new DartZone(20, DartRing.Single)),
                new VisitDart(60, false, new DartZone(20, DartRing.Triple)),
                new VisitDart(0, false, new DartZone(5, DartRing.Miss))
            ],
            Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(80, result.Value!.Points);
        var darts = result.Value.Darts.OrderBy(dart => dart.Ordinal).ToList();
        Assert.Equal((1, 20, DartRing.Single), (darts[0].Ordinal, darts[0].Sector, darts[0].Ring));
        Assert.Equal((2, 20, DartRing.Triple), (darts[1].Ordinal, darts[1].Sector, darts[1].Ring));
        Assert.Equal((3, 5, DartRing.Miss), (darts[2].Ordinal, darts[2].Sector, darts[2].Ring));
    }

    [Fact]
    public void RecordThrow_StoresBullsWithoutSector()
    {
        var match = X01();

        var result = match.RecordThrow(
            [
                new VisitDart(25, false, new DartZone(null, DartRing.OuterBull)),
                new VisitDart(50, true, new DartZone(null, DartRing.InnerBull))
            ],
            Now);

        var darts = result.Value!.Darts.OrderBy(dart => dart.Ordinal).ToList();
        Assert.Equal((1, null, DartRing.OuterBull), (darts[0].Ordinal, darts[0].Sector, darts[0].Ring));
        Assert.Equal((2, null, DartRing.InnerBull), (darts[1].Ordinal, darts[1].Sector, darts[1].Ring));
    }

    [Fact]
    public void RecordThrow_BustKeepsDartsAndScoresZero()
    {
        var match = X01(50);

        var result = match.RecordThrow(
            [new VisitDart(60, false, new DartZone(20, DartRing.Triple))],
            Now);

        Assert.Equal(0, result.Value!.Points);
        Assert.Equal(50, match.Rules.RunningValueAfterRound(match, match.Participants[0], 1));
        var dart = Assert.Single(result.Value.Darts);
        Assert.Equal(DartRing.Triple, dart.Ring);
        Assert.Equal(20, dart.Sector);
    }

    [Fact]
    public void RecordThrow_EarlyCheckoutStoresOnlyThrownDarts()
    {
        var match = X01(40);

        var result = match.RecordThrow(
            [
                new VisitDart(20, false, new DartZone(20, DartRing.Single)),
                new VisitDart(20, true, new DartZone(10, DartRing.Double))
            ],
            Now);

        Assert.Equal(40, result.Value!.Points);
        Assert.Equal(MatchStatus.Finished, match.Status);
        Assert.Equal(2, result.Value.Darts.Count);
    }

    [Fact]
    public void RecordThrow_ThreeMissesScoreZeroAndStoreDarts()
    {
        var match = X01();
        var miss = new VisitDart(0, false, new DartZone(12, DartRing.Miss));

        var result = match.RecordThrow([miss, miss, miss], Now);

        Assert.Equal(0, result.Value!.Points);
        Assert.Equal(3, result.Value.Darts.Count);
    }

    [Theory]
    [InlineData(20, false, 20, DartRing.Double)]
    [InlineData(50, true, null, DartRing.OuterBull)]
    [InlineData(25, false, 1, DartRing.Single)]
    public void RecordThrow_RejectsZoneThatDoesNotMatchPoints(
        int points, bool isDouble, int? sector, DartRing ring)
    {
        var match = X01();

        var result = match.RecordThrow(
            [new VisitDart(points, isDouble, new DartZone(sector, ring))],
            Now);

        Assert.Equal(DomainErrorCode.InvalidDartZone, result.Error);
        Assert.Empty(match.Throws);
    }

    [Fact]
    public void RecordThrow_RejectsMixedZonedAndUnzonedDarts()
    {
        var match = X01();

        var result = match.RecordThrow(
            [
                new VisitDart(20, false, new DartZone(20, DartRing.Single)),
                new VisitDart(20, false)
            ],
            Now);

        Assert.Equal(DomainErrorCode.InvalidDartZone, result.Error);
        Assert.Empty(match.Throws);
    }

    [Fact]
    public void RecordThrow_RejectsFourthDart()
    {
        var match = X01();
        var dart = new VisitDart(1, false, new DartZone(1, DartRing.Single));

        var result = match.RecordThrow([dart, dart, dart, dart], Now);

        Assert.Equal(DomainErrorCode.InvalidDartZone, result.Error);
        Assert.Empty(match.Throws);
    }

    [Fact]
    public void RecordThrow_WithoutZoneStoresNoDarts()
    {
        var match = X01();

        var result = match.RecordThrow(26, Now);

        Assert.Equal(26, result.Value!.Points);
        Assert.Empty(result.Value.Darts);
    }

    [Fact]
    public void RecordThrow_EmptyListScoresZeroWithoutDarts()
    {
        var match = X01();

        var result = match.RecordThrow([], Now);

        Assert.Equal(0, result.Value!.Points);
        Assert.Empty(result.Value.Darts);
    }

    [Fact]
    public void UndoLastThrow_DropsStoredDarts()
    {
        var match = X01();
        match.RecordThrow(
            [new VisitDart(20, false, new DartZone(20, DartRing.Single))],
            Now);
        Assert.Single(match.Throws.Single().Darts);

        var result = match.UndoLastThrow();

        Assert.True(result.IsSuccess);
        Assert.Empty(match.Throws);
    }
}
