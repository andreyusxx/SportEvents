namespace SportEvents.Core.Domain;

/// <summary>
/// Представляє агрегат заявки учасника на участь у спортивних змаганнях.
/// </summary>
public sealed class Registration
{
    private readonly List<RegistrationItem> _items = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="Registration"/> class.
    /// Ініціалізує нову заявку у початковому стані <see cref="RegistrationStatus.New"/>.
    /// </summary>
    /// <param name="id">Унікальний ідентифікатор заявки.</param>
    /// <param name="participantId">Ідентифікатор учасника змагань.</param>
    /// <param name="createdAt">Дата створення заявки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Ідентифікатор заявки або учасника менший чи дорівнює нулю.</exception>
    public Registration(int id, int participantId, DateOnly createdAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(participantId);

        Id = id;
        ParticipantId = participantId;
        CreatedAt = createdAt;
        Status = RegistrationStatus.New;
    }

    /// <summary>
    /// Gets унікальний ідентифікатор заявки.
    /// </summary>
    public int Id { get; }

    /// <summary>
    /// Gets ідентифікатор учасника, якому належить заявка.
    /// </summary>
    public int ParticipantId { get; }

    /// <summary>
    /// Gets дату оформлення заявки.
    /// </summary>
    public DateOnly CreatedAt { get; }

    /// <summary>
    /// Gets поточний стан заявки в життєвому циклі змагань.
    /// </summary>
    public RegistrationStatus Status { get; private set; }

    /// <summary>
    /// Gets зафіксований результат фінішу учасника або null, якщо фініш ще не зафіксовано.
    /// </summary>
    public RaceResult? Result { get; private set; }

    /// <summary>
    /// Gets перелік позицій заявки лише для читання.
    /// </summary>
    public IReadOnlyList<RegistrationItem> Items => _items;

    /// <summary>
    /// Додає позицію дисципліни або послуги до нової заявки.
    /// </summary>
    /// <param name="item">Позиція заявки.</param>
    /// <exception cref="ArgumentNullException">Позиція дорівнює null.</exception>
    /// <exception cref="InvalidOperationException">Заявка не перебуває у стані New.</exception>
    public void AddItem(RegistrationItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (Status != RegistrationStatus.New)
        {
            throw new InvalidOperationException("Позиції дозволено додавати лише до нової заявки.");
        }

        _items.Add(item);
    }

    /// <summary>
    /// Переводить непорожню нову заявку у стан <see cref="RegistrationStatus.Confirmed"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Стан не дорівнює New або у заявці відсутні позиції.</exception>
    public void Confirm()
    {
        if (Status != RegistrationStatus.New)
        {
            throw new InvalidOperationException($"Перехід зі стану {Status} у Confirmed заборонено.");
        }

        if (_items.Count == 0)
        {
            throw new InvalidOperationException("Неможливо підтвердити порожню заявку без позицій.");
        }

        Status = RegistrationStatus.Confirmed;
    }

    /// <summary>
    /// Переводить підтверджену заявку у стан <see cref="RegistrationStatus.Finished"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Заявка не перебуває у стані Confirmed.</exception>
    public void Finish()
    {
        if (Status != RegistrationStatus.Confirmed)
        {
            throw new InvalidOperationException($"Перехід зі стану {Status} у Finished заборонено.");
        }

        Status = RegistrationStatus.Finished;
    }

    /// <summary>
    /// Фіксує офіційний результат фінішу та переводить підтверджену заявку у стан <see cref="RegistrationStatus.Finished"/>.
    /// </summary>
    /// <param name="result">Об'єкт результату забігу.</param>
    /// <exception cref="ArgumentNullException">Результат дорівнює null.</exception>
    /// <exception cref="InvalidOperationException">Заявка не перебуває у стані Confirmed.</exception>
    public void Finish(RaceResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (Status != RegistrationStatus.Confirmed)
        {
            throw new InvalidOperationException($"Перехід зі стану {Status} у Finished заборонено.");
        }

        Result = result;
        Status = RegistrationStatus.Finished;
    }

    /// <summary>
    /// Скасовує заявку у стані <see cref="RegistrationStatus.New"/> або <see cref="RegistrationStatus.Confirmed"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Заявка вже закрита або скасована.</exception>
    public void Cancel()
    {
        if (Status is not (RegistrationStatus.New or RegistrationStatus.Confirmed))
        {
            throw new InvalidOperationException($"Перехід зі стану {Status} у Cancelled заборонено.");
        }

        Status = RegistrationStatus.Cancelled;
    }

    /// <summary>
    /// Дискваліфікує підтверджену заявку переведенням у стан <see cref="RegistrationStatus.Disqualified"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Заявка не перебуває у стані Confirmed.</exception>
    public void Disqualify()
    {
        if (Status != RegistrationStatus.Confirmed)
        {
            throw new InvalidOperationException($"Перехід зі стану {Status} у Disqualified заборонено.");
        }

        Status = RegistrationStatus.Disqualified;
    }

    /// <summary>
    /// Обчислює загальну суму всіх позицій заявки без урахування знижок.
    /// </summary>
    /// <returns>Сума вартостей усіх позицій у гривнях.</returns>
    public decimal Subtotal()
    {
        decimal sum = 0m;
        foreach (RegistrationItem item in _items)
        {
            sum += item.LineTotal;
        }

        return sum;
    }
}
