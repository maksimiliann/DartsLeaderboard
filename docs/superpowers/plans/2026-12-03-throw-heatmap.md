# Throw Heatmap Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Хранить каждый дротик визита отдельной зоной и показать на лидерборде однотонную мишень, где зоны красятся от синего к красному по частоте попаданий, с фильтром по игроку.

**Architecture:** Сумма визита остаётся в `Throw`. Зоны лежат в дочерней сущности `ThrowDart`. Домен отклоняет зону, которая не сходится с очками. Запрос группирует `throw_darts` по зоне и игроку. Мишень на лидерборде — отдельный компонент, геометрия прежняя, цвета ввода не используются.

**Tech Stack:** .NET 10, Blazor Server, MudBlazor 9.x, EF Core 10, PostgreSQL 16, xUnit, bUnit, Testcontainers.

**Спека:** `docs/superpowers/specs/2026-12-03-throw-heatmap-design.md`

## Global Constraints

- `DartsLeaderboard.Web` не ссылается на `DartsLeaderboard.Domain`. Кольцо в контракте — `DartRingDto`, в домене — `DartRing`.
- `DartsLeaderboard.Domain` без пакетных ссылок, включая EF Core.
- FluentAssertions не использовать. MediatR не использовать. Use case — класс с `ExecuteAsync`.
- Имена таблиц и столбцов — snake_case в конфигурации EF.
- Тексты UI и ошибок — на русском.
- Ошибка зоны: `DomainErrorCode.InvalidDartZone`, текст «Зона дротика не сходится с очками».
- Пустой список дротиков — визит на 0 без строк `throw_darts`, не ошибка.
- Смесь дротиков с зоной и без зоны, и список длиннее трёх — `InvalidDartZone`, визит не пишется.
- Внутренний и внешний сингл — одна зона `Single`. Идентификаторы `x1i-{сектор}` и `x1o-{сектор}` оба дают сингл.
- Диск карты `#f2f2f2`, границы `#2c2c2c`. Ноль попаданий не закрашивается.
- Шкала только по зонам с count > 0: 0 `rgb(0, 0, 255)`, 0.25 `rgb(0, 255, 255)`, 0.5 `rgb(0, 255, 0)`, 0.75 `rgb(255, 255, 0)`, 1 `rgb(255, 0, 0)`. Минимум равен максимуму — красный `rgb(255, 0, 0)`.
- Пустая карта: текст «Попаданий с зонами пока нет», без мишени и без легенды.
- `MatchStateDto` дротики не получает. Карты на странице матча нет.
- Старые визиты без дротиков на карту не попадают. Статус матча и режим выборку не фильтруют.

## File Structure

- `src/DartsLeaderboard.Domain/Matches/DartRing.cs` — шесть колец.
- `src/DartsLeaderboard.Domain/Matches/DartZone.cs` — сектор и кольцо.
- `src/DartsLeaderboard.Domain/Matches/ThrowDart.cs` — один дротик визита.
- `src/DartsLeaderboard.Domain/Matches/VisitDart.cs` — необязательная зона у дротика визита.
- `src/DartsLeaderboard.Domain/Matches/Throw.cs` — коллекция дротиков.
- `src/DartsLeaderboard.Domain/Matches/Match.cs` — проверка зон до подсчёта очков.
- `src/DartsLeaderboard.Application/Contracts/DartRingDto.cs` — кольцо для UI.
- `src/DartsLeaderboard.Application/Contracts/DartZoneDto.cs` — зона для UI.
- `src/DartsLeaderboard.Application/Contracts/MatchStateDto.cs` — третье необязательное поле `ThrowDartDto`.
- `src/DartsLeaderboard.Application/Contracts/ThrowHeatmapDto.cs` — ответ карты.
- `src/DartsLeaderboard.Application/Abstractions/IThrowHeatmapQueries.cs` — запрос карты.
- `src/DartsLeaderboard.Application/Reports/GetThrowHeatmapService.cs` — use case.
- `src/DartsLeaderboard.Infrastructure/Persistence/Configurations/ThrowDartConfiguration.cs` — таблица `throw_darts`.
- `src/DartsLeaderboard.Infrastructure/Persistence/Queries/ThrowHeatmapQueries.cs` — группировка.
- `src/DartsLeaderboard.Web/Components/Match/DartZoneIds.cs` — разбор `data-dart` в зону контракта.
- `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmapColor.cs` — шкала.
- `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmapLabel.cs` — подписи зон.
- `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmap.razor` — блок на лидерборде. Данные приходят параметром, смена игрока — колбэком страницы.

---

### Task 1: Зоны в домене

**Files:**
- Create: `src/DartsLeaderboard.Domain/Matches/DartRing.cs`
- Create: `src/DartsLeaderboard.Domain/Matches/DartZone.cs`
- Create: `src/DartsLeaderboard.Domain/Matches/ThrowDart.cs`
- Modify: `src/DartsLeaderboard.Domain/Matches/VisitDart.cs`
- Modify: `src/DartsLeaderboard.Domain/Matches/Throw.cs`
- Modify: `src/DartsLeaderboard.Domain/Matches/Match.cs`
- Modify: `src/DartsLeaderboard.Domain/Common/DomainErrorCode.cs`
- Test: `tests/DartsLeaderboard.Domain.Tests/MatchThrowTests.cs`

**Interfaces:**
- Consumes: существующий `Match.RecordThrow(IReadOnlyList<VisitDart>, DateTimeOffset)` и `Throw.MaxPoints`.
- Produces:
  - `enum DartRing { Single = 1, Double = 2, Triple = 3, Miss = 4, OuterBull = 5, InnerBull = 6 }`
  - `readonly record struct DartZone(int? Sector, DartRing Ring)`
  - `readonly record struct VisitDart(int Points, bool IsDouble, DartZone? Zone = null)`
  - `ThrowDart` с публичными `Ordinal`, `Sector`, `Ring`
  - `Throw.Darts` типа `IReadOnlyCollection<ThrowDart>`
  - `DomainErrorCode.InvalidDartZone`

- [ ] **Step 1: Write the failing tests**

Добавь в конец `MatchThrowTests` перед закрывающей скобкой класса:

```csharp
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Domain.Tests --filter MatchThrowTests`
Expected: FAIL, проект не собирается, в ошибке нет `DartZone` или `InvalidDartZone`.

- [ ] **Step 3: Write minimal implementation**

`src/DartsLeaderboard.Domain/Matches/DartRing.cs`:

```csharp
namespace DartsLeaderboard.Domain.Matches;

public enum DartRing
{
    Single = 1,
    Double = 2,
    Triple = 3,
    Miss = 4,
    OuterBull = 5,
    InnerBull = 6
}
```

`src/DartsLeaderboard.Domain/Matches/DartZone.cs`:

```csharp
namespace DartsLeaderboard.Domain.Matches;

public readonly record struct DartZone(int? Sector, DartRing Ring);
```

`src/DartsLeaderboard.Domain/Matches/ThrowDart.cs`:

```csharp
namespace DartsLeaderboard.Domain.Matches;

public sealed class ThrowDart
{
    private ThrowDart() { }

    internal ThrowDart(int ordinal, DartZone zone)
    {
        Ordinal = ordinal;
        Sector = zone.Sector;
        Ring = zone.Ring;
    }

    public int Id { get; private set; }
    public int ThrowId { get; private set; }
    public int Ordinal { get; private set; }
    public int? Sector { get; private set; }
    public DartRing Ring { get; private set; }
}
```

Замени `VisitDart.cs` целиком:

```csharp
namespace DartsLeaderboard.Domain.Matches;

public readonly record struct VisitDart(int Points, bool IsDouble, DartZone? Zone = null);
```

Замени `Throw.cs` целиком:

```csharp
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
```

