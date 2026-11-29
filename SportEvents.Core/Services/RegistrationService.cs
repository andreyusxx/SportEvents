using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SportEvents.Core.Abstractions;
using SportEvents.Core.Domain;
using SportEvents.Core.Errors;

namespace SportEvents.Core.Services;

/// <summary>
/// Прикладний сервіс для оформлення заявок, розрахунку вартості, зміни станів і фіксації результатів.
/// </summary>
public sealed class RegistrationService
{
    private const decimal VolumeDiscountThreshold = 2000.00m;
    private const decimal VolumeDiscountRate = 0.10m;
    private const decimal MaxVolumeDiscount = 600.00m;

    private static readonly Action<ILogger, int, int, Exception?> _logStartingPlace =
        LoggerMessage.Define<int, int>(
            LogLevel.Information,
            new EventId(1001, "UC-02:Place"),
            "Початок оформлення заявки #{RegistrationId} для учасника #{ParticipantId}");

    private static readonly Action<ILogger, int, decimal, Exception?> _logPlacedSuccess =
        LoggerMessage.Define<int, decimal>(
            LogLevel.Information,
            new EventId(1002, "UC-02:Place"),
            "Заявку #{RegistrationId} оформлено, сума до сплати: {Amount:F2} грн");

    private static readonly Action<ILogger, int, string, Exception?> _logOperationRejected =
        LoggerMessage.Define<int, string>(
            LogLevel.Warning,
            new EventId(1003, "UC-03:Transition"),
            "Операцію для заявки #{RegistrationId} відхилено за правилом {Rule}");

    private static readonly Action<ILogger, int, Exception?> _logStorageFailure =
        LoggerMessage.Define<int>(
            LogLevel.Error,
            new EventId(1004, "Storage"),
            "Критичний збій збереження даних для заявки #{RegistrationId}");

    private static readonly Action<ILogger, int, string, Exception?> _logStatusChanged =
        LoggerMessage.Define<int, string>(
            LogLevel.Information,
            new EventId(1005, "UC-03:Transition"),
            "Заявку #{RegistrationId} успішно переведено у стан {Status}");

    private static readonly Action<ILogger, int, string, Exception?> _logResultRecorded =
        LoggerMessage.Define<int, string>(
            LogLevel.Information,
            new EventId(1006, "UC-04:RecordResult"),
            "Зафіксовано офіційний результат заявки #{RegistrationId}: {OfficialTime}");

    private readonly IRegistrationRepository _repository;
    private readonly IPricingPolicy _pricing;
    private readonly INotifier _notifier;
    private readonly ILogger<RegistrationService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegistrationService"/> class.
    /// </summary>
    /// <param name="repository">Сховище заявок.</param>
    /// <param name="pricing">Політика розрахунку вартості позицій.</param>
    /// <param name="notifier">Канал сповіщення учасників.</param>
    public RegistrationService(
        IRegistrationRepository repository,
        IPricingPolicy pricing,
        INotifier notifier)
        : this(repository, pricing, notifier, NullLogger<RegistrationService>.Instance)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RegistrationService"/> class.
    /// </summary>
    /// <param name="repository">Сховище заявок.</param>
    /// <param name="pricing">Політика розрахунку вартості позицій.</param>
    /// <param name="notifier">Канал сповіщення учасників.</param>
    /// <param name="logger">Екземпляр структурованого журналу.</param>
    public RegistrationService(
        IRegistrationRepository repository,
        IPricingPolicy pricing,
        INotifier notifier,
        ILogger<RegistrationService> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(pricing);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(logger);

        _repository = repository;
        _pricing = pricing;
        _notifier = notifier;
        _logger = logger;
    }

