using System.Globalization;
using System.Text.Json;
using SportEvents.Core.Abstractions;
using SportEvents.Core.Domain;

namespace SportEvents.Core.Infrastructure;

/// <summary>
/// Генерує та завантажує умовні довідники учасників і заявок обсягом 60 записів у теку data.
/// </summary>
public static class SampleDataSeeder
{
    /// <summary>
    /// Кількість умовних записів у довідниках за замовчуванням (в межах 50–500 записів).
    /// </summary>
    public const int DefaultRecordsCount = 60;

    private const int BaseBirthYear = 1965;
    private const int BirthYearSpan = 45;
    private const decimal StandardRaceFee = 350.00m;
    private const decimal HalfMarathonFee = 550.00m;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
    };

    /// <summary>
    /// Забезпечує наявність умовних даних у каталозі data та завантажує учасників і заявки.
    /// </summary>
    /// <param name="dataDirectory">Шлях до каталогу даних.</param>
    /// <param name="repository">Сховище заявок для початкового заповнення.</param>
    /// <returns>Словник завантажених учасників за ідентифікатором.</returns>
    public static Dictionary<int, Participant> EnsureSeeded(
        string dataDirectory,
        IRegistrationRepository repository)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentNullException.ThrowIfNull(repository);

        Directory.CreateDirectory(dataDirectory);
        string participantsPath = Path.Combine(dataDirectory, "participants.json");

        List<ParticipantDto> participantDtos = LoadOrCreateParticipants(participantsPath);
        var participants = participantDtos
            .Select(dto => new Participant(dto.Id, dto.Name, dto.Email, dto.BirthDate)
            {
                IsLicensed = dto.IsLicensed,
            })
            .ToDictionary(p => p.Id);

        if (repository.GetAll().Count == 0)
        {
            SeedRegistrations(participants.Values, repository);
        }

        return participants;
    }

    /// <summary>
    /// Зберігає актуальний довідник учасників у JSON-файл.
    /// </summary>
    /// <param name="dataDirectory">Шлях до каталогу даних.</param>
    /// <param name="participants">Колекція учасників.</param>
    public static void SaveParticipants(string dataDirectory, IEnumerable<Participant> participants)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        ArgumentNullException.ThrowIfNull(participants);

        Directory.CreateDirectory(dataDirectory);
        string participantsPath = Path.Combine(dataDirectory, "participants.json");

        var dtos = participants
            .OrderBy(p => p.Id)
            .Select(p => new ParticipantDto(p.Id, p.Name, p.Email, p.BirthDate, p.IsLicensed))
            .ToList();

        string json = JsonSerializer.Serialize(dtos, _jsonOptions);
        File.WriteAllText(participantsPath, json);
    }

    private static List<ParticipantDto> LoadOrCreateParticipants(string filePath)
    {
        if (File.Exists(filePath))
        {
            string existingJson = File.ReadAllText(filePath);
            List<ParticipantDto>? loaded = JsonSerializer.Deserialize<List<ParticipantDto>>(existingJson, _jsonOptions);
            if (loaded is { Count: > 0 })
            {
                return loaded;
            }
        }

        List<ParticipantDto> generated = [];
        for (int i = 1; i <= DefaultRecordsCount; i++)
        {
            int year = BaseBirthYear + (i % BirthYearSpan);
            int month = (i % 12) + 1;
            int day = (i % 28) + 1;
            DateOnly birthDate = new(year, month, day);
            string code = i.ToString("D3", CultureInfo.InvariantCulture);

            generated.Add(new ParticipantDto(
                Id: i,
                Name: $"Спортсмен #{code}",
                Email: $"athlete{code}@example.test",
                BirthDate: birthDate,
                IsLicensed: i % 3 == 0));
        }

        File.WriteAllText(filePath, JsonSerializer.Serialize(generated, _jsonOptions));
        return generated;
    }

    private static void SeedRegistrations(
        IEnumerable<Participant> participants,
        IRegistrationRepository repository)
    {
        DateOnly createdAt = new(2026, 5, 1);
        int regId = 100;

        foreach (Participant participant in participants)
        {
            regId++;
            Registration registration = new(regId, participant.Id, createdAt);
            bool isHalfMarathon = participant.Id % 2 == 0;
            registration.AddItem(new RegistrationItem(
                isHalfMarathon ? "RUN-21K" : "RUN-10K",
                1,
                isHalfMarathon ? HalfMarathonFee : StandardRaceFee));

            ApplySampleLifecycle(registration, participant.Id);
            repository.Add(registration);
        }
    }

    private static void ApplySampleLifecycle(Registration registration, int seed)
    {
        if (seed % 5 == 0)
        {
            return;
        }

        registration.Confirm();

        if (seed % 11 == 0)
        {
            registration.Disqualify();
            return;
        }

        if (seed % 4 != 0)
        {
            int minutes = 38 + (seed % 25);
            int seconds = (seed * 7) % 60;
            DateTimeOffset start = new(2026, 5, 16, 9, 0, 0, TimeSpan.FromHours(3));
            DateTimeOffset finish = start.AddMinutes(minutes).AddSeconds(seconds);
            TimeSpan penalty = seed % 6 == 0 ? TimeSpan.FromSeconds(15) : TimeSpan.Zero;
            RaceResult result = new(start, finish, penalty);
            registration.Finish(result);
        }
    }

    private sealed record ParticipantDto(
        int Id,
        string Name,
        string Email,
        DateOnly? BirthDate,
        bool IsLicensed);
}