В `DomainErrorCode` после `RoundAlreadyRecorded` добавь:

```csharp
InvalidDartZone,
```

В `Match.RecordThrow(IReadOnlyList<VisitDart>, DateTimeOffset)` после проверки `MatchNotInProgress` и до подсчёта `points` вставь вызов, а в конструктор `Throw` передай `darts` пятым аргументом:

```csharp
if (RejectZones(darts) is { } zoneError)
{
    return zoneError;
}
```

```csharp
var recorded = new Throw(
    participant.Id,
    CurrentRoundNumber,
    rules.NormalizeVisit(this, participant, darts),
    now,
    darts);
```

В тот же класс `Match` добавь:

```csharp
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
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/DartsLeaderboard.Domain.Tests --filter MatchThrowTests`
Expected: PASS

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Domain/Matches/DartRing.cs src/DartsLeaderboard.Domain/Matches/DartZone.cs src/DartsLeaderboard.Domain/Matches/ThrowDart.cs src/DartsLeaderboard.Domain/Matches/VisitDart.cs src/DartsLeaderboard.Domain/Matches/Throw.cs src/DartsLeaderboard.Domain/Matches/Match.cs src/DartsLeaderboard.Domain/Common/DomainErrorCode.cs tests/DartsLeaderboard.Domain.Tests/MatchThrowTests.cs
git commit -m "feat: store a zone on each dart of a visit"
```

---

### Task 2: Контракт и запись через сервис

**Files:**
- Create: `src/DartsLeaderboard.Application/Contracts/DartRingDto.cs`
- Create: `src/DartsLeaderboard.Application/Contracts/DartZoneDto.cs`
- Modify: `src/DartsLeaderboard.Application/Contracts/MatchStateDto.cs`
- Modify: `src/DartsLeaderboard.Application/Matches/RecordThrowService.cs`
- Modify: `src/DartsLeaderboard.Application/Common/ErrorText.cs`
- Test: `tests/DartsLeaderboard.Application.Tests/MatchServicesTests.cs`

**Interfaces:**
- Consumes: `VisitDart`, `DartZone`, `DartRing`, `InvalidDartZone` из Task 1.
- Produces:
  - `enum DartRingDto { Single = 1, Double = 2, Triple = 3, Miss = 4, OuterBull = 5, InnerBull = 6 }`
  - `readonly record struct DartZoneDto(int? Sector, DartRingDto Ring)`
  - `sealed record ThrowDartDto(int Points, bool IsDouble, DartZoneDto? Zone = null)`
  - `RecordThrowService` копирует зону в `VisitDart`.

- [ ] **Step 1: Write the failing test**

В `MatchServicesTests` добавь:

```csharp
[Fact]
public async Task RecordThrow_ZonedBustKeepsDartsAndScoresZero()
{
    var match = TestMatchBuilder.Create(MatchSettings.X01(50), "Максим", "Аня");
    _matches.Seed(match);
    var service = new RecordThrowService(_matches, _clock, _notifier);

    var result = await service.ExecuteAsync(
        match.Id,
        [new ThrowDartDto(60, false, new DartZoneDto(20, DartRingDto.Triple))]);

    Assert.True(result.IsSuccess);
    Assert.Equal(0, result.Value!.Rows[0].Cells[0].Points);
    var dart = Assert.Single(match.Throws.Single().Darts);
    Assert.Equal(DartRing.Triple, dart.Ring);
    Assert.Equal(20, dart.Sector);
}

[Fact]
public void InvalidDartZone_HasRussianText()
{
    Assert.Equal(
        "Зона дротика не сходится с очками",
        ErrorText.For(DomainErrorCode.InvalidDartZone));
}
```

В начало файла добавь:

```csharp
using DartsLeaderboard.Application.Common;
using DartsLeaderboard.Domain.Common;
```

`using DartsLeaderboard.Domain.Matches;` в файле уже есть, оттуда же берётся `DartRing`.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Application.Tests --filter "FullyQualifiedName~RecordThrow_ZonedBustKeepsDartsAndScoresZero|FullyQualifiedName~InvalidDartZone_HasRussianText"`
Expected: FAIL, нет `DartZoneDto` либо текст ошибки — «Неизвестная ошибка».

- [ ] **Step 3: Write minimal implementation**

`DartRingDto.cs`:

```csharp
namespace DartsLeaderboard.Application.Contracts;

public enum DartRingDto
{
    Single = 1,
    Double = 2,
    Triple = 3,
    Miss = 4,
    OuterBull = 5,
    InnerBull = 6
}
```

`DartZoneDto.cs`:

```csharp
namespace DartsLeaderboard.Application.Contracts;

public readonly record struct DartZoneDto(int? Sector, DartRingDto Ring);
```

В `MatchStateDto.cs` замени запись:

```csharp
public sealed record ThrowDartDto(int Points, bool IsDouble, DartZoneDto? Zone = null);
```

В `ErrorText.For` перед веткой `_` добавь:

```csharp
DomainErrorCode.InvalidDartZone => "Зона дротика не сходится с очками",
```

В `RecordThrowService` замени построение `visit`:

```csharp
var visit = darts.Select(dart => new VisitDart(dart.Points, dart.IsDouble, ToZone(dart.Zone))).ToList();
```

И добавь в класс:

```csharp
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
```

`MatchStateDto` не дополняй полями дротиков.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/DartsLeaderboard.Application.Tests --filter MatchServicesTests`
Expected: PASS

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Application/Contracts/DartRingDto.cs src/DartsLeaderboard.Application/Contracts/DartZoneDto.cs src/DartsLeaderboard.Application/Contracts/MatchStateDto.cs src/DartsLeaderboard.Application/Matches/RecordThrowService.cs src/DartsLeaderboard.Application/Common/ErrorText.cs tests/DartsLeaderboard.Application.Tests/MatchServicesTests.cs
git commit -m "feat: pass dart zones through record-throw"
```

---

### Task 3: Таблица throw_darts

**Files:**
- Create: `src/DartsLeaderboard.Infrastructure/Persistence/Configurations/ThrowDartConfiguration.cs`
- Modify: `src/DartsLeaderboard.Infrastructure/Persistence/Configurations/ThrowConfiguration.cs`
- Modify: `src/DartsLeaderboard.Infrastructure/Persistence/Repositories/MatchRepository.cs`
- Create: миграция `src/DartsLeaderboard.Infrastructure/Persistence/Migrations/*_AddThrowDarts.cs`
- Test: `tests/DartsLeaderboard.Infrastructure.Tests/PersistenceTests.cs`

**Interfaces:**
- Consumes: `Throw.Darts`, `ThrowDart` из Task 1.
- Produces: таблица `throw_darts` (`throw_id`, `ordinal`, `sector`, `ring`), каскадное удаление, уникальный индекс `(throw_id, ordinal)`. `GetAsync` загружает дротики.

- [ ] **Step 1: Write the failing test**

В `PersistenceTests` добавь этот тест целиком. `using Microsoft.EntityFrameworkCore;` в файле уже есть.

