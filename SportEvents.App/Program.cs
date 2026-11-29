using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using SportEvents.Core.Abstractions;
using SportEvents.Core.Domain;
using SportEvents.Core.Errors;
using SportEvents.Core.Infrastructure;
using SportEvents.Core.Pricing;
using SportEvents.Core.Services;

namespace SportEvents.App;

/// <summary>
/// Точка входу консольного застосунку SportEvents (композиційний корінь).
/// </summary>
public static class Program
{
    private const string DefaultEventTitle = "Весняний кубок з бігу 2026";
    private static readonly DateOnly _defaultEventDate = new(2026, 5, 16);

    /// <summary>
    /// Запускає інтерактивне меню системи реєстрації та обліку результатів змагань.
    /// </summary>
    public static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        string baseDir = Directory.GetCurrentDirectory();
        string dataDir = Path.Combine(baseDir, "data");
        string registrationsPath = Path.Combine(dataDir, "registrations.json");
        string logPath = Path.Combine(baseDir, "logs", "sportevents.log");

        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new SimpleFileLoggerProvider(logPath));
        });

        ILogger<RegistrationService> logger = loggerFactory.CreateLogger<RegistrationService>();
        FileRegistrationRepository repository = new(registrationsPath);
        IPricingPolicy pricing = new DiscountPricingPolicy(0.05m);
        INotifier notifier = new ConsoleNotifier(Console.Out);
        RegistrationService service = new(repository, pricing, notifier, logger);

        Dictionary<int, Participant> participants = SampleDataSeeder.EnsureSeeded(dataDir, repository);
        repository.Save();

        RunMenuLoop(service, repository, participants, dataDir);
    }

    private static void RunMenuLoop(
        RegistrationService service,
        FileRegistrationRepository repository,
        Dictionary<int, Participant> participants,
        string dataDir)
    {
        while (true)
        {
            PrintMenu();
            string choice = (Console.ReadLine() ?? string.Empty).Trim();

            if (choice == "0")
            {
                repository.Save();
                SampleDataSeeder.SaveParticipants(dataDir, participants.Values);
                Console.WriteLine("Дані збережено. Роботу завершено.");
                return;
            }

            DispatchMenuChoice(choice, service, repository, participants, dataDir);
        }
    }

    private static void PrintMenu()
    {
        Console.WriteLine();
        Console.WriteLine("=== SPORTEVENTS: РЕЄСТРАЦІЯ ТА РЕЗУЛЬТАТИ ЗМАГАНЬ ===");
        Console.WriteLine("1. [UC-01] Зареєструвати учасника");
        Console.WriteLine("2. [UC-02] Оформити заявку на подію");
        Console.WriteLine("3. [UC-03] Змінити стан заявки (Confirm / Cancel / Disqualify)");
        Console.WriteLine("4. [UC-04] Внести результат фінішу учасника");
        Console.WriteLine("5. [UC-05] Пошук заявок за станом і віковою групою");
        Console.WriteLine("6. [UC-06] Сформувати звіт «Протокол змагань»");
        Console.WriteLine("7. [UC-07] Зберегти дані на диск (JSON)");
        Console.WriteLine("0. Зберегти та вийти");
        Console.Write("Оберіть дію: ");
    }

    private static void DispatchMenuChoice(
        string choice,
        RegistrationService service,
        FileRegistrationRepository repository,
        Dictionary<int, Participant> participants,
        string dataDir)
    {
        try
        {
            switch (choice)
            {
                case "1":
                    HandleRegisterParticipant(participants);
                    break;
                case "2":
                    HandleCreateRegistration(service, repository, participants);
                    break;
                case "3":
                    HandleChangeStatus(service);
                    break;
                case "4":
                    HandleRecordResult(service);
                    break;
                case "5":
                    HandleSearch(repository, participants);
                    break;
                case "6":
                    HandleProtocolReport(repository, participants);
                    break;
                case "7":
                    repository.Save();
                    SampleDataSeeder.SaveParticipants(dataDir, participants.Values);
                    Console.WriteLine("Дані успішно збережено у теку data/.");
                    break;
                default:
                    Console.WriteLine("Невідома команда. Введіть цифру від 0 до 7.");
                    break;
            }
        }
        catch (DomainRuleException ex)
        {
            Console.WriteLine($"Відмова за правилом домену [{ex.Rule}]: {ex.Message}");
        }
        catch (StorageException ex)
        {
            Console.WriteLine($"Помилка файлового сховища: {ex.Message}");
        }
    }

    private static void HandleRegisterParticipant(Dictionary<int, Participant> participants)
    {
        Console.Write("ПІБ учасника: ");
        string name = (Console.ReadLine() ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            Console.WriteLine("Помилка вводу: ПІБ не може бути порожнім.");
            return;
        }

        Console.Write("Електронна пошта: ");
        string email = (Console.ReadLine() ?? string.Empty).Trim();
        if (!email.Contains('@', StringComparison.Ordinal))
        {
            Console.WriteLine("Помилка вводу: пошта повинна мітити символ @.");
            return;
        }

        Console.Write("Дата народження (рррр-мм-дд): ");
        if (!DateOnly.TryParseExact(Console.ReadLine(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly birthDate))
        {
            Console.WriteLine("Помилка вводу: очікується дата у форматі рррр-мм-дд.");
            return;
        }

        AgeCategory category = AgeCategoryCalculator.DetermineCategory(birthDate, _defaultEventDate);
        int nextId = participants.Count == 0 ? 1 : participants.Keys.Max() + 1;
        Participant participant = new(nextId, name, email, birthDate);
        participants[nextId] = participant;

        Console.WriteLine($"Учасника #{nextId} зареєстровано. Вікова група: {category}.");
    }

    private static void HandleCreateRegistration(
        RegistrationService service,
        FileRegistrationRepository repository,
        Dictionary<int, Participant> participants)
    {
        if (!TryReadPositiveInt("Ідентифікатор учасника: ", out int participantId) || !participants.ContainsKey(participantId))
        {
            Console.WriteLine("Помилка вводу: учасника з таким ID не знайдено.");
            return;
        }

        Console.Write("Код дистанції (напр. RUN-10K): ");
        string code = (Console.ReadLine() ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code))
        {
            Console.WriteLine("Помилка вводу: код дистанції не може бути порожнім.");
            return;
        }

        if (!TryReadPositiveInt("Кількість слотів: ", out int qty))
        {
            Console.WriteLine("Помилка вводу: кількість має бути додатним цілим числом.");
            return;
        }

        Console.Write("Ціна за слот (грн): ");
        if (!decimal.TryParse(Console.ReadLine(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal price) || price < 0m)
        {
            Console.WriteLine("Помилка вводу: некоректна сума.");
            return;
        }

        int nextRegId = repository.GetAll().Count == 0 ? 101 : repository.GetAll().Max(r => r.Id) + 1;
        Registration registration = new(nextRegId, participantId, _defaultEventDate);
        registration.AddItem(new RegistrationItem(code, qty, price));
        decimal total = service.Place(registration);
        Console.WriteLine($"Заявку #{nextRegId} створено у стані New. До сплати: {total:F2} грн.");
    }

    private static void HandleChangeStatus(RegistrationService service)
    {
        if (!TryReadPositiveInt("Ідентифікатор заявки: ", out int regId))
        {
            Console.WriteLine("Помилка вводу: некоректний ID заявки.");
            return;
        }

        Console.Write("Дія (1 - Confirm, 2 - Cancel, 3 - Disqualify): ");
        string action = (Console.ReadLine() ?? string.Empty).Trim();

        switch (action)
        {
            case "1":
                service.Confirm(regId);
                Console.WriteLine($"Заявку #{regId} підтверджено (Confirmed).");
                break;
            case "2":
                service.Cancel(regId);
                Console.WriteLine($"Заявку #{regId} скасовано (Cancelled).");
                break;
            case "3":
                service.Disqualify(regId);
                Console.WriteLine($"Заявку #{regId} дискваліфіковано (Disqualified).");
                break;
            default:
                Console.WriteLine("Помилка вводу: оберіть 1, 2 або 3.");
                break;
        }
    }

    private static void HandleRecordResult(RegistrationService service)
    {
        if (!TryReadPositiveInt("Ідентифікатор підтвердженої заявки: ", out int regId))
        {
            Console.WriteLine("Помилка вводу: некоректний ID заявки.");
            return;
        }

        Console.Write("Час фінішу (гг:хх:сс): ");
        if (!TimeSpan.TryParseExact(Console.ReadLine(), @"hh\:mm\:ss", CultureInfo.InvariantCulture, out TimeSpan rawTime) || rawTime <= TimeSpan.Zero)
        {
            Console.WriteLine("Помилка вводу: введіть час у форматі гг:хх:сс (більше 0).");
            return;
        }

        Console.Write("Штраф у секундах (0 якщо немає): ");
        if (!int.TryParse(Console.ReadLine(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int penaltySec) || penaltySec < 0)
        {
            Console.WriteLine("Помилка вводу: штраф має бути невід'ємним цілим числом.");
            return;
        }

        DateTimeOffset start = new(_defaultEventDate.Year, _defaultEventDate.Month, _defaultEventDate.Day, 9, 0, 0, TimeSpan.FromHours(3));
        RaceResult result = new(start, start.Add(rawTime), TimeSpan.FromSeconds(penaltySec));
        service.RecordResult(regId, result);
        Console.WriteLine($"Результат зафіксовано. Офіційний час: {result.FormatOfficialDuration()}.");
    }

    private static void HandleSearch(
        FileRegistrationRepository repository,
        Dictionary<int, Participant> participants)
    {
        Console.Write("Стан заявки (New / Confirmed / Finished / Cancelled / Disqualified або Enter для всіх): ");
        string statusInput = (Console.ReadLine() ?? string.Empty).Trim();
        RegistrationStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(statusInput))
        {
            if (!Enum.TryParse(statusInput, true, out RegistrationStatus parsedStatus))
            {
                Console.WriteLine("Помилка вводу: невідомий стан заявки.");
                return;
            }

            statusFilter = parsedStatus;
        }

        Console.Write("Вікова група (Junior / Adult / Master / Senior або Enter для всіх): ");
        string catInput = (Console.ReadLine() ?? string.Empty).Trim();
        AgeCategory? catFilter = null;
        if (!string.IsNullOrEmpty(catInput))
        {
            if (!Enum.TryParse(catInput, true, out AgeCategory parsedCat))
            {
                Console.WriteLine("Помилка вводу: невідома вікова група.");
                return;
            }

            catFilter = parsedCat;
        }

        IReadOnlyList<Registration> found = CompetitionProtocolService.SearchByStatusAndCategory(
            repository.GetAll(),
            participants,
            _defaultEventDate,
            statusFilter,
            catFilter);

        Console.WriteLine($"Знайдено записів: {found.Count}");
        foreach (Registration reg in found.Take(15))
        {
            string name = participants.TryGetValue(reg.ParticipantId, out Participant? p) ? p.Name : "Невідомий";
            Console.WriteLine($"  Заявка #{reg.Id} | {name} | Стан: {reg.Status}");
        }
    }

    private static void HandleProtocolReport(
        FileRegistrationRepository repository,
        Dictionary<int, Participant> participants)
    {
        IReadOnlyList<CompetitionProtocolEntry> protocol = CompetitionProtocolService.BuildProtocol(
            repository.GetAll(),
            participants,
            _defaultEventDate);

        string report = CompetitionProtocolService.FormatReport(DefaultEventTitle, _defaultEventDate, protocol);
        Console.WriteLine();
        Console.WriteLine(report);
    }

    private static bool TryReadPositiveInt(string prompt, out int value)
    {
        Console.Write(prompt);
        return int.TryParse(Console.ReadLine(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value > 0;
    }
}
