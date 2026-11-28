namespace SportEvents.Core.Domain;

/// <summary>
/// Визначає вікову категорію учасника змагань на дату старту.
/// </summary>
public enum AgeCategory
{
    /// <summary>
    /// Юніори (від 14 до 17 років включно).
    /// </summary>
    Junior = 0,

    /// <summary>
    /// Дорослі (від 18 до 39 років включно).
    /// </summary>
    Adult = 1,

    /// <summary>
    /// Майстри (від 40 до 54 років включно).
    /// </summary>
    Master = 2,

    /// <summary>
    /// Ветерани (55 років і старше).
    /// </summary>
    Senior = 3,
}