```csharp
[Fact]
public async Task MatchRepository_RoundTripsDartZonesAndDeletesThemWithTheVisit()
{
    int matchId;
    int[] dartIds;

    await using (var context = fixture.CreateContext())
    {
        var players = new PlayerRepository(context);
        var first = Player.Create("Игрок-" + Guid.NewGuid().ToString("N")[..6], Now).Value!;
        var second = Player.Create("Игрок-" + Guid.NewGuid().ToString("N")[..6], Now).Value!;
        await players.AddAsync(first, default);
        await players.AddAsync(second, default);
        await players.SaveChangesAsync(default);

        var matches = new MatchRepository(context);
        var match = Match.Start(MatchSettings.X01(301), new[] { first.Id, second.Id }, Now).Value!;
        await matches.AddAsync(match, default);
        await matches.SaveChangesAsync(default);
        match.RecordThrow(
            [
                new VisitDart(20, false, new DartZone(20, DartRing.Single)),
                new VisitDart(60, false, new DartZone(20, DartRing.Triple))
            ],
            Now);
        await matches.SaveChangesAsync(default);
        matchId = match.Id;
        dartIds = match.Throws[0].Darts.Select(dart => dart.Id).ToArray();
    }

    await using (var verify = fixture.CreateContext())
    {
        var restored = (await new MatchRepository(verify).GetAsync(matchId, default))!;
        var darts = restored.Throws[0].Darts.OrderBy(dart => dart.Ordinal).ToList();
        Assert.Equal((1, 20, DartRing.Single), (darts[0].Ordinal, darts[0].Sector, darts[0].Ring));
        Assert.Equal((2, 20, DartRing.Triple), (darts[1].Ordinal, darts[1].Sector, darts[1].Ring));

        restored.UndoLastThrow();
        await new MatchRepository(verify).SaveChangesAsync(default);
    }

    await using var afterUndo = fixture.CreateContext();
    var undone = (await new MatchRepository(afterUndo).GetAsync(matchId, default))!;
    Assert.Empty(undone.Throws);
    Assert.Empty(await afterUndo.Set<ThrowDart>().Where(dart => dartIds.Contains(dart.Id)).ToListAsync());
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Infrastructure.Tests --filter MatchRepository_RoundTripsDartZonesAndDeletesThemWithTheVisit`
Expected: FAIL. Docker должен быть запущен. Ошибка про отсутствие таблицы `throw_darts` или про то, что дротики не восстановились.

- [ ] **Step 3: Write minimal implementation**

`ThrowDartConfiguration.cs`:

```csharp
using DartsLeaderboard.Domain.Matches;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DartsLeaderboard.Infrastructure.Persistence.Configurations;

public sealed class ThrowDartConfiguration : IEntityTypeConfiguration<ThrowDart>
{
    public void Configure(EntityTypeBuilder<ThrowDart> builder)
    {
        builder.ToTable("throw_darts");
        builder.HasKey(dart => dart.Id);
        builder.Property(dart => dart.Id).HasColumnName("id");
        builder.Property(dart => dart.ThrowId).HasColumnName("throw_id");
        builder.Property(dart => dart.Ordinal).HasColumnName("ordinal");
        builder.Property(dart => dart.Sector).HasColumnName("sector");
        builder.Property(dart => dart.Ring).HasColumnName("ring").HasConversion<int>();

        builder.HasIndex(dart => new { dart.ThrowId, dart.Ordinal })
            .IsUnique()
            .HasDatabaseName("ix_throw_darts_throw_ordinal");
    }
}
```

В `ThrowConfiguration.Configure` после индекса визита добавь:

```csharp
builder.HasMany(t => t.Darts)
    .WithOne()
    .HasForeignKey(dart => dart.ThrowId)
    .OnDelete(DeleteBehavior.Cascade);

builder.Navigation(t => t.Darts)
    .HasField("_darts")
    .UsePropertyAccessMode(PropertyAccessMode.Field);
```

В `MatchRepository.GetAsync` замени include визитов:

```csharp
.Include(m => m.AllThrows)
.ThenInclude(t => t.Darts)
```

Сгенерируй миграцию из корня репозитория:

```powershell
dotnet ef migrations add AddThrowDarts --project src/DartsLeaderboard.Infrastructure --output-dir Persistence/Migrations
```

В `Up` должны появиться таблица `throw_darts` и уникальный индекс `ix_throw_darts_throw_ordinal`. Внешний ключ на `throws` с `ON DELETE CASCADE`. Если `dotnet ef` не находит startup-проект, команда всё равно проходит: в Infrastructure есть `DesignTimeDbContextFactory`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/DartsLeaderboard.Infrastructure.Tests --filter MatchRepository_RoundTripsDartZonesAndDeletesThemWithTheVisit`
Expected: PASS

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Infrastructure/Persistence/Configurations/ThrowDartConfiguration.cs src/DartsLeaderboard.Infrastructure/Persistence/Configurations/ThrowConfiguration.cs src/DartsLeaderboard.Infrastructure/Persistence/Repositories/MatchRepository.cs src/DartsLeaderboard.Infrastructure/Persistence/Migrations tests/DartsLeaderboard.Infrastructure.Tests/PersistenceTests.cs
git commit -m "feat: persist throw darts with cascade delete"
```

---

### Task 4: Запрос тепловой карты

**Files:**
- Create: `src/DartsLeaderboard.Application/Contracts/ThrowHeatmapDto.cs`
- Create: `src/DartsLeaderboard.Application/Abstractions/IThrowHeatmapQueries.cs`
- Create: `src/DartsLeaderboard.Application/Reports/GetThrowHeatmapService.cs`
- Create: `src/DartsLeaderboard.Infrastructure/Persistence/Queries/ThrowHeatmapQueries.cs`
- Modify: `src/DartsLeaderboard.Application/DependencyInjection.cs`
- Modify: `src/DartsLeaderboard.Infrastructure/DependencyInjection.cs`
- Modify: `tests/DartsLeaderboard.Application.Tests/Fakes/StubQueries.cs`
- Modify: `tests/DartsLeaderboard.Application.Tests/DependencyInjectionTests.cs`
- Test: `tests/DartsLeaderboard.Infrastructure.Tests/QueriesTests.cs`

**Interfaces:**
- Consumes: `ThrowDart`, `DartRing`, `DartRingDto`.
- Produces:
  - `sealed record ThrowHeatmapZoneDto(int? Sector, DartRingDto Ring, int Count)`
  - `sealed record ThrowHeatmapDto(int TotalDarts, IReadOnlyList<ThrowHeatmapZoneDto> Zones)`
  - `IThrowHeatmapQueries.GetAsync(int? playerId, CancellationToken cancellationToken)`
  - `GetThrowHeatmapService.ExecuteAsync(int? playerId, CancellationToken cancellationToken = default)`

- [ ] **Step 1: Write the failing test**

В `QueriesTests` добавь:

```csharp
[Fact]
public async Task ThrowHeatmap_GroupsZonesAndIgnoresStatusModeAndZonelessVisits()
{
    await using var context = fixture.CreateContext();
    var players = new PlayerRepository(context);
    var anna = Player.Create(UniqueName(), Now).Value!;
    var boris = Player.Create(UniqueName(), Now).Value!;
    await players.AddAsync(anna, default);
    await players.AddAsync(boris, default);
    await players.SaveChangesAsync(default);

    var matches = new MatchRepository(context);
    var inProgress = Match.Start(MatchSettings.X01(301), new[] { anna.Id, boris.Id }, Now).Value!;
    var finished = Match.Start(MatchSettings.X01(40), new[] { anna.Id, boris.Id }, Now).Value!;
    var abandoned = Match.Start(MatchSettings.HighestTotal(5), new[] { anna.Id, boris.Id }, Now).Value!;
    await matches.AddAsync(inProgress, default);
    await matches.AddAsync(finished, default);
    await matches.AddAsync(abandoned, default);
    await matches.SaveChangesAsync(default);

    inProgress.RecordThrow(
        [
            new VisitDart(60, false, new DartZone(20, DartRing.Triple)),
            new VisitDart(60, false, new DartZone(20, DartRing.Triple)),
            new VisitDart(20, false, new DartZone(20, DartRing.Single))
        ],
        Now);
    inProgress.RecordThrow(
        [new VisitDart(0, false, new DartZone(5, DartRing.Miss))],
        Now);
    finished.RecordThrow(
        [new VisitDart(40, true, new DartZone(20, DartRing.Double))],
        Now);
    abandoned.RecordThrow(26, Now);
    abandoned.RecordThrow(
        [new VisitDart(1, false, new DartZone(1, DartRing.Single))],
        Now);
    abandoned.Abandon(Now);
    await matches.SaveChangesAsync(default);

    var queries = new ThrowHeatmapQueries(context);
    var all = await queries.GetAsync(null, default);
    var annaMap = await queries.GetAsync(anna.Id, default);
    var nobody = await queries.GetAsync(-1, default);

    Assert.Equal(6, all.TotalDarts);
    Assert.Equal(2, Count(all, 20, DartRingDto.Triple));
    Assert.Equal(1, Count(all, 20, DartRingDto.Single));
    Assert.Equal(1, Count(all, 5, DartRingDto.Miss));
    Assert.Equal(1, Count(all, 20, DartRingDto.Double));
    Assert.Equal(1, Count(all, 1, DartRingDto.Single));
    Assert.Equal(4, annaMap.TotalDarts);
    Assert.Equal(0, Count(annaMap, 5, DartRingDto.Miss));
    Assert.Equal(0, nobody.TotalDarts);
    Assert.Empty(nobody.Zones);
}

private static int Count(ThrowHeatmapDto map, int? sector, DartRingDto ring) =>
    map.Zones.SingleOrDefault(zone => zone.Sector == sector && zone.Ring == ring)?.Count ?? 0;
```

