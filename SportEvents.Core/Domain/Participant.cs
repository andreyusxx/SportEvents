namespace SportEvents.Core.Domain;

/// <summary>
/// Представляє зареєстрованого учасника спортивних подій.
/// </summary>
public sealed record Participant
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Participant"/> class.
    /// Ініціалізує картку учасника без дати народження (для зворотної сумісності).
    /// </summary>
    /// <param name="id">Унікальний ідентифікатор учасника.</param>
    /// <param name="name">Прізвище та ім'я учасника.</param>
    /// <param name="email">Електронна пошта учасника.</param>
    public Participant(int id, string name, string email)
        : this(id, name, email, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Participant"/> class.
    /// Ініціалізує повну картку учасника з датою народження.
    /// </summary>
    /// <param name="id">Унікальний ідентифікатор учасника.</param>
    /// <param name="name">Прізвище та ім'я учасника.</param>
    /// <param name="email">Електронна пошта учасника.</param>
    /// <param name="birthDate">Дата народження учасника або null, якщо не вказана.</param>
    /// <exception cref="ArgumentOutOfRangeException">Ідентифікатор менший або дорівнює нулю.</exception>
    /// <exception cref="ArgumentException">Ім'я порожнє або електронна пошта не містить символ @.</exception>
    public Participant(int id, string name, string email, DateOnly? birthDate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        if (!email.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("Електронна пошта повинна містити символ @.", nameof(email));
        }

        Id = id;
        Name = name.Trim();
        Email = email.Trim();
        BirthDate = birthDate;
    }

    /// <summary>
    /// Gets унікальний ідентифікатор учасника.
    /// </summary>
    public int Id { get; }

    /// <summary>
    /// Gets прізвище та ім'я учасника.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets електронну пошту учасника.
    /// </summary>
    public string Email { get; }

    /// <summary>
    /// Gets дату народження учасника.
    /// </summary>
    public DateOnly? BirthDate { get; }

    /// <summary>
    /// Gets a value indicating whether учасник має чинну спортивну ліцензію.
    /// </summary>
    public bool IsLicensed { get; init; }
}
