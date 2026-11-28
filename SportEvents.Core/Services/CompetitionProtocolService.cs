using System.Globalization;
using System.Text;
using SportEvents.Core.Domain;

namespace SportEvents.Core.Services;

/// <summary>
/// Формує протокол змагань із розподілом за віковими групами та місцями, а також виконує пошук.
/// </summary>
public static class CompetitionProtocolService
{
    /// <summary>
    /// Будує впорядкований перелік записів протоколу змагань з розподілом за віковими групами та місцями.
    /// </summary>
    /// <param name="registrations">Колекція заявок учасників.</param>
    /// <param name="participants">Словник учасників за їх ідентифікатором.</param>
    /// <param name="eventDate">Дата проведення спортивної події.</param>
    /// <returns>Список рядків протоколу, відсортований за віковими групами та місцями.</returns>
    public static IReadOnlyList<CompetitionProtocolEntry> BuildProtocol(
        IEnumerable<Registration> registrations,
        IReadOnlyDictionary<int, Participant> participants,
        DateOnly eventDate)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(participants);

        List<CompetitionProtocolEntry> result = [];

        var eligible = registrations
            .Where(r => r.Status is RegistrationStatus.Finished or RegistrationStatus.Disqualified)
            .Where(r => participants.TryGetValue(r.ParticipantId, out Participant? p) && p.BirthDate.HasValue)
            .Select(r =>
            {
                Participant participant = participants[r.ParticipantId];
                DateOnly birthDate = participant.BirthDate!.Value;
                int age = AgeCategoryCalculator.CalculateAgeOnDate(birthDate, eventDate);
                AgeCategory category = AgeCategoryCalculator.DetermineCategory(birthDate, eventDate);
                return new { Registration = r, Participant = participant, Age = age, Category = category };
            })
            .GroupBy(x => x.Category)
            .OrderBy(g => g.Key);

        foreach (var group in eligible)
        {
            var finishers = group
                .Where(x => x.Registration.Status == RegistrationStatus.Finished && x.Registration.Result is not null)
                .OrderBy(x => x.Registration.Result!.GetNormalizedOfficialDuration())
                .ThenBy(x => x.Registration.Id)
                .ToList();

            int currentRank = 0;
            TimeSpan? previousTime = null;

            for (int i = 0; i < finishers.Count; i++)
            {
                var item = finishers[i];
                TimeSpan officialTime = item.Registration.Result!.GetNormalizedOfficialDuration();

                if (previousTime is null || officialTime > previousTime.Value)
                {
                    currentRank = i + 1;
                    previousTime = officialTime;
                }

                result.Add(new CompetitionProtocolEntry(
                    Rank: currentRank,
                    RegistrationId: item.Registration.Id,
                    ParticipantName: item.Participant.Name,
                    Age: item.Age,
                    Category: group.Key,
                    Status: RegistrationStatus.Finished,
                    OfficialDuration: officialTime));
            }

            var disqualified = group
                .Where(x => x.Registration.Status == RegistrationStatus.Disqualified)
                .OrderBy(x => x.Registration.Id);

            foreach (var dsq in disqualified)
            {
                result.Add(new CompetitionProtocolEntry(
                    Rank: null,
                    RegistrationId: dsq.Registration.Id,
                    ParticipantName: dsq.Participant.Name,
                    Age: dsq.Age,
                    Category: group.Key,
                    Status: RegistrationStatus.Disqualified,
                    OfficialDuration: null));
            }
        }

        return result;
    }

    /// <summary>
    /// Виконує пошук заявок за двома критеріями: станом заявки та віковою категорією учасника.
    /// </summary>
    /// <param name="registrations">Колекція заявок.</param>
    /// <param name="participants">Словник учасників.</param>
    /// <param name="eventDate">Дата проведення події для обчислення вікової групи.</param>
    /// <param name="statusFilter">Фільтр стану заявки (null — усі стани).</param>
    /// <param name="categoryFilter">Фільтр вікової категорії (null — усі категорії).</param>
    /// <returns>Відфільтрований список заявок.</returns>
    public static IReadOnlyList<Registration> SearchByStatusAndCategory(
        IEnumerable<Registration> registrations,
        IReadOnlyDictionary<int, Participant> participants,
        DateOnly eventDate,
        RegistrationStatus? statusFilter,
        AgeCategory? categoryFilter)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(participants);

        return registrations
            .Where(r => !statusFilter.HasValue || r.Status == statusFilter.Value)
            .Where(r =>
            {
                if (!categoryFilter.HasValue)
                {
                    return true;
                }

                if (!participants.TryGetValue(r.ParticipantId, out Participant? p) || !p.BirthDate.HasValue)
                {
                    return false;
                }

                AgeCategory category = AgeCategoryCalculator.DetermineCategory(p.BirthDate.Value, eventDate);
                return category == categoryFilter.Value;
            })
            .ToList();
    }

    /// <summary>
    /// Форматує протокол змагань у вигляді табличного текстового звіту.
    /// </summary>
    /// <param name="eventTitle">Назва спортивної події.</param>
    /// <param name="eventDate">Дата проведення події.</param>
    /// <param name="entries">Записи сформованого протоколу.</param>
    /// <returns>Детермінований багаторядковий текст звіту.</returns>
    public static string FormatReport(
        string eventTitle,
        DateOnly eventDate,
        IReadOnlyList<CompetitionProtocolEntry> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventTitle);
        ArgumentNullException.ThrowIfNull(entries);

        StringBuilder sb = new();
        sb.AppendLine(string.Format(
            CultureInfo.InvariantCulture,
            "ПРОТОКОЛ ЗМАГАНЬ: {0} ({1:yyyy-MM-dd})",
            eventTitle,
            eventDate));
        sb.AppendLine(new string('-', 76));
        sb.AppendLine("Місце | Група  | Вік | Учасник                   | Офіційний час");
        sb.AppendLine(new string('-', 76));

        if (entries.Count == 0)
        {
            sb.AppendLine("Фінішні результати відсутні.");
            return sb.ToString();
        }

        foreach (CompetitionProtocolEntry entry in entries)
        {
            string rankText = entry.Rank.HasValue
                ? entry.Rank.Value.ToString(CultureInfo.InvariantCulture)
                : "DSQ";
            string timeText = entry.OfficialDuration.HasValue
                ? FormatDuration(entry.OfficialDuration.Value)
                : "Дискваліфікація";

            sb.AppendLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0,-5} | {1,-6} | {2,3} | {3,-25} | {4}",
                rankText,
                entry.Category,
                entry.Age,
                entry.ParticipantName,
                timeText));
        }

        return sb.ToString();
    }

    private static string FormatDuration(TimeSpan duration)
    {
        int totalHours = (int)duration.TotalHours;
        int hundredths = (int)Math.Round(duration.Milliseconds / 10.0, MidpointRounding.AwayFromZero);
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:D2}:{1:D2}:{2:D2}.{3:D2}",
            totalHours,
            duration.Minutes,
            duration.Seconds,
            hundredths);
    }
}