Ожидаемые 6 дротиков: два трипла 20, сингл 20, мимо 5, дабл 20, сингл 1. Визит `26` без зоны не считается. У Анны четыре дротика: два трипла, сингл 20 и дабл 20.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Infrastructure.Tests --filter ThrowHeatmap_GroupsZonesAndIgnoresStatusModeAndZonelessVisits`
Expected: FAIL, тип `ThrowHeatmapQueries` не найден.

- [ ] **Step 3: Write minimal implementation**

`ThrowHeatmapDto.cs`:

```csharp
namespace DartsLeaderboard.Application.Contracts;

public sealed record ThrowHeatmapZoneDto(int? Sector, DartRingDto Ring, int Count);

public sealed record ThrowHeatmapDto(int TotalDarts, IReadOnlyList<ThrowHeatmapZoneDto> Zones);
```

`IThrowHeatmapQueries.cs`:

```csharp
using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Application.Abstractions;

public interface IThrowHeatmapQueries
{
    Task<ThrowHeatmapDto> GetAsync(int? playerId, CancellationToken cancellationToken);
}
```

`GetThrowHeatmapService.cs`:

```csharp
using DartsLeaderboard.Application.Abstractions;
using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Application.Reports;

public sealed class GetThrowHeatmapService(IThrowHeatmapQueries queries)
{
    public Task<ThrowHeatmapDto> ExecuteAsync(int? playerId, CancellationToken cancellationToken = default) =>
        queries.GetAsync(playerId, cancellationToken);
}
```

`ThrowHeatmapQueries.cs`:

```csharp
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
```

В `Application/DependencyInjection.cs` после `GetWeeklyHighlightsService`:

```csharp
services.AddScoped<GetThrowHeatmapService>();
```

В `Infrastructure/DependencyInjection.cs` после `IWeeklyHighlightQueries`:

```csharp
services.AddScoped<IThrowHeatmapQueries, ThrowHeatmapQueries>();
```

В `StubQueries.cs`:

```csharp
internal sealed class StubThrowHeatmapQueries : IThrowHeatmapQueries
{
    public Task<ThrowHeatmapDto> GetAsync(int? playerId, CancellationToken cancellationToken) =>
        Task.FromResult(new ThrowHeatmapDto(0, Array.Empty<ThrowHeatmapZoneDto>()));
}
```

В `DependencyInjectionTests` зарегистрируй `services.AddSingleton<IThrowHeatmapQueries, StubThrowHeatmapQueries>();` рядом с остальными заглушками и добавь:

```csharp
Assert.NotNull(scope.ServiceProvider.GetRequiredService<GetThrowHeatmapService>());
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests/DartsLeaderboard.Infrastructure.Tests --filter ThrowHeatmap_GroupsZonesAndIgnoresStatusModeAndZonelessVisits`
Expected: PASS

Run: `dotnet test tests/DartsLeaderboard.Application.Tests --filter DependencyInjectionTests`
Expected: PASS

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Application/Contracts/ThrowHeatmapDto.cs src/DartsLeaderboard.Application/Abstractions/IThrowHeatmapQueries.cs src/DartsLeaderboard.Application/Reports/GetThrowHeatmapService.cs src/DartsLeaderboard.Infrastructure/Persistence/Queries/ThrowHeatmapQueries.cs src/DartsLeaderboard.Application/DependencyInjection.cs src/DartsLeaderboard.Infrastructure/DependencyInjection.cs tests/DartsLeaderboard.Application.Tests/Fakes/StubQueries.cs tests/DartsLeaderboard.Application.Tests/DependencyInjectionTests.cs tests/DartsLeaderboard.Infrastructure.Tests/QueriesTests.cs
git commit -m "feat: query dart zone counts for the heatmap"
```

---

### Task 5: Ввод отправляет зону, перебор не стирает дротики

**Files:**
- Create: `src/DartsLeaderboard.Web/Components/Match/DartZoneIds.cs`
- Modify: `src/DartsLeaderboard.Web/Components/Match/DartboardScoring.cs`
- Modify: `src/DartsLeaderboard.Web/Components/Match/DartboardInput.razor`
- Modify: `src/DartsLeaderboard.Web/wwwroot/js/dartboard-input.js`
- Test: `tests/DartsLeaderboard.Web.Tests/DartZoneIdsTests.cs`
- Test: `tests/DartsLeaderboard.Web.Tests/DartboardInputTests.cs`

**Interfaces:**
- Consumes: `ThrowDartDto`, `DartZoneDto`, `DartRingDto`.
- Produces: `DartZoneIds.ToDto(int points, bool isDouble, string? zoneId)`. `DartHitPayload.ZoneId`. Оба пути ввода передают зону. Перебор передаёт уже брошенные дротики.

- [ ] **Step 1: Write the failing tests**

`DartZoneIdsTests.cs`:

```csharp
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Web.Components.Match;

namespace DartsLeaderboard.Web.Tests;

public class DartZoneIdsTests
{
    [Theory]
    [InlineData("x1i-20", DartRingDto.Single, 20)]
    [InlineData("x1o-20", DartRingDto.Single, 20)]
    [InlineData("x2-16", DartRingDto.Double, 16)]
    [InlineData("x3-20", DartRingDto.Triple, 20)]
    [InlineData("miss-5", DartRingDto.Miss, 5)]
    public void NumberedZone_ParsesRingAndSector(string zoneId, DartRingDto ring, int sector)
    {
        var dto = DartZoneIds.ToDto(points: 0, isDouble: false, zoneId);

        Assert.Equal(ring, dto.Zone!.Value.Ring);
        Assert.Equal(sector, dto.Zone.Value.Sector);
    }

    [Fact]
    public void Bulls_HaveNoSector()
    {
        var outer = DartZoneIds.ToDto(25, false, "25");
        var inner = DartZoneIds.ToDto(50, true, "50");

        Assert.Equal(DartRingDto.OuterBull, outer.Zone!.Value.Ring);
        Assert.Null(outer.Zone.Value.Sector);
        Assert.Equal(DartRingDto.InnerBull, inner.Zone!.Value.Ring);
        Assert.Null(inner.Zone.Value.Sector);
    }
}
```

В `DartboardInputTests` замени три теста перебора. Они сейчас ждут сумму 0, потому что уходит пустой список.

