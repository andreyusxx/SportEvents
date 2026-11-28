using SportEvents.Core.Domain;

namespace SportEvents.Core.Services;

/// <summary>
/// Представляє один рядок підсумкового протоколу змагань.
/// </summary>
/// <param name="Rank">Присвоєне місце у віковій групі або null для дискваліфікованих (DSQ).</param>
/// <param name="RegistrationId">Ідентифікатор заявки учасника.</param>
/// <param name="ParticipantName">Прізвище та ім'я учасника.</param>
/// <param name="Age">Вік учасника на дату змагань.</param>
/// <param name="Category">Вікова група учасника.</param>
/// <param name="Status">Підсумковий статус заявки (Finished або Disqualified).</param>
/// <param name="OfficialDuration">Офіційний нормалізований час фінішу або null для DSQ.</param>
public sealed record CompetitionProtocolEntry(
    int? Rank,
    int RegistrationId,
    string ParticipantName,
    int Age,
    AgeCategory Category,
    RegistrationStatus Status,
    TimeSpan? OfficialDuration);
