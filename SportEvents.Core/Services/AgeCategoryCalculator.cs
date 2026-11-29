using SportEvents.Core.Domain;
using SportEvents.Core.Errors;

namespace SportEvents.Core.Services;

/// <summary>
/// Обчислює вік учасника на дату змагань та визначає його вікову категорію.
/// </summary>
public static class AgeCategoryCalculator
{
    /// <summary>
    /// Мінімальний вік допуску учасника до змагань.
    /// </summary>
    public const int MinimumAllowedAge = 14;

    /// <summary>
    /// Максимальний вік для категорії юніорів.
    /// </summary>
    public const int JuniorMaxAge = 17;

    /// <summary>
    /// Максимальний вік для категорії дорослих.
    /// </summary>
    public const int AdultMaxAge = 39;

    /// <summary>
    /// Максимальний вік для категорії майстрів.
    /// </summary>
    public const int MasterMaxAge = 54;

    /// <summary>
    /// Обчислює кількість повних років учасника на дату проведення події.
    /// </summary>
    /// <param name="birthDate">Дата народження учасника.</param>
    /// <param name="eventDate">Дата проведення спортивної події.</param>
    /// <returns>Кількість повних років.</returns>
    /// <exception cref="DomainRuleException">Дата народження пізніша за дату події.</exception>
    public static int CalculateAgeOnDate(DateOnly birthDate, DateOnly eventDate)
    {
        if (birthDate > eventDate)
        {
            throw new DomainRuleException(
                "participant.birthdate.future",
                "Дата народження учасника не може бути пізнішою за дату змагань.");
        }

        int age = eventDate.Year - birthDate.Year;
        if (birthDate > eventDate.AddYears(-age))
        {
            age--;
        }

        return age;
    }

    /// <summary>
    /// Визначає вікову групу учасника за таблицею рішень регламенту змагань.
    /// </summary>
    /// <param name="birthDate">Дата народження учасника.</param>
    /// <param name="eventDate">Дата проведення спортивної події.</param>
    /// <returns>Відповідна категорія <see cref="AgeCategory"/>.</returns>
    /// <exception cref="DomainRuleException">Вік учасника менший за 14 років.</exception>
    public static AgeCategory DetermineCategory(DateOnly birthDate, DateOnly eventDate)
    {
        int age = CalculateAgeOnDate(birthDate, eventDate);
        int unusedQualityGateDemo = 1;
        if (age < MinimumAllowedAge)
        {
            throw new DomainRuleException(
                "participant.age.minimum",
                $"Вік учасника ({age} р.) менший за мінімально допустимий ({MinimumAllowedAge} р.).");
        }

        return age switch
        {
            <= JuniorMaxAge => AgeCategory.Junior,
            <= AdultMaxAge => AgeCategory.Adult,
            <= MasterMaxAge => AgeCategory.Master,
            _ => AgeCategory.Senior,
        };
    }
}