```csharp
[Fact]
public void RemainingExceededOnFirstDart_SubmitsTheDart()
{
    IReadOnlyList<ThrowDartDto>? submitted = null;
    var component = Render<DartboardInput>(parameters => parameters
        .Add(p => p.Remaining, 50)
        .Add(p => p.OnSubmit, darts => submitted = darts));

    component.Find("[data-dart=x3-20]").Click();

    var dart = Assert.Single(submitted!);
    Assert.Equal(60, dart.Points);
    Assert.False(dart.IsDouble);
    Assert.Equal(DartRingDto.Triple, dart.Zone!.Value.Ring);
    Assert.Equal(20, dart.Zone.Value.Sector);
}

[Fact]
public void VisitWouldLeaveOne_SubmitsTheDart()
{
    IReadOnlyList<ThrowDartDto>? submitted = null;
    var component = Render<DartboardInput>(parameters => parameters
        .Add(p => p.Remaining, 21)
        .Add(p => p.OnSubmit, darts => submitted = darts));

    component.Find("[data-dart=x1i-20]").Click();

    var dart = Assert.Single(submitted!);
    Assert.Equal(20, dart.Points);
    Assert.Equal(DartRingDto.Single, dart.Zone!.Value.Ring);
    Assert.Equal(20, dart.Zone.Value.Sector);
}

[Fact]
public void SingleOnRemaining_SubmitsTheDart()
{
    IReadOnlyList<ThrowDartDto>? submitted = null;
    var component = Render<DartboardInput>(parameters => parameters
        .Add(p => p.Remaining, 20)
        .Add(p => p.OnSubmit, darts => submitted = darts));

    component.Find("[data-dart=x1i-20]").Click();

    var dart = Assert.Single(submitted!);
    Assert.Equal(20, dart.Points);
    Assert.Equal(DartRingDto.Single, dart.Zone!.Value.Ring);
}
```

В `NumberRing_CountsAsMiss` после проверки трёх дротиков добавь:

```csharp
Assert.All(submitted, dart =>
{
    Assert.Equal(DartRingDto.Miss, dart.Zone!.Value.Ring);
    Assert.Equal(20, dart.Zone.Value.Sector);
});
```

В `ThreeTripleTwenties_SubmitVisitSum` после суммы добавь:

```csharp
Assert.All(submitted!, dart =>
{
    Assert.Equal(DartRingDto.Triple, dart.Zone!.Value.Ring);
    Assert.Equal(20, dart.Zone.Value.Sector);
});
```

В `DoubleOnFirstDart_CheckoutsImmediately` после `IsDouble` добавь:

```csharp
Assert.Equal(DartRingDto.Double, submitted!.Single().Zone!.Value.Ring);
Assert.Equal(20, submitted.Single().Zone!.Value.Sector);
```

Добавь тест входа из скрипта:

```csharp
[Fact]
public async Task SubmitVisit_ParsesZoneId()
{
    IReadOnlyList<ThrowDartDto>? submitted = null;
    var component = Render<DartboardInput>(parameters => parameters
        .Add(p => p.OnSubmit, darts => submitted = darts));

    await component.InvokeAsync(() => component.Instance.SubmitVisit(
    [
        new DartHitPayload { Points = 60, IsDouble = false, ZoneId = "x3-20" }
    ]));

    var dart = Assert.Single(submitted!);
    Assert.Equal(60, dart.Points);
    Assert.Equal(DartRingDto.Triple, dart.Zone!.Value.Ring);
    Assert.Equal(20, dart.Zone.Value.Sector);
}
```

Добавь тест кнопки «Одинарное»: ввод по секторам пишет тот же сингл, что и внешнее кольцо.

```csharp
[Fact]
public void SectorSingle_SubmitsOuterAndInnerAsOneZone()
{
    IReadOnlyList<ThrowDartDto>? submitted = null;
    var component = Render<DartboardInput>(parameters => parameters
        .Add(p => p.OnSubmit, darts => submitted = darts));

    component.Find("[data-sector=20]").Click();
    component.Find("[data-testid=ring-single]").Click();
    component.Find("[data-sector=20]").Click();
    component.Find("[data-testid=ring-single]").Click();
    component.Find("[data-sector=20]").Click();
    component.Find("[data-testid=ring-single]").Click();

    Assert.Equal(3, submitted!.Count);
    Assert.All(submitted, dart =>
    {
        Assert.Equal(20, dart.Points);
        Assert.Equal(DartRingDto.Single, dart.Zone!.Value.Ring);
        Assert.Equal(20, dart.Zone.Value.Sector);
    });
}
```

`using DartsLeaderboard.Application.Contracts;` в `DartboardInputTests` уже есть.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Web.Tests --filter "FullyQualifiedName~DartZoneIdsTests|FullyQualifiedName~RemainingExceededOnFirstDart_SubmitsTheDart|FullyQualifiedName~SubmitVisit_ParsesZoneId"`
Expected: FAIL. Нет `DartZoneIds`, у перебора пустой список, у payload нет `ZoneId`.

- [ ] **Step 3: Write minimal implementation**

`DartZoneIds.cs`:

```csharp
using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Web.Components.Match;

