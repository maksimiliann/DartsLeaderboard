using Bunit;
using DartsLeaderboard.Application.Abstractions;
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Application.Reports;
using DartsLeaderboard.Web.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace DartsLeaderboard.Web.Tests;

public class LeaderboardTests : BunitContext, IAsyncLifetime
{
    private readonly RecordingHeatmapQueries _heatmap = new();

    public LeaderboardTests()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(new GetLeaderboardService(new EmptyLeaderboardQueries()));
        Services.AddSingleton(new GetRecordsService(new EmptyRecordQueries()));
        Services.AddSingleton(new GetMatchListService(new EmptyMatchQueries()));
        Services.AddSingleton<IClock, LeaderboardTestClock>();
        Services.AddSingleton<IWeeklyHighlightQueries, EmptyWeeklyHighlightQueries>();
        Services.AddSingleton<GetWeeklyHighlightsService>();
        Services.AddSingleton<IThrowHeatmapQueries>(_heatmap);
        Services.AddSingleton<GetThrowHeatmapService>();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    [Fact]
    public void ShowsWeekHighlightsButton()
    {
        var page = Render<Leaderboard>();

        var button = page.Find("[data-testid=week-highlights]");
        Assert.Contains("Итоги недели", button.TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Heatmap_LoadsForEveryoneAndRefetchesOnlyTheMap()
    {
        var page = Render<Leaderboard>();

        Assert.Contains("Попаданий с зонами пока нет", page.Markup, StringComparison.Ordinal);
        Assert.Equal([(null, GameModeOption.HighestTotal)], _heatmap.Requests);

        await page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(4));

        Assert.Equal(
            [(null, GameModeOption.HighestTotal), (4, GameModeOption.HighestTotal)],
            _heatmap.Requests);
    }

    [Fact]
    public async Task Heatmap_ModeChangeKeepsThePlayerAndRefetches()
    {
        var page = Render<Leaderboard>();

        await page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(4));
        await page.InvokeAsync(() => page.Instance.ChangeHeatmapMode(null));
        await page.InvokeAsync(() => page.Instance.ChangeHeatmapMode(GameModeOption.X01));

        Assert.Equal(
            [
                (null, GameModeOption.HighestTotal),
                (4, GameModeOption.HighestTotal),
                (4, null),
                (4, GameModeOption.X01)
            ],
            _heatmap.Requests);
    }

    [Fact]
    public async Task Heatmap_SecondChangeWaitsForTheFirstQueryToFinish()
    {
        var page = Render<Leaderboard>();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _heatmap.HoldNextQuery(release.Task);

        var first = page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(4));
        await _heatmap.FirstHeldStarted.WaitAsync(TimeSpan.FromSeconds(5));
        var second = page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(7));
        await Task.Delay(100);

        Assert.Equal(
            [(null, GameModeOption.HighestTotal), (4, GameModeOption.HighestTotal)],
            _heatmap.Requests);
        Assert.False(second.IsCompleted);

        release.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(
            [
                (null, GameModeOption.HighestTotal),
                (4, GameModeOption.HighestTotal),
                (7, GameModeOption.HighestTotal)
            ],
            _heatmap.Requests);
        Assert.Equal(1, _heatmap.MaxConcurrentQueries);
    }

    [Fact]
    public async Task Heatmap_FailureOfAwaitedRequestReachesTheCallerAndDoesNotBlockTheQueue()
    {
        var page = Render<Leaderboard>();
        _heatmap.FailNextQuery();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(4)));
        await page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(7));

        Assert.Equal(
            [
                (null, GameModeOption.HighestTotal),
                (4, GameModeOption.HighestTotal),
                (7, GameModeOption.HighestTotal)
            ],
            _heatmap.Requests);
    }

    private sealed class RecordingHeatmapQueries : IThrowHeatmapQueries
    {
        private readonly TaskCompletionSource _firstHeldStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task? _hold;
        private bool _fail;
        private int _running;

        public List<(int? PlayerId, GameModeOption? Mode)> Requests { get; } = [];
        public int MaxConcurrentQueries { get; private set; }
        public Task FirstHeldStarted => _firstHeldStarted.Task;

        public void HoldNextQuery(Task hold) => _hold = hold;

        public void FailNextQuery() => _fail = true;

        public async Task<ThrowHeatmapDto> GetAsync(
            int? playerId,
            GameModeOption? mode,
            CancellationToken cancellationToken)
        {
            Requests.Add((playerId, mode));
            var running = Interlocked.Increment(ref _running);
            MaxConcurrentQueries = Math.Max(MaxConcurrentQueries, running);
            try
            {
                var hold = Interlocked.Exchange(ref _hold, null);
                if (hold is not null)
                {
                    _firstHeldStarted.SetResult();
                    await hold;
                }

                if (_fail)
                {
                    _fail = false;
                    throw new InvalidOperationException("Запрос карты не удался");
                }

                return new ThrowHeatmapDto(0, Array.Empty<ThrowHeatmapZoneDto>());
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }
    }

    private sealed class EmptyLeaderboardQueries : ILeaderboardQueries
    {
        public Task<IReadOnlyList<LeaderboardRowDto>> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LeaderboardRowDto>>(Array.Empty<LeaderboardRowDto>());
    }

    private sealed class EmptyRecordQueries : IRecordQueries
    {
        public Task<IReadOnlyList<ClubRecordDto>> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ClubRecordDto>>(Array.Empty<ClubRecordDto>());
    }

    private sealed class EmptyMatchQueries : IMatchQueries
    {
        public Task<IReadOnlyList<MatchListItemDto>> ListAsync(
            MatchListFilter filter,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<MatchListItemDto>>(Array.Empty<MatchListItemDto>());

        public Task<IReadOnlyList<int>> GetLastParticipantPlayerIdsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<int>>(Array.Empty<int>());
    }

    private sealed class LeaderboardTestClock : IClock
    {
        public DateTimeOffset UtcNow => new(2026, 9, 9, 12, 0, 0, TimeSpan.Zero);
    }

    private sealed class EmptyWeeklyHighlightQueries : IWeeklyHighlightQueries
    {
        public Task<IReadOnlyList<WeeklyHighlightDto>> GetAsync(
            DateTimeOffset weekStart,
            DateTimeOffset weekEnd,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<WeeklyHighlightDto>>(WeeklyHighlights.From([], []));
    }
}
