using System.Globalization;
using SportEvents.Core.Domain;
using SportEvents.Core.Errors;
using SportEvents.Core.Pricing;
using SportEvents.Core.Services;
using SportEvents.Tests.Doubles;
using Xunit;

namespace SportEvents.Tests;

/// <summary>
/// Модульні тести профільних розрахункових правил вікових категорій, фіксації результатів і протоколу змагань.
/// </summary>
public sealed class CompetitionProtocolAndAgeTests
{
    private static readonly DateOnly _fixedEventDate = new(2026, 5, 16);

    /// <summary>
    /// Перевіряє визначення вікових категорій на всіх межах таблиці рішень.
    /// </summary>
    /// <param name="birthDateIso">Дата народження у форматі ISO.</param>
    /// <param name="expectedCategory">Очікувана вікова категорія.</param>
    [Theory]
    [InlineData("2012-05-16", AgeCategory.Junior)]
    [InlineData("2008-05-17", AgeCategory.Junior)]
    [InlineData("2008-05-16", AgeCategory.Adult)]
    [InlineData("1986-05-17", AgeCategory.Adult)]
    [InlineData("1986-05-16", AgeCategory.Master)]
    [InlineData("1971-05-17", AgeCategory.Master)]
    [InlineData("1971-05-16", AgeCategory.Senior)]
    [InlineData("1950-01-01", AgeCategory.Senior)]
    [InlineData("2008-01-01", AgeCategory.Adult)]
    public void DetermineCategory_BoundaryAges_ReturnsExpectedCategory(string birthDateIso, AgeCategory expectedCategory)
    {
        // Arrange
        var birthDate = DateOnly.Parse(birthDateIso, CultureInfo.InvariantCulture);

        // Act
        AgeCategory actual = AgeCategoryCalculator.DetermineCategory(birthDate, _fixedEventDate);

        // Assert
        Assert.Equal(expectedCategory, actual);
    }

    /// <summary>
    /// Перевіряє відхилення учасників молодших за мінімально допустимий вік (14 років).
    /// </summary>
    /// <param name="birthDateIso">Дата народження учасника молодшого за 14 років.</param>
    [Theory]
    [InlineData("2012-05-17")]
    [InlineData("2018-09-01")]
    public void DetermineCategory_UnderMinimumAge_ThrowsDomainRuleException(string birthDateIso)
    {
        // Arrange
        var birthDate = DateOnly.Parse(birthDateIso, CultureInfo.InvariantCulture);

        // Act
        DomainRuleException ex = Assert.Throws<DomainRuleException>(
            () => AgeCategoryCalculator.DetermineCategory(birthDate, _fixedEventDate));

        // Assert
        Assert.Equal("participant.age.minimum", ex.Rule);
    }

    /// <summary>
    /// Перевіряє відхилення дати народження, що пізніша за дату змагань.
    /// </summary>
    [Fact]
    public void CalculateAgeOnDate_FutureBirthDate_ThrowsDomainRuleException()
    {
        // Arrange
        DateOnly futureBirthDate = _fixedEventDate.AddDays(1);

        // Act
        DomainRuleException ex = Assert.Throws<DomainRuleException>(
            () => AgeCategoryCalculator.CalculateAgeOnDate(futureBirthDate, _fixedEventDate));

        // Assert
        Assert.Equal("participant.birthdate.future", ex.Rule);
    }

    /// <summary>
    /// Перевіряє фіксацію результату фінішу для підтвердженої заявки через фейкове сховище.
    /// </summary>
    [Fact]
    public void RecordResult_ConfirmedRegistration_TransitionsToFinishedAndStoresResult()
    {
        // Arrange
        InMemoryRegistrationRepositoryFake fakeRepo = new();
        RegistrationService service = new(fakeRepo, new RegularPricingPolicy(), new DummyNotifier());
        Registration registration = new(1, 10, _fixedEventDate);
        registration.AddItem(new RegistrationItem("RUN-10K", 1, 300m));
        service.Place(registration);
        service.Confirm(1);
        DateTimeOffset start = new(2026, 5, 16, 9, 0, 0, TimeSpan.FromHours(3));
        RaceResult raceResult = new(start, start.AddMinutes(42), TimeSpan.FromSeconds(10));

        // Act
        service.RecordResult(1, raceResult);

        // Assert
        Assert.Equal(RegistrationStatus.Finished, registration.Status);
        Assert.Equal(TimeSpan.FromSeconds(42 * 60 + 10), registration.Result?.GetNormalizedOfficialDuration());
    }

    /// <summary>
    /// Перевіряє заборону внесення результату для непідтвердженої заявки.
    /// </summary>
    [Fact]
    public void RecordResult_NewRegistration_ThrowsDomainRuleException()
    {
        // Arrange
        InMemoryRegistrationRepositoryFake fakeRepo = new();
        RegistrationService service = new(fakeRepo, new RegularPricingPolicy(), new DummyNotifier());
        Registration registration = new(1, 10, _fixedEventDate);
        registration.AddItem(new RegistrationItem("RUN-10K", 1, 300m));
        service.Place(registration);
        DateTimeOffset start = new(2026, 5, 16, 9, 0, 0, TimeSpan.FromHours(3));
        RaceResult raceResult = new(start, start.AddMinutes(40), TimeSpan.Zero);

        // Act
        DomainRuleException ex = Assert.Throws<DomainRuleException>(
            () => service.RecordResult(1, raceResult));

        // Assert
        Assert.Equal("registration.finishable", ex.Rule);
    }