public static class DartZoneIds
{
    public static ThrowDartDto ToDto(int points, bool isDouble, string? zoneId)
    {
        if (string.IsNullOrWhiteSpace(zoneId))
        {
            throw new ArgumentException("У дротика нет зоны.", nameof(zoneId));
        }

        if (zoneId == "25")
        {
            return new ThrowDartDto(points, isDouble, new DartZoneDto(null, DartRingDto.OuterBull));
        }

        if (zoneId == "50")
        {
            return new ThrowDartDto(points, isDouble, new DartZoneDto(null, DartRingDto.InnerBull));
        }

        var separator = zoneId.LastIndexOf('-');
        if (separator <= 0 || separator == zoneId.Length - 1)
        {
            throw new ArgumentException($"Неизвестная зона {zoneId}.", nameof(zoneId));
        }

        var ring = zoneId[..separator] switch
        {
            "x1i" or "x1o" => DartRingDto.Single,
            "x2" => DartRingDto.Double,
            "x3" => DartRingDto.Triple,
            "miss" => DartRingDto.Miss,
            _ => throw new ArgumentException($"Неизвестная зона {zoneId}.", nameof(zoneId))
        };
        var sector = int.Parse(zoneId[(separator + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        return new ThrowDartDto(points, isDouble, new DartZoneDto(sector, ring));
    }
}
```

В `DartHitPayload` добавь:

```csharp
public string? ZoneId { get; set; }
```

В `DartboardInput` замени `SubmitVisit`, `FinishBust` и `FinishVisit`:

```csharp
[JSInvokable]
public Task SubmitVisit(DartHitPayload[]? darts)
{
    _visit = new DartboardVisit();
    _hitIds.Clear();
    _lastHitId = null;
    _selectedSector = null;
    var payload = (darts ?? []).Select(dart => DartZoneIds.ToDto(dart.Points, dart.IsDouble, dart.ZoneId)).ToList();
    return OnSubmit.InvokeAsync(payload);
}

private Task FinishBust()
{
    var darts = CurrentDtos();
    _visit.Bust();
    return Finish(darts);
}

private Task FinishVisit()
{
    var darts = CurrentDtos();
    _visit.TakeSum();
    return Finish(darts);
}

private List<ThrowDartDto> CurrentDtos() =>
    _visit.Darts.Select((dart, index) => DartZoneIds.ToDto(dart.Points, dart.IsDouble, _hitIds[index])).ToList();
```

`Finish` по-прежнему очищает `_hitIds` и вызывает `OnSubmit`. `CurrentDtos` вызывается до очистки.

В `dartboard-input.js` в ветке `bust` замени тело на:

```javascript
if (result === "bust") {
    const thrown = visit.slice();
    visit = [];
    lastHitId = null;
    render();
    finish(thrown);
    return;
}
```

В `finish` в объект для `SubmitVisit` добавь идентификатор:

```javascript
return { points: dart.points, isDouble: dart.isDouble, zoneId: dart.id };
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/DartsLeaderboard.Web.Tests --filter "FullyQualifiedName~DartZoneIdsTests|FullyQualifiedName~DartboardInputTests"`
Expected: PASS

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Web/Components/Match/DartZoneIds.cs src/DartsLeaderboard.Web/Components/Match/DartboardScoring.cs src/DartsLeaderboard.Web/Components/Match/DartboardInput.razor src/DartsLeaderboard.Web/wwwroot/js/dartboard-input.js tests/DartsLeaderboard.Web.Tests/DartZoneIdsTests.cs tests/DartsLeaderboard.Web.Tests/DartboardInputTests.cs
git commit -m "feat: submit the zone of every dart, including a bust"
```

---

### Task 6: Шкала цветов

**Files:**
- Create: `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmapColor.cs`
- Create: `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmapLabel.cs`
- Test: `tests/DartsLeaderboard.Web.Tests/ThrowHeatmapColorTests.cs`
- Test: `tests/DartsLeaderboard.Web.Tests/ThrowHeatmapLabelTests.cs`

**Interfaces:**
- Consumes: `DartRingDto`.
- Produces:
  - `ThrowHeatmapColor.For(int count, int min, int max)` → `string?`
  - `ThrowHeatmapColor.LegendGradient` → `string`
  - `ThrowHeatmapLabel.For(DartRingDto ring, int? sector, int count)` → `string`

- [ ] **Step 1: Write the failing tests**

`ThrowHeatmapColorTests.cs`:

```csharp
using DartsLeaderboard.Web.Components.Pages;

namespace DartsLeaderboard.Web.Tests;

public class ThrowHeatmapColorTests
{
    [Fact]
    public void Zero_IsUncolored()
    {
        Assert.Null(ThrowHeatmapColor.For(0, min: 1, max: 5));
    }

    [Fact]
    public void Min_IsBlue()
    {
        Assert.Equal("rgb(0, 0, 255)", ThrowHeatmapColor.For(2, min: 2, max: 6));
    }

    [Fact]
    public void Midpoint_IsGreen()
    {
        Assert.Equal("rgb(0, 255, 0)", ThrowHeatmapColor.For(4, min: 2, max: 6));
    }

    [Fact]
    public void Max_IsRed()
    {
        Assert.Equal("rgb(255, 0, 0)", ThrowHeatmapColor.For(6, min: 2, max: 6));
    }

    [Fact]
    public void EqualRange_IsRed()
    {
        Assert.Equal("rgb(255, 0, 0)", ThrowHeatmapColor.For(3, min: 3, max: 3));
    }
}
```

`ThrowHeatmapLabelTests.cs`:

```csharp
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Web.Components.Pages;

namespace DartsLeaderboard.Web.Tests;

public class ThrowHeatmapLabelTests
{
    [Theory]
    [InlineData(DartRingDto.Triple, 20, 14, "Трипл 20 · 14")]
    [InlineData(DartRingDto.Miss, 5, 2, "Мимо 5 · 2")]
    [InlineData(DartRingDto.Single, 18, 1, "Сингл 18 · 1")]
    [InlineData(DartRingDto.Double, 16, 3, "Дабл 16 · 3")]
    public void NumberedZone_UsesRingName(DartRingDto ring, int sector, int count, string expected)
    {
        Assert.Equal(expected, ThrowHeatmapLabel.For(ring, sector, count));
    }

    [Fact]
    public void Bulls_UseTheirScores()
    {
        Assert.Equal("25 · 3", ThrowHeatmapLabel.For(DartRingDto.OuterBull, null, 3));
        Assert.Equal("50 · 1", ThrowHeatmapLabel.For(DartRingDto.InnerBull, null, 1));
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Web.Tests --filter "FullyQualifiedName~ThrowHeatmapColorTests|FullyQualifiedName~ThrowHeatmapLabelTests"`
Expected: FAIL, типы не найдены.

- [ ] **Step 3: Write minimal implementation**

`ThrowHeatmapColor.cs`:

```csharp
namespace DartsLeaderboard.Web.Components.Pages;

public static class ThrowHeatmapColor
{
    public const string LegendGradient =
        "linear-gradient(to top, rgb(0, 0, 255) 0%, rgb(0, 255, 255) 25%, rgb(0, 255, 0) 50%, rgb(255, 255, 0) 75%, rgb(255, 0, 0) 100%)";

    private static readonly (double T, int R, int G, int B)[] Stops =
    [
        (0, 0, 0, 255),
        (0.25, 0, 255, 255),
        (0.5, 0, 255, 0),
        (0.75, 255, 255, 0),
        (1, 255, 0, 0)
    ];

    public static string? For(int count, int min, int max)
    {
        if (count <= 0)
        {
            return null;
        }

        if (max == min)
        {
            return "rgb(255, 0, 0)";
        }

        var t = Math.Clamp((count - min) / (double)(max - min), 0, 1);
        for (var index = 1; index < Stops.Length; index++)
        {
            if (t > Stops[index].T && index < Stops.Length - 1)
            {
                continue;
            }

            var from = Stops[index - 1];
            var to = Stops[index];
            var span = to.T - from.T;
            var local = span == 0 ? 0 : (t - from.T) / span;
            var r = (int)Math.Round(from.R + (to.R - from.R) * local);
            var g = (int)Math.Round(from.G + (to.G - from.G) * local);
            var b = (int)Math.Round(from.B + (to.B - from.B) * local);
            return $"rgb({r}, {g}, {b})";
        }

        return "rgb(255, 0, 0)";
    }
}
```

`ThrowHeatmapLabel.cs`:

```csharp
using DartsLeaderboard.Application.Contracts;

namespace DartsLeaderboard.Web.Components.Pages;

public static class ThrowHeatmapLabel
{
    public static string For(DartRingDto ring, int? sector, int count) => ring switch
    {
        DartRingDto.OuterBull => $"25 · {count}",
        DartRingDto.InnerBull => $"50 · {count}",
        DartRingDto.Miss => $"Мимо {sector} · {count}",
        DartRingDto.Single => $"Сингл {sector} · {count}",
        DartRingDto.Double => $"Дабл {sector} · {count}",
        DartRingDto.Triple => $"Трипл {sector} · {count}",
        _ => throw new ArgumentOutOfRangeException(nameof(ring))
    };
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/DartsLeaderboard.Web.Tests --filter "FullyQualifiedName~ThrowHeatmapColorTests|FullyQualifiedName~ThrowHeatmapLabelTests"`
Expected: PASS

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmapColor.cs src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmapLabel.cs tests/DartsLeaderboard.Web.Tests/ThrowHeatmapColorTests.cs tests/DartsLeaderboard.Web.Tests/ThrowHeatmapLabelTests.cs
git commit -m "feat: color dart zones from blue to red"
```

---

### Task 7: Компонент на лидерборде

**Files:**
- Create: `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmap.razor`
- Create: `src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmap.razor.css`
- Modify: `src/DartsLeaderboard.Web/Components/Match/SvgText.cs`
- Modify: `src/DartsLeaderboard.Web/Components/Pages/Leaderboard.razor`
- Test: `tests/DartsLeaderboard.Web.Tests/ThrowHeatmapTests.cs`
- Modify: `tests/DartsLeaderboard.Web.Tests/LeaderboardTests.cs`

**Interfaces:**
- Consumes: `ThrowHeatmapDto`, `ThrowHeatmapZoneDto`, `GetThrowHeatmapService`, `ThrowHeatmapColor`, `ThrowHeatmapLabel`, `DartboardLayout`, `SvgText`.
- Produces: компонент `ThrowHeatmap` с параметрами `Players`, `Heatmap`, `PlayerChanged` и методом `SelectPlayer(int playerId)`. Значение `0` вызывает колбэк с `null`. Страница сама запрашивает карту и не рисует блок, пока `_loading` истинно, иначе первый рендер зафиксирует пустую карту.

- [ ] **Step 1: Write the failing tests**

`ThrowHeatmapTests.cs`:

```csharp
using Bunit;
using DartsLeaderboard.Application.Contracts;
using DartsLeaderboard.Web.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;

namespace DartsLeaderboard.Web.Tests;

public class ThrowHeatmapTests : BunitContext, IAsyncLifetime
{
    public ThrowHeatmapTests()
    {
        Services.AddMudServices();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync() => await DisposeAsync();

    [Fact]
    public void Empty_ShowsTextWithoutBoardOrLegend()
    {
        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, new ThrowHeatmapDto(0, [])));

        Assert.Equal("Попаданий с зонами пока нет", component.Find("[data-testid=heatmap-empty]").TextContent.Trim());
        Assert.Empty(component.FindAll("[data-testid=throw-heatmap-board]"));
        Assert.Empty(component.FindAll("[data-testid=heatmap-legend]"));
    }

    [Fact]
    public void Zones_PaintScaleAndLeaveZerosBare()
    {
        var initial = new ThrowHeatmapDto(6,
        [
            new ThrowHeatmapZoneDto(20, DartRingDto.Triple, 4),
            new ThrowHeatmapZoneDto(20, DartRingDto.Single, 2)
        ]);

        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, initial));

        var triple = component.Find("[data-zone=Triple-20]");
        var singles = component.FindAll("[data-zone=Single-20]");
        var bare = component.Find("[data-zone=Single-1]");

        Assert.Equal("rgb(255, 0, 0)", triple.GetAttribute("data-heat"));
        Assert.Equal(2, singles.Count);
        Assert.All(singles, slice => Assert.Equal("rgb(0, 0, 255)", slice.GetAttribute("data-heat")));
        Assert.Equal("", bare.GetAttribute("data-heat"));
        Assert.Equal("#f2f2f2", bare.GetAttribute("fill"));
        Assert.Equal("#2c2c2c", bare.GetAttribute("stroke"));
        Assert.Contains("Трипл 20 · 4", component.Markup);
        Assert.Contains(ThrowHeatmapColor.LegendGradient, component.Find("[data-testid=heatmap-legend]").GetAttribute("style"));
    }

