namespace MIN.Cli.Contracts.Attributes;

/// <summary>
/// Позиционный аргумент команды (идут по порядку после имени команды)
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CliPositionalAttribute : Attribute
{
    /// <summary>
    /// Создать описание позиционного аргумента
    /// </summary>
    /// <param name="index">Позиция аргумента (0 — первый после имени команды)</param>
    public CliPositionalAttribute(int index)
    {
        Index = index;
    }

    /// <summary>
    /// Позиция аргумента
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Заполнитель в usage; по умолчанию имя свойства
    /// </summary>
    public string? Meta { get; init; }

    /// <summary>
    /// Обязателен ли аргумент
    /// </summary>
    public bool Required { get; init; }

    /// <summary>
    /// Описание для help
    /// </summary>
    public string Description { get; init; } = string.Empty;
}