    /// <summary>
    /// Обчислює підсумкову суму заявки з урахуванням тарифної політики та обсягової знижки.
    /// </summary>
    /// <param name="registration">Заявка для розрахунку.</param>
    /// <returns>Фінальна сума у гривнях, округлена до копійок.</returns>
    public decimal TotalOf(Registration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        decimal subtotal = 0m;
        foreach (RegistrationItem item in registration.Items)
        {
            subtotal += _pricing.PriceOf(item);
        }

        if (subtotal > VolumeDiscountThreshold)
        {
            decimal discount = Math.Min(subtotal * VolumeDiscountRate, MaxVolumeDiscount);
            subtotal -= discount;
        }

        return Math.Round(subtotal, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Оформлює нову заявку, зберігає її у сховищі та надсилає сповіщення.
    /// </summary>
    /// <param name="registration">Заявка для оформлення.</param>
    /// <returns>Підсумкова сума до сплати.</returns>
    public decimal Place(Registration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        if (registration.Items.Count == 0)
        {
            _logOperationRejected(_logger, registration.Id, "registration.not_empty", null);
            throw new DomainRuleException(
                "registration.not_empty",
                "Неможливо оформити заявку без жодної позиції.");
        }

        _logStartingPlace(_logger, registration.Id, registration.ParticipantId, null);

        decimal total = TotalOf(registration);
        try
        {
            _repository.Add(registration);
        }
        catch (Exception ex) when (ex is IOException or StorageException)
        {
            _logStorageFailure(_logger, registration.Id, ex);
            throw;
        }

        _notifier.Notify(registration, total);
        _logPlacedSuccess(_logger, registration.Id, total, null);
        return total;
    }

    /// <summary>
    /// Підтверджує нову заявку та переводить її у стан <see cref="RegistrationStatus.Confirmed"/>.
    /// </summary>
    /// <param name="registrationId">Ідентифікатор заявки.</param>
    public void Confirm(int registrationId)
    {
        Registration registration = GetRequiredRegistration(registrationId, "registration.confirmable");
        if (registration.Status != RegistrationStatus.New || registration.Items.Count == 0)
        {
            _logOperationRejected(_logger, registrationId, "registration.confirmable", null);
            throw new DomainRuleException(
                "registration.confirmable",
                $"Підтвердження заявки #{registrationId} у стані {registration.Status} заборонено.");
        }

        registration.Confirm();
        _logStatusChanged(_logger, registrationId, nameof(RegistrationStatus.Confirmed), null);
    }

    /// <summary>
    /// Скасовує нову заявку, якщо її поточний стан дозволяє скасування.
    /// </summary>
    /// <param name="registrationId">Ідентифікатор заявки.</param>
    public void Cancel(int registrationId)
    {
        Registration registration = GetRequiredRegistration(registrationId, "registration.cancellable");
        if (registration.Status != RegistrationStatus.New)
        {
            _logOperationRejected(_logger, registrationId, "registration.cancellable", null);
            throw new DomainRuleException(
                "registration.cancellable",
                $"Скасування заявки #{registrationId} у стані {registration.Status} заборонено.");
        }

        registration.Cancel();
        _logStatusChanged(_logger, registrationId, nameof(RegistrationStatus.Cancelled), null);
    }

    /// <summary>
    /// Дискваліфікує підтверджену заявку учасника.
    /// </summary>
    /// <param name="registrationId">Ідентифікатор заявки.</param>
    public void Disqualify(int registrationId)
    {
        Registration registration = GetRequiredRegistration(registrationId, "registration.disqualifiable");
        if (registration.Status != RegistrationStatus.Confirmed)
        {
            _logOperationRejected(_logger, registrationId, "registration.disqualifiable", null);
            throw new DomainRuleException(
                "registration.disqualifiable",
                $"Дискваліфікація заявки #{registrationId} у стані {registration.Status} заборонена.");
        }

        registration.Disqualify();
        _logStatusChanged(_logger, registrationId, nameof(RegistrationStatus.Disqualified), null);
    }

    /// <summary>
    /// Фіксує фінішний результат учасника для підтвердженої заявки та переводить її у стан Finished.
    /// </summary>
    /// <param name="registrationId">Ідентифікатор заявки.</param>
    /// <param name="result">Офіційний результат проходження дистанції.</param>
    public void RecordResult(int registrationId, RaceResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        Registration registration = GetRequiredRegistration(registrationId, "registration.finishable");
        if (registration.Status != RegistrationStatus.Confirmed)
        {
            _logOperationRejected(_logger, registrationId, "registration.finishable", null);
            throw new DomainRuleException(
                "registration.finishable",
                $"Внесення результату заборонено для заявки #{registrationId} у стані {registration.Status}.");
        }

        registration.Finish(result);
        _notifier.Notify(registration, TotalOf(registration));
        _logResultRecorded(_logger, registrationId, result.FormatOfficialDuration(), null);
    }

    private Registration GetRequiredRegistration(int registrationId, string ruleCode)
    {
        Registration? registration = _repository.GetById(registrationId);
        if (registration is null)
        {
            _logOperationRejected(_logger, registrationId, ruleCode, null);
            throw new DomainRuleException(
                "registration.exists",
                $"Заявку з ідентифікатором {registrationId} не знайдено.");
        }

        return registration;
    }
}