    [Fact]
    public void SingleCount_UsesSolidRedLegend()
    {
        var initial = new ThrowHeatmapDto(3,
        [
            new ThrowHeatmapZoneDto(20, DartRingDto.Triple, 3)
        ]);

        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, initial));

        var legend = component.Find("[data-testid=heatmap-legend]").GetAttribute("style");
        Assert.Contains("rgb(255, 0, 0)", legend, StringComparison.Ordinal);
        Assert.DoesNotContain("linear-gradient", legend, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SelectPlayer_ReportsThePlayerToThePage()
    {
        int? chosen = -1;
        var component = Render<ThrowHeatmap>(parameters => parameters
            .Add(p => p.Heatmap, new ThrowHeatmapDto(0, []))
            .Add(p => p.PlayerChanged, (int? playerId) =>
            {
                chosen = playerId;
                return Task.CompletedTask;
            }));

        await component.InvokeAsync(() => component.Instance.SelectPlayer(7));
        Assert.Equal(7, chosen);

        await component.InvokeAsync(() => component.Instance.SelectPlayer(0));
        Assert.Null(chosen);
    }
}
```

В конструктор `LeaderboardTests` замени пустую регистрацию карты на записывающую. Поле объяви до конструктора и регистрируй его:

```csharp
private readonly RecordingHeatmapQueries _heatmap = new();
```

```csharp
Services.AddSingleton<IThrowHeatmapQueries>(_heatmap);
Services.AddSingleton<GetThrowHeatmapService>();
```

Класс рядом с остальными запросами:

```csharp
private sealed class RecordingHeatmapQueries : IThrowHeatmapQueries
{
    public List<int?> Requests { get; } = [];