    /// <summary>
    /// Перевіряє формування порожнього протоколу за відсутності фінішних результатів.
    /// </summary>
    [Fact]
    public void BuildProtocol_NoFinishedRegistrations_ReturnsEmptyProtocolAndPlaceholderText()
    {
        // Arrange
        Dictionary<int, Participant> participants = new()
        {
            [1] = new Participant(1, "Спортсмен #001", "a1@example.test", new DateOnly(1995, 4, 10)),
        };
        Registration newReg = new(101, 1, _fixedEventDate);
        newReg.AddItem(new RegistrationItem("RUN-10K", 1, 300m));

        // Act
        IReadOnlyList<CompetitionProtocolEntry> entries = CompetitionProtocolService.BuildProtocol(
            [newReg],
            participants,
            _fixedEventDate);
        string report = CompetitionProtocolService.FormatReport("Тестovий забіг", _fixedEventDate, entries);

        // Assert
        Assert.Empty(entries);
        Assert.Contains("Фінішні результати відсутні.", report, StringComparison.Ordinal);
    }

    /// <summary>
    /// Перевіряє формування протоколу для одного фінішера з присвоєнням першого місця.
    /// </summary>
    [Fact]
    public void BuildProtocol_SingleFinisher_AssignsFirstPlace()
    {
        // Arrange
        Dictionary<int, Participant> participants = new()
        {
            [1] = new Participant(1, "Спортсмен #001", "a1@example.test", new DateOnly(2008, 5, 16)),
        };
        Registration reg = CreateFinishedRegistration(101, 1, TimeSpan.FromMinutes(45), TimeSpan.Zero);

        // Act
        IReadOnlyList<CompetitionProtocolEntry> entries = CompetitionProtocolService.BuildProtocol(
            [reg],
            participants,
            _fixedEventDate);

        // Assert
        CompetitionProtocolEntry entry = Assert.Single(entries);
        Assert.Equal(1, entry.Rank);
        Assert.Equal(AgeCategory.Adult, entry.Category);
    }

    /// <summary>
    /// Перевіряє сортування, правило тай-брейку (1, 1, 3) та винесення дискваліфікованих (DSQ) у кінець групи.
    /// </summary>
    [Fact]
    public void BuildProtocol_MultipleParticipantsWithTieAndDisqualification_RanksCorrectly()
    {
        // Arrange
        Dictionary<int, Participant> participants = new()
        {
            [1] = new Participant(1, "Перший А", "a1@example.test", new DateOnly(1995, 1, 1)),
            [2] = new Participant(2, "Перший Б", "a2@example.test", new DateOnly(1994, 1, 1)),
            [3] = new Participant(3, "Третій В", "a3@example.test", new DateOnly(1993, 1, 1)),
            [4] = new Participant(4, "Порушник Г", "a4@example.test", new DateOnly(1992, 1, 1)),
        };

        Registration r1 = CreateFinishedRegistration(101, 1, TimeSpan.FromMinutes(40), TimeSpan.Zero);
        Registration r2 = CreateFinishedRegistration(102, 2, TimeSpan.FromMinutes(39), TimeSpan.FromSeconds(60));
        Registration r3 = CreateFinishedRegistration(103, 3, TimeSpan.FromMinutes(42), TimeSpan.Zero);
        Registration r4 = new(104, 4, _fixedEventDate);
        r4.AddItem(new RegistrationItem("RUN-10K", 1, 300m));
        r4.Confirm();
        r4.Disqualify();

        // Act
        IReadOnlyList<CompetitionProtocolEntry> entries = CompetitionProtocolService.BuildProtocol(
            [r3, r4, r1, r2],
            participants,
            _fixedEventDate);
        string report = CompetitionProtocolService.FormatReport("Кубок", _fixedEventDate, entries);

        // Assert
        Assert.Equal(4, entries.Count);
        Assert.Equal(1, entries[0].Rank);
        Assert.Equal(1, entries[1].Rank);
        Assert.Equal(3, entries[2].Rank);
        Assert.Null(entries[3].Rank);
        Assert.Contains("DSQ", report, StringComparison.Ordinal);
    }

    /// <summary>
    /// Перевіряє пошук заявок одночасно за двома критеріями: станом і віковою категорією.
    /// </summary>
    [Fact]
    public void SearchByStatusAndCategory_MatchingFilters_ReturnsOnlyMatchingRegistrations()
    {
        // Arrange
        Dictionary<int, Participant> participants = new()
        {
            [1] = new Participant(1, "Юніор", "j@example.test", new DateOnly(2010, 1, 1)),
            [2] = new Participant(2, "Дорослий", "a@example.test", new DateOnly(1990, 1, 1)),
        };
        Registration r1 = CreateFinishedRegistration(101, 1, TimeSpan.FromMinutes(41), TimeSpan.Zero);
        Registration r2 = CreateFinishedRegistration(102, 2, TimeSpan.FromMinutes(42), TimeSpan.Zero);

        // Act
        IReadOnlyList<Registration> found = CompetitionProtocolService.SearchByStatusAndCategory(
            [r1, r2],
            participants,
            _fixedEventDate,
            RegistrationStatus.Finished,
            AgeCategory.Junior);

        // Assert
        Registration single = Assert.Single(found);
        Assert.Equal(101, single.Id);
    }

    private static Registration CreateFinishedRegistration(
        int regId,
        int participantId,
        TimeSpan rawDuration,
        TimeSpan penalty)
    {
        Registration registration = new(regId, participantId, _fixedEventDate);
        registration.AddItem(new RegistrationItem("RUN-10K", 1, 300m));
        registration.Confirm();
        DateTimeOffset start = new(2026, 5, 16, 9, 0, 0, TimeSpan.FromHours(3));
        registration.Finish(new RaceResult(start, start.Add(rawDuration), penalty));
        return registration;
    }

    private sealed class DummyNotifier : Core.Abstractions.INotifier
    {
        public void Notify(Registration registration, decimal total)
        {
        }
    }
}
