namespace MIN.Cli.Contracts.Attributes;

/// <summary>
/// Именованный параметр команды (`--имя значение`)
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CliOptionAttribute : Attribute
{
    /// <summary>
    /// Создать описание параметра
    /// </summary>
    /// <param name="name">Имя параметра, без префикса `--`</param>
    public CliOptionAttribute(string name)
    {
        Name = name;
    }

    /// <summary>
    /// Имя параметра, без префикса `--`
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Заполнитель значения в usage (например, "N" для порта); для bool не используется
    /// </summary>
    public string? Meta { get; init; }

    /// <summary>
    /// Обязателен ли параметр
    /// </summary>
    public bool Required { get; init; }

    /// <summary>
    /// Описание для help
    /// </summary>
    public string Description { get; init; } = string.Empty;
}