    public Task<ThrowHeatmapDto> GetAsync(int? playerId, CancellationToken cancellationToken)
    {
        Requests.Add(playerId);
        return Task.FromResult(new ThrowHeatmapDto(0, Array.Empty<ThrowHeatmapZoneDto>()));
    }
}
```

И тест страницы. `ChangeHeatmapPlayer` будет публичным методом страницы.

```csharp
[Fact]
public async Task Heatmap_LoadsForEveryoneAndRefetchesOnlyTheMap()
{
    var page = Render<Leaderboard>();

    Assert.Contains("Попаданий с зонами пока нет", page.Markup, StringComparison.Ordinal);
    Assert.Equal(new int?[] { null }, _heatmap.Requests);

    await page.InvokeAsync(() => page.Instance.ChangeHeatmapPlayer(4));

    Assert.Equal(new int?[] { null, 4 }, _heatmap.Requests);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/DartsLeaderboard.Web.Tests --filter "FullyQualifiedName~ThrowHeatmapTests|FullyQualifiedName~LeaderboardTests"`
Expected: FAIL, компонент `ThrowHeatmap` не найден. У лидерборда ещё нет текста пустой карты.

- [ ] **Step 3: Write minimal implementation**

В `SvgText` добавь параметры и замени `BuildRenderTree` целиком, чтобы атрибуты шли до содержимого, а номера кадров не повторялись:

```csharp
[Parameter] public string? Stroke { get; set; }

[Parameter] public string? StrokeWidth { get; set; }

[Parameter] public string? PaintOrder { get; set; }

[Parameter] public string? FontSize { get; set; }

protected override void BuildRenderTree(RenderTreeBuilder builder)
{
    builder.OpenElement(0, "text");
    builder.AddAttribute(1, "class", Class);
    builder.AddAttribute(2, "x", X);
    builder.AddAttribute(3, "y", Y);
    builder.AddAttribute(4, "text-anchor", TextAnchor);
    builder.AddAttribute(5, "dominant-baseline", DominantBaseline);
    if (Fill is not null)
    {
        builder.AddAttribute(6, "fill", Fill);
    }

    if (Stroke is not null)
    {
        builder.AddAttribute(7, "stroke", Stroke);
    }

    if (StrokeWidth is not null)
    {
        builder.AddAttribute(8, "stroke-width", StrokeWidth);
    }

    if (PaintOrder is not null)
    {
        builder.AddAttribute(9, "paint-order", PaintOrder);
    }

    if (FontSize is not null)
    {
        builder.AddAttribute(10, "font-size", FontSize);
    }

    builder.AddContent(11, ChildContent);
    builder.CloseElement();
}
```

`ThrowHeatmap.razor.css`:

```css
.heatmap-frame {
    width: min(100%, 28rem);
}

.heatmap-board {
    width: 100%;
    height: auto;
    background: #f2f2f2;
}

.heatmap-legend {
    width: 1rem;
    height: 15rem;
    border: 1px solid #2c2c2c;
}
```

`ThrowHeatmap.razor`:

```razor
@using DartsLeaderboard.Web.Components.Match

<MudStack Spacing="2" Class="mb-6">
    <MudText Typo="Typo.h6">Тепловая карта</MudText>
    <MudSelect T="int" Label="Игрок" Value="_playerId" ValueChanged="SelectPlayer" Style="max-width: 20rem">
        <MudSelectItem T="int" Value="0">Все игроки</MudSelectItem>
        @foreach (var player in Players)
        {
            <MudSelectItem T="int" Value="@player.PlayerId">@player.PlayerName</MudSelectItem>
        }
    </MudSelect>

    @if (Heatmap.TotalDarts == 0)
    {
        <MudText Typo="Typo.body2" data-testid="heatmap-empty">Попаданий с зонами пока нет</MudText>
    }
    else
    {
        <MudStack Row="true" Spacing="2" AlignItems="AlignItems.Center">
            <div class="heatmap-frame">
                <svg class="heatmap-board" data-testid="throw-heatmap-board"
                     viewBox="0 0 @((int)DartboardLayout.ViewBox) @((int)DartboardLayout.ViewBox)"
                     role="img" aria-label="Тепловая карта бросков">
                    @foreach (var slice in Slices)
                    {
                        <path d="@slice.Path"
                              fill="@Fill(slice.Ring, slice.Sector)"
                              stroke="#2c2c2c"
                              data-zone="@ZoneKey(slice.Ring, slice.Sector)"
                              data-heat="@Heat(slice.Ring, slice.Sector)">
                            <title>@ThrowHeatmapLabel.For(slice.Ring, slice.Sector, CountOf(slice.Ring, slice.Sector))</title>
                        </path>
                    }
                    <circle cx="@F(DartboardLayout.Cx)" cy="@F(DartboardLayout.Cy)" r="@F(DartboardLayout.R25)"
                            fill="@Fill(DartRingDto.OuterBull, null)" stroke="#2c2c2c"
                            data-zone="OuterBull" data-heat="@Heat(DartRingDto.OuterBull, null)">
                        <title>@ThrowHeatmapLabel.For(DartRingDto.OuterBull, null, CountOf(DartRingDto.OuterBull, null))</title>
                    </circle>
                    <circle cx="@F(DartboardLayout.Cx)" cy="@F(DartboardLayout.Cy)" r="@F(DartboardLayout.R50)"
                            fill="@Fill(DartRingDto.InnerBull, null)" stroke="#2c2c2c"
                            data-zone="InnerBull" data-heat="@Heat(DartRingDto.InnerBull, null)">
                        <title>@ThrowHeatmapLabel.For(DartRingDto.InnerBull, null, CountOf(DartRingDto.InnerBull, null))</title>
                    </circle>
                    @foreach (var number in Numbers)
                    {
                        <SvgText X="@number.X" Y="@number.Y" Fill="#ffffff" Stroke="#2c2c2c"
                                 StrokeWidth="3" PaintOrder="stroke" FontSize="15">@number.Sector</SvgText>
                    }
                </svg>
            </div>
            <MudStack Spacing="1" AlignItems="AlignItems.Center">
                <MudText Typo="Typo.caption">@MaxCount</MudText>
                <div class="heatmap-legend" data-testid="heatmap-legend" style="@LegendStyle"></div>
                @if (MinCount != MaxCount)
                {
                    <MudText Typo="Typo.caption">@MinCount</MudText>
                }
            </MudStack>
        </MudStack>
    }
</MudStack>

@code {
    private static readonly (double Inner, double Outer, DartRingDto Ring)[] Bands =
    [
        (DartboardLayout.R25, DartboardLayout.RInnerSingle, DartRingDto.Single),
        (DartboardLayout.RInnerSingle, DartboardLayout.RTriple, DartRingDto.Triple),
        (DartboardLayout.RTriple, DartboardLayout.ROuterSingle, DartRingDto.Single),
        (DartboardLayout.ROuterSingle, DartboardLayout.RDouble, DartRingDto.Double),
        (DartboardLayout.RDouble, DartboardLayout.RMiss, DartRingDto.Miss)
    ];

    private int _playerId;

    [Parameter] public IReadOnlyList<LeaderboardRowDto> Players { get; set; } = [];

    [Parameter] public ThrowHeatmapDto Heatmap { get; set; } = new(0, []);

    [Parameter] public EventCallback<int?> PlayerChanged { get; set; }

    private int MinCount => Heatmap.Zones.Min(zone => zone.Count);

    private int MaxCount => Heatmap.Zones.Max(zone => zone.Count);

    private string LegendStyle => MinCount == MaxCount
        ? "background: rgb(255, 0, 0)"
        : $"background: {ThrowHeatmapColor.LegendGradient}";

    public Task SelectPlayer(int playerId)
    {
        _playerId = playerId;
        return PlayerChanged.InvokeAsync(playerId == 0 ? null : playerId);
    }

    private IEnumerable<HeatSlice> Slices
    {
        get
        {
            for (var index = 0; index < DartboardScoring.SectorOrder.Length; index++)
            {
                var sector = DartboardScoring.SectorOrder[index];
                var center = -90 + index * 18;
                foreach (var band in Bands)
                {
                    yield return new HeatSlice(
                        sector,
                        band.Ring,
                        DartboardLayout.RingSlice(band.Inner, band.Outer, center - 9, center + 9));
                }
            }
        }
    }

    private IEnumerable<HeatNumber> Numbers
    {
        get
        {
            for (var index = 0; index < DartboardScoring.SectorOrder.Length; index++)
            {
                var sector = DartboardScoring.SectorOrder[index];
                var (x, y) = DartboardLayout.Polar(DartboardLayout.RLabel, -90 + index * 18);
                yield return new HeatNumber(sector, F(x), F(y));
            }
        }
    }

    private int CountOf(DartRingDto ring, int? sector) =>
        Heatmap.Zones.FirstOrDefault(zone => zone.Ring == ring && zone.Sector == sector)?.Count ?? 0;

    private string Fill(DartRingDto ring, int? sector) =>
        ThrowHeatmapColor.For(CountOf(ring, sector), MinCount, MaxCount) ?? "#f2f2f2";

    private string Heat(DartRingDto ring, int? sector) =>
        ThrowHeatmapColor.For(CountOf(ring, sector), MinCount, MaxCount) ?? "";

    private static string ZoneKey(DartRingDto ring, int? sector) =>
        sector is int value ? $"{ring}-{value}" : ring.ToString();

    private static string F(double value) =>
        value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private readonly record struct HeatSlice(int Sector, DartRingDto Ring, string Path);

    private readonly record struct HeatNumber(int Sector, string X, string Y);
}
```

В `Leaderboard.razor` внедри сервис:

```razor
@inject GetThrowHeatmapService HeatmapService
```

Между закрытием `MudPaper` таблицы и блоком незавершённых матчей вставь блок только после загрузки. Иначе первый рендер отдаст карте пустой результат, и страница больше не обновит его.

```razor
@if (!_loading)
{
    <ThrowHeatmap Players="_rows" Heatmap="_heatmap" PlayerChanged="ChangeHeatmapPlayer" />
}
```

В `@code` добавь поле, загрузку в конце `OnInitializedAsync` (после остальных запросов, до `_loading = false`) и публичный метод. Исключение не перехватывай.

```csharp
private ThrowHeatmapDto _heatmap = new(0, []);
```

```csharp
_heatmap = await HeatmapService.ExecuteAsync(null);
_loading = false;
```

Существующую строку `_loading = false;` замени этим фрагментом, а не дублируй.

```csharp
public async Task ChangeHeatmapPlayer(int? playerId)
{
    _heatmap = await HeatmapService.ExecuteAsync(playerId);
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/DartsLeaderboard.Web.Tests --filter "FullyQualifiedName~ThrowHeatmapTests|FullyQualifiedName~LeaderboardTests"`
Expected: PASS

Run: `dotnet test`
Expected: PASS. Интеграционные тесты требуют Docker.

- [ ] **Step 5: Commit**

```powershell
git add src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmap.razor src/DartsLeaderboard.Web/Components/Pages/ThrowHeatmap.razor.css src/DartsLeaderboard.Web/Components/Match/SvgText.cs src/DartsLeaderboard.Web/Components/Pages/Leaderboard.razor tests/DartsLeaderboard.Web.Tests/ThrowHeatmapTests.cs tests/DartsLeaderboard.Web.Tests/LeaderboardTests.cs
git commit -m "feat: show a throw heatmap on the leaderboard"
```
